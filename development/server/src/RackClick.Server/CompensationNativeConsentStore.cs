using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;
using System.Buffers;
using System.Text.Json;

namespace RackClick.Server;

/// <summary>Server-only callback. Insert candidate-derived rows into native_reserved
/// for this preview ID. Never construct SQL/selectors from browser provenance.</summary>
public delegate Task CompensationNativeReservedProducer(NpgsqlConnection db,NpgsqlTransaction tx,Guid previewId,CancellationToken ct);
public sealed record CompensationNativeConsentPreview(Guid PreviewId,DateTime IssuedAtUtc,DateTime ExpiresAtUtc,long ReservedCount,string Profile);

/// <summary>Unbounded-in-N native profile with bounded parsing buffers and SQL sets.
/// Shares base issuance300s, scoped lock, consumption and precommit/replay contract.
/// Caller supplies trusted candidate producer, authority/locks and transaction.</summary>
public static class CompensationNativeConsentStore
{
    public const string Profile="native-uuid-stream-v1";
    public static long MaximumAcknowledgementBytes(long trustedReservedCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trustedReservedCount);
        return trustedReservedCount>(long.MaxValue-4096)/256?long.MaxValue:4096+256*trustedReservedCount;
    }
    public static Task<CompensationNativeConsentPreview> IssuePreviewAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationConsentContext context,CompensationNativeReservedProducer producer,CancellationToken ct)
        =>CompensationConsentStore.IssueNativePreview(db,tx,context,producer,ct);
    public static Task<CompensationConsentIssued> AcknowledgeAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationConsentContext context,Guid previewId,Stream utf8Acknowledgement,CancellationToken ct)
        =>CompensationConsentStore.AcknowledgeNative(db,tx,context,previewId,utf8Acknowledgement,ct);
}

public static partial class CompensationConsentStore
{
    internal static Task<CompensationNativeConsentPreview> IssueNativePreview(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationConsentContext context,CompensationNativeReservedProducer producer,CancellationToken ct)=>Savepoint(db,tx,context,ct,async()=>
    {
        if(producer is null)throw Invalid();Guid id=Guid.NewGuid();
        await producer(db,tx,id,ct);
        long count;
        await using(var query=Command(db,tx,"SELECT count(*) FROM public.inventory_compensation_native_reserved WHERE preview_id=@id",("id",id)))
            count=(long)(await query.ExecuteScalarAsync(ct)??throw Stale());
        await using(var seal=Command(db,tx,"""
          INSERT INTO public.inventory_compensation_native_preview(preview_id,reserved_count,candidate_sha256)
          VALUES(@id,@count,@candidate)
          """,("id",id),("count",count),("candidate",context.CandidateSha256)))
            if(await seal.ExecuteNonQueryAsync(ct)!=1)throw Stale();
        var stamp=await IssueHeader(db,tx,context,id,CompensationNativeConsentStore.Profile,count,[],ct);
        return new CompensationNativeConsentPreview(id,stamp.Issued,stamp.Expires,count,CompensationNativeConsentStore.Profile);
    });

    internal static Task<CompensationConsentIssued> AcknowledgeNative(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationConsentContext context,Guid previewId,Stream input,CancellationToken ct)=>Savepoint(db,tx,context,ct,async()=>
    {
        if(previewId==Guid.Empty||input is null||!input.CanRead)throw Invalid();
        var preview=await Preview(db,tx,context,previewId,ct);
        Require(preview.Profile==CompensationNativeConsentStore.Profile&&preview.Count>=0&&preview.Reserved.Length==0);
        await using(var check=Command(db,tx,"SELECT public.rc_comp_native_preview_valid(@id,@count,@candidate)",
            ("id",previewId),("count",preview.Count),("candidate",context.CandidateSha256)))
            if(await check.ExecuteScalarAsync(ct)is not true)throw Stale();
        // Any set-validation wait must finish before TTL is sampled and input read.
        await Preview(db,tx,context,previewId,ct);
        Guid consent=Guid.NewGuid();
        var parser=new NativeAcknowledgementParser(previewId,context.ExpectedRevision,preview.Count);
        long quota=CompensationNativeConsentStore.MaximumAcknowledgementBytes(preview.Count),received=0;
        byte[] bytes=ArrayPool<byte>.Shared.Rent(NativeAcknowledgementParser.BufferSize);
        int buffered=0;bool end=false;
        try
        {
            while(!parser.Finished)
            {
                ct.ThrowIfCancellationRequested();
                int consumed=parser.Parse(bytes.AsSpan(0,buffered),end);
                if(consumed!=0){bytes.AsSpan(consumed,buffered-consumed).CopyTo(bytes);buffered-=consumed;}
                if(parser.BatchCount==NativeAcknowledgementParser.BatchSize||parser.Finished)
                {
                    if(parser.BatchCount!=0)
                    {
                        await using var insert=Command(db,tx,"""
                          INSERT INTO public.inventory_compensation_native_ack(consent_id,preview_id,port_id)
                          SELECT @consent,@preview,p.id FROM unnest(@ports) WITH ORDINALITY p(id,n) WHERE p.n<=@count
                          """,("consent",consent),("preview",previewId),("count",parser.BatchCount));
                        insert.Parameters.AddWithValue("ports",NpgsqlDbType.Array|NpgsqlDbType.Uuid,parser.Batch);
                        if(await insert.ExecuteNonQueryAsync(ct)!=parser.BatchCount)throw Stale();
                        parser.ClearBatch();
                    }
                    if(parser.Finished)break;
                    continue;
                }
                if(end||buffered==NativeAcknowledgementParser.BufferSize)throw Invalid();
                int read=await input.ReadAsync(bytes.AsMemory(buffered,NativeAcknowledgementParser.BufferSize-buffered),ct);
                if(read<0||read>NativeAcknowledgementParser.BufferSize-buffered)throw new IOException("Invalid acknowledgement stream");
                if(read>quota-received)throw new DomainError(413,"compensation_consent_body_too_large");
                received+=read;buffered+=read;end=read==0;
            }
        }
        finally{ArrayPool<byte>.Shared.Return(bytes,clearArray:true);}
        // EOF, not just the final JSON token, precedes this clock check. Slow or
        // interrupted streams cannot renew TTL or publish partial ACK rows.
        await Preview(db,tx,context,previewId,ct);
        return await AcknowledgeHeader(db,tx,previewId,consent,[],ct);
    });

    /// <summary>Constant-memory UTF8 JSON state machine: exact five fields,
    /// fixed64KiB token buffer and batches of1024 UUIDs. SQL PK/FK/set equality,
    /// not a global in-memory HashSet, proves exact acknowledgement membership.
    /// It never uses ContentLength, Stream.Length or a browser-declared count.</summary>
    private sealed class NativeAcknowledgementParser(Guid preview,long revision,long count)
    {
        internal const int BufferSize=65536,BatchSize=1024;
        internal Guid[] Batch{get;}=new Guid[BatchSize];
        internal int BatchCount{get;private set;}
        internal bool Finished{get;private set;}
        private enum Stage{Start,Property,Value,Ports,Complete}
        private Stage stage;private int fields,field;private long seen;
        private JsonReaderState state=new(new JsonReaderOptions{MaxDepth=4});
        internal void ClearBatch()=>BatchCount=0;
        internal int Parse(ReadOnlySpan<byte> bytes,bool final)
        {
            try{return Read(bytes,final);}
            catch(JsonException){throw Invalid();}
            catch(InvalidOperationException){throw Invalid();} // Invalid Unicode decoding, not SQL or caller work.
        }
        private int Read(ReadOnlySpan<byte> bytes,bool final)
        {
            var reader=new Utf8JsonReader(bytes,final,state);
            while(reader.Read())
            {
                switch(stage)
                {
                    case Stage.Start:
                        Require(reader.TokenType==JsonTokenType.StartObject);stage=Stage.Property;break;
                    case Stage.Property:
                        if(reader.TokenType==JsonTokenType.EndObject)
                        {Require(fields==31&&seen==count);stage=Stage.Complete;break;}
                        // All five known ASCII names remain valid when every
                        // character is written as a six-byte JSON Unicode escape.
                        Require(reader.TokenType==JsonTokenType.PropertyName&&reader.ValueSpan.Length<=128);
                        field=reader.GetString() switch{"previewId"=>1,"expectedRevision"=>2,"acknowledgedImpact"=>4,
                            "reservedPortIds"=>8,"acknowledgedReserved"=>16,_=>0};
                        Require(field!=0&&(fields&field)==0);fields|=field;stage=Stage.Value;break;
                    case Stage.Value:
                        switch(field)
                        {
                            case 1:Require(Uuid(ref reader)==preview);break;
                            case 2:Require(reader.TokenType==JsonTokenType.Number&&reader.TryGetInt64(out long value)&&value==revision);break;
                            case 4:Require(reader.TokenType==JsonTokenType.True);break;
                            case 8:Require(reader.TokenType==JsonTokenType.StartArray);stage=Stage.Ports;continue;
                            case 16:Require(reader.TokenType==(count>0?JsonTokenType.True:JsonTokenType.False));break;
                            default:throw Invalid();
                        }
                        stage=Stage.Property;break;
                    case Stage.Ports:
                        if(reader.TokenType==JsonTokenType.EndArray)
                        {Require(seen==count);stage=Stage.Property;break;}
                        Require(seen<count);Batch[BatchCount++]=Uuid(ref reader);seen++;
                        if(BatchCount==BatchSize){state=reader.CurrentState;return checked((int)reader.BytesConsumed);}
                        break;
                    default:throw Invalid();
                }
            }
            state=reader.CurrentState;
            if(final){Require(stage==Stage.Complete&&fields==31&&seen==count);Finished=true;}
            return checked((int)reader.BytesConsumed);
        }
        private static Guid Uuid(ref Utf8JsonReader reader)
        {
            Require(reader.TokenType==JsonTokenType.String&&reader.ValueSpan.Length<=216);
            Require(Guid.TryParseExact(reader.GetString(),"D",out Guid id)&&id!=Guid.Empty);return id;
        }
    }
}
