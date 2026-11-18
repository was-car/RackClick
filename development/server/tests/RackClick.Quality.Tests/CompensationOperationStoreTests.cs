using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// New isolated PG17 database only. Consent + metadata components are applied by
// the runner; tests never run DDL or discover an existing installation.
public sealed class CompensationOperationStoreTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static string Hash(char value)=>new(value,64);
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        var variable=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(variable)??throw new InvalidOperationException("Isolated metadata fixture required"));await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params(string,object)[]values)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<CompensationOperationMetadata> Original(NpgsqlConnection db,NpgsqlTransaction tx,string command="site.create",string? innerResult=null,string? requestSha256=null)
    {
        Guid house,actor;
        await using(var query=new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1",db,tx))
        await using(var row=await query.ExecuteReaderAsync(Ct)){Assert.True(await row.ReadAsync(Ct));house=row.GetGuid(0);actor=row.GetGuid(1);}
        Guid operation=Guid.NewGuid();var metadata=new CompensationOperationMetadata(house,Guid.NewGuid(),actor,operation,Guid.NewGuid(),Guid.NewGuid(),1,2,
            command,"original",operation,operation,Guid.NewGuid(),command=="device.editPortGroups"?"group":"journal",Hash('b'),"inventory-request-v1",2,null,requestSha256??Hash('f'));
        await Scalar(db,tx,"INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic operation metadata',2) RETURNING id",("c",metadata.CustomerId),("h",house));
        await Receipt(db,tx,metadata,innerResult);return metadata;
    }
    private static async Task Receipt(NpgsqlConnection db,NpgsqlTransaction tx,CompensationOperationMetadata metadata,string? innerResult=null)
    {
        string action="inventory."+(metadata.Mode switch{"original"=>metadata.SourceCommand,"undo"=>"operations.compensate","redo"=>"operations.redo",_=>"unknown"});
        await Scalar(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
          VALUES(@op,@h,@actor,@request,@action,@resource,jsonb_build_object('customerId',@c,'revision',@before,'data',NULL),
            jsonb_build_object('customerId',@c,'revision',@after,'data',jsonb_build_object('fixture','literal Ω')));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
          VALUES(@h,@actor,@request,@digest,jsonb_build_object('customerId',@c,'revision',@after,'operationId',@op,'requestId',@request,
            'result',jsonb_build_object('resourceId',@resource)||CAST(@inner AS jsonb)))
          """,("op",metadata.OperationId),("h",metadata.SystemhausId),("actor",metadata.ActorId),("request",metadata.RequestId),("action",action),
          ("resource",metadata.ResourceId),("c",metadata.CustomerId),("before",metadata.BeforeRevision),("after",metadata.AfterRevision),("digest",metadata.RequestSha256),
          ("inner",innerResult??"{\"fixture\":\"unchanged v1\"}"));
    }
    private static async Task<CompensationOperationMetadata> Inverse(NpgsqlConnection db,NpgsqlTransaction tx,CompensationOperationMetadata causal,string mode)
    {
        var metadata=causal with{OperationId=Guid.NewGuid(),RequestId=Guid.NewGuid(),BeforeRevision=causal.AfterRevision,AfterRevision=causal.AfterRevision+1,
            Mode=mode,CausalOperationId=causal.OperationId,DigestProfile="inventory-request-v2-consent",ConsentId=null};
        var context=new CompensationConsentContext(metadata.SystemhausId,metadata.CustomerId,metadata.ActorId,metadata.ResourceId,metadata.OriginalOperationId,
            metadata.CausalOperationId,Guid.NewGuid(),Hash('a'),mode=="undo"?"undoV2":"redoV2",metadata.BeforeRevision,
            metadata.EvidenceId,metadata.EvidenceRootSha256,Hash('c'),Hash('d'),Hash('e'));
        var preview=await CompensationConsentStore.IssuePreviewAsync(db,tx,context,[],Ct);
        var consent=await CompensationConsentStore.AcknowledgeAsync(db,tx,context,new(preview.PreviewId,context.ExpectedRevision,true,[],false),Ct);
        metadata=metadata with{ConsentId=consent.ConsentId};
        await CompensationConsentStore.ConsumeAsync(db,tx,context,consent.ConsentId,metadata.RequestId,metadata.OperationId,metadata.RequestSha256,Ct);
        await Receipt(db,tx,metadata);return metadata;
    }
    private static async Task Reject(int status,Func<Task> action)
    {var error=await Assert.ThrowsAsync<DomainError>(action);Assert.Equal(status,error.Status);Assert.Equal(status==404?"not_found":"compensation_operation_metadata_invalid",error.Code);}
    [Theory]
    [InlineData("building.create")][InlineData("building.delete")][InlineData("building.update")]
    [InlineData("connections.create")][InlineData("connections.createBatch")][InlineData("connections.disconnect")][InlineData("connections.reconnect")][InlineData("connections.update")]
    [InlineData("device.create")][InlineData("device.createFromCatalog")][InlineData("device.createFromPrivateTemplate")][InlineData("device.createFromSharedTemplate")]
    [InlineData("device.createHardware")][InlineData("device.delete")][InlineData("device.editPortGroups")][InlineData("device.move")][InlineData("device.reorder")][InlineData("device.update")]
    [InlineData("devices.delete")][InlineData("ports.update")][InlineData("rack.assignRoom")][InlineData("rack.create")][InlineData("rack.createHardware")][InlineData("rack.delete")]
    [InlineData("rack.duplicate")][InlineData("rack.update")][InlineData("room.create")][InlineData("room.delete")][InlineData("room.update")][InlineData("site.create")][InlineData("site.delete")][InlineData("site.update")]
    public async Task AllThirtyTwoOriginalSourcesPublishWithoutChangingTheV1Receipt(string command)
    {
        CompensationOperationMetadata metadata;string receipt;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {
            metadata=await Original(db,tx,command);receipt=(string)(await Scalar(db,tx,"SELECT result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",metadata.SystemhausId),("a",metadata.ActorId),("r",metadata.RequestId)))!;
            Assert.Equal(metadata,await CompensationOperationStore.PublishAsync(db,tx,metadata,Ct));await tx.CommitAsync(Ct);
        }
        await using var read=await Open();await using var query=await read.BeginTransactionAsync(Ct);
        Assert.Equal(metadata,await CompensationOperationStore.ResolveOwnByOperationAsync(read,query,metadata.SystemhausId,metadata.CustomerId,metadata.ActorId,metadata.OperationId,Ct));
        Assert.Equal(metadata,await CompensationOperationStore.ResolveOwnByRequestAsync(read,query,metadata.SystemhausId,metadata.CustomerId,metadata.ActorId,metadata.RequestId,Ct));
        Assert.Equal(receipt,await Scalar(read,query,"SELECT result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",metadata.SystemhausId),("a",metadata.ActorId),("r",metadata.RequestId)));await query.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RepeatedUndoRedoUsesOnlyItsOriginalAndImmediateCausalReference()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var original=await Original(db,tx,"device.editPortGroups");await CompensationOperationStore.PublishAsync(db,tx,original,Ct);
        var causal=original;
        foreach(string mode in new[]{"undo","redo","undo","redo"})
        {
            var next=await Inverse(db,tx,causal,mode);Assert.Equal(original.OperationId,next.OriginalOperationId);Assert.Equal(causal.OperationId,next.CausalOperationId);
            Assert.Equal(next,await CompensationOperationStore.PublishAsync(db,tx,next,Ct));causal=next;
        }
        await tx.CommitAsync(Ct);
        await using var reopened=await Open();await using var read=await reopened.BeginTransactionAsync(Ct);
        Assert.Equal(causal,await CompensationOperationStore.ResolveOwnByOperationAsync(reopened,read,causal.SystemhausId,causal.CustomerId,causal.ActorId,causal.OperationId,Ct));
    }
    [Fact]
    public async Task ForeignScopeAndUnknownKeysAreHiddenBeforeMetadataIsReturned()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var metadata=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,metadata,Ct);
        foreach(var scope in new[]{(Guid.NewGuid(),metadata.CustomerId,metadata.ActorId),(metadata.SystemhausId,Guid.NewGuid(),metadata.ActorId),(metadata.SystemhausId,metadata.CustomerId,Guid.NewGuid())})
        {
            await Reject(404,()=>CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,scope.Item1,scope.Item2,scope.Item3,metadata.OperationId,Ct));
            await Reject(404,()=>CompensationOperationStore.ResolveOwnByRequestAsync(db,tx,scope.Item1,scope.Item2,scope.Item3,metadata.RequestId,Ct));
        }
        await Reject(404,()=>CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,metadata.SystemhausId,metadata.CustomerId,metadata.ActorId,Guid.NewGuid(),Ct));
        await Reject(404,()=>CompensationOperationStore.ResolveOwnByRequestAsync(db,tx,metadata.SystemhausId,metadata.CustomerId,metadata.ActorId,Guid.NewGuid(),Ct));await tx.RollbackAsync(Ct);
    }
    [Theory]
    [InlineData("site.create","inventory.edit","inventory.delete","inventory.edit")]
    [InlineData("device.delete","inventory.delete","inventory.edit","inventory.delete")]
    [InlineData("device.editPortGroups","inventory.edit","inventory.edit","inventory.edit")]
    [InlineData("connections.create","inventory.edit","inventory.edit","inventory.edit")]
    public async Task CapabilityIsDerivedFromTheClosedSourceEffectAndStoredMode(string command,string forward,string undo,string redo)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var original=await Original(db,tx,command);var resolved=await CompensationOperationStore.PublishAsync(db,tx,original,Ct);
        Assert.Equal(forward,resolved.RequiredReplayCapability);Assert.Equal(undo,resolved.RequiredInverseCapability(false));Assert.Equal(redo,resolved.RequiredInverseCapability(true));
        var u=await Inverse(db,tx,original,"undo");Assert.Equal(undo,(await CompensationOperationStore.PublishAsync(db,tx,u,Ct)).RequiredReplayCapability);
        var r=await Inverse(db,tx,u,"redo");Assert.Equal(redo,(await CompensationOperationStore.PublishAsync(db,tx,r,Ct)).RequiredReplayCapability);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task InvalidProfilesSourcesModesAndNonAdjacentRevisionsAreRejectedBeforePublish()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var m=await Original(db,tx);
        foreach(var bad in new[]{m with{SourceCommand="operations.compensate"},m with{SourceCommand="SITE.CREATE"},m with{Mode="automatic"},m with{GuardProfile=1},
            m with{AfterRevision=4},m with{BeforeRevision=0},m with{DigestProfile="try-v1-then-v2"},m with{OriginalOperationId=Guid.NewGuid()},m with{CausalOperationId=Guid.NewGuid()},
            m with{ConsentId=Guid.NewGuid()},m with{EvidenceKind="group"},m with{RequestSha256=Hash('G')},m with{EvidenceRootSha256="partial"},m with{EvidenceId=Guid.Empty}})
            await Reject(422,()=>CompensationOperationStore.PublishAsync(db,tx,bad,Ct));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE customer_id=@id",("id",m.CustomerId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task MissingOrMismatchedReceiptCannotAcquireMetadataAndCallerTransactionStaysHealthy()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var m=await Original(db,tx);
        foreach(var bad in new[]{m with{RequestId=Guid.NewGuid()},m with{ResourceId=Guid.NewGuid()},m with{RequestSha256=Hash('0')},m with{SourceCommand="site.update"}})
            await Reject(409,()=>CompensationOperationStore.PublishAsync(db,tx,bad,Ct));
        Assert.Equal(m,await CompensationOperationStore.PublishAsync(db,tx,m,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task UndoRedoRejectDifferentSourceRootResourceEvidenceAndWrongCausalMode()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var original=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,original,Ct);
        var u=await Inverse(db,tx,original,"undo");
        foreach(var bad in new[]{u with{SourceCommand="site.update"},u with{EvidenceRootSha256=Hash('9')},u with{EvidenceId=Guid.NewGuid()},u with{ResourceId=Guid.NewGuid()},u with{Mode="redo"}})
            await Reject(409,()=>CompensationOperationStore.PublishAsync(db,tx,bad,Ct));
        Assert.Equal(u,await CompensationOperationStore.PublishAsync(db,tx,u,Ct));
        var u2=await Inverse(db,tx,u,"undo");await Reject(409,()=>CompensationOperationStore.PublishAsync(db,tx,u2,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task AnInverseCannotUseVersionOneDigestOrMissingConsent()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var original=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,original,Ct);
        var u=await Inverse(db,tx,original,"undo");
        foreach(var bad in new[]{u with{DigestProfile="inventory-request-v1"},u with{ConsentId=null},u with{OriginalOperationId=u.OperationId},u with{CausalOperationId=u.OperationId}})
            await Reject(422,()=>CompensationOperationStore.PublishAsync(db,tx,bad,Ct));
        Assert.Equal(u,await CompensationOperationStore.PublishAsync(db,tx,u,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task MetadataCannotBorrowAnotherConsentOrRequestEvenWithinTheSameCustomer()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var original=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,original,Ct);
        var a=await Inverse(db,tx,original,"undo");var b=await Inverse(db,tx,original,"undo");
        await Reject(409,()=>CompensationOperationStore.PublishAsync(db,tx,a with{ConsentId=b.ConsentId},Ct));
        Assert.Equal(a,await CompensationOperationStore.PublishAsync(db,tx,a,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task OwnerChangingOneMetadataFieldIsDetectedByBothResolvers()
    {
        CompensationOperationMetadata m;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct)){m=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,m,Ct);await tx.CommitAsync(Ct);}
        await using var owner=await Open(true);await using var corrupt=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,corrupt,"UPDATE inventory_compensation_operation_metadata SET evidence_root_sha256=repeat('9',64) WHERE operation_id=@id RETURNING operation_id",("id",m.OperationId));
        await Reject(409,()=>CompensationOperationStore.ResolveOwnByOperationAsync(owner,corrupt,m.SystemhausId,m.CustomerId,m.ActorId,m.OperationId,Ct));
        await Reject(409,()=>CompensationOperationStore.ResolveOwnByRequestAsync(owner,corrupt,m.SystemhausId,m.CustomerId,m.ActorId,m.RequestId,Ct));await corrupt.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RecomputedChecksumDoesNotReplaceSourceAuditAndCausalChecks()
    {
        CompensationOperationMetadata m;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct)){m=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,m,Ct);await tx.CommitAsync(Ct);}
        await using var owner=await Open(true);await using var corrupt=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,corrupt,"UPDATE inventory_compensation_operation_metadata SET source_command='site.update' WHERE operation_id=@id RETURNING operation_id",("id",m.OperationId));
        await Scalar(owner,corrupt,"UPDATE inventory_compensation_operation_metadata m SET metadata_sha256=rc_comp_operation_metadata_checksum(m) WHERE operation_id=@id RETURNING operation_id",("id",m.OperationId));
        await Reject(409,()=>CompensationOperationStore.ResolveOwnByOperationAsync(owner,corrupt,m.SystemhausId,m.CustomerId,m.ActorId,m.OperationId,Ct));await corrupt.RollbackAsync(Ct);
    }
    [Fact]
    public async Task CorruptImmediateCausalMetadataIsRejectedWithoutAnUnboundedChainTraversal()
    {
        CompensationOperationMetadata redo;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {var original=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,original,Ct);var undo=await Inverse(db,tx,original,"undo");await CompensationOperationStore.PublishAsync(db,tx,undo,Ct);
         redo=await Inverse(db,tx,undo,"redo");await CompensationOperationStore.PublishAsync(db,tx,redo,Ct);await tx.CommitAsync(Ct);}
        await using var owner=await Open(true);await using var corrupt=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,corrupt,"UPDATE inventory_compensation_operation_metadata SET evidence_root_sha256=repeat('9',64) WHERE operation_id=@id RETURNING operation_id",("id",redo.CausalOperationId));
        await Scalar(owner,corrupt,"UPDATE inventory_compensation_operation_metadata m SET metadata_sha256=rc_comp_operation_metadata_checksum(m) WHERE operation_id=@id RETURNING operation_id",("id",redo.CausalOperationId));
        await Reject(409,()=>CompensationOperationStore.ResolveOwnByOperationAsync(owner,corrupt,redo.SystemhausId,redo.CustomerId,redo.ActorId,redo.OperationId,Ct));await corrupt.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExistingMetadataIsNeverRewrittenOrAdoptedByPublishingAgain()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var m=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,m,Ct);
        await Reject(409,()=>CompensationOperationStore.PublishAsync(db,tx,m,Ct));
        Assert.Equal(m,await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,m.SystemhausId,m.CustomerId,m.ActorId,m.OperationId,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RollbackRemovesMetadataAndReceiptTogether()
    {
        Guid operation;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct)){var m=await Original(db,tx);operation=m.OperationId;await CompensationOperationStore.PublishAsync(db,tx,m,Ct);await tx.RollbackAsync(Ct);}
        await using var read=await Open();Assert.Equal(0L,await Scalar(read,null,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE operation_id=@id",("id",operation)));
        Assert.Equal(0L,await Scalar(read,null,"SELECT count(*) FROM audit_event WHERE id=@id",("id",operation)));
    }
    [Theory]
    [InlineData("UPDATE inventory_compensation_operation_metadata SET source_command=source_command")]
    [InlineData("DELETE FROM inventory_compensation_operation_metadata")]
    public async Task RuntimeCannotRewriteAuthorizingMetadata(string sql)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var m=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,m,Ct);
        await tx.SaveAsync("denied",Ct);await using var command=new NpgsqlCommand(sql,db,tx);var error=await Assert.ThrowsAsync<PostgresException>(()=>command.ExecuteNonQueryAsync(Ct));Assert.Equal("42501",error.SqlState);
        await tx.RollbackAsync("denied",Ct);Assert.NotNull(await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,m.SystemhausId,m.CustomerId,m.ActorId,m.OperationId,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task CancellationBeforePublicationLeavesTheCallerTransactionHealthy()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var m=await Original(db,tx);using var cancelled=new CancellationTokenSource();await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CompensationOperationStore.PublishAsync(db,tx,m,cancelled.Token));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE operation_id=@id",("id",m.OperationId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task LegacyUndoIsImportedLiterallyAndCanParentRedoButAForgedOriginalLinkCannot()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        foreach(string variant in new[]{"ports","growth","reduction"})
        {
            Guid port=Guid.NewGuid(),group=Guid.NewGuid();
            Dictionary<string,object> originalInner=variant=="ports"?new(){{"changedIds",new[]{port}}}:
                new(){{"createdIds",variant=="growth"?new[]{group,port}:Array.Empty<Guid>()},{"removedIds",variant=="reduction"?new[]{port}:Array.Empty<Guid>()}};
            var original=await Original(db,tx,variant=="ports"?"ports.update":"device.editPortGroups",System.Text.Json.JsonSerializer.Serialize(originalInner));
            await CompensationOperationStore.PublishAsync(db,tx,original,Ct);
            var legacy=original with{OperationId=Guid.NewGuid(),RequestId=Guid.NewGuid(),BeforeRevision=2,AfterRevision=3,Mode="undo",CausalOperationId=original.OperationId,
                DigestProfile="inventory-request-v1-legacy-undo",ConsentId=null};
            string Result(Guid operation)
            {
                Dictionary<string,object> result=new(){{"compensatedOperationId",operation}};
                if(variant=="ports")result["changedIds"]=new[]{port};
                else if(variant=="growth"){result["compensationKind"]="groupGrowth";result["removedPortIds"]=new[]{port};result["removedGroupIds"]=new[]{group};}
                else{result["compensationKind"]="groupReduction";result["restoredPortIds"]=new[]{port};result["restoredGroupIds"]=Array.Empty<Guid>();result["restoredConnectionIds"]=Array.Empty<Guid>();}
                return System.Text.Json.JsonSerializer.Serialize(result);
            }
            await tx.SaveAsync("forged",Ct);await Receipt(db,tx,legacy,Result(Guid.NewGuid()));
            await Reject(409,()=>CompensationOperationStore.PublishAsync(db,tx,legacy,Ct));await tx.RollbackAsync("forged",Ct);await tx.ReleaseAsync("forged",Ct);
            await Receipt(db,tx,legacy,Result(original.OperationId));
            string oldReceipt=(string)(await Scalar(db,tx,"SELECT result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",legacy.SystemhausId),("a",legacy.ActorId),("r",legacy.RequestId)))!;
            Assert.Equal(legacy,await CompensationOperationStore.PublishAsync(db,tx,legacy,Ct));
            var redo=await Inverse(db,tx,legacy,"redo");Assert.Equal(redo,await CompensationOperationStore.PublishAsync(db,tx,redo,Ct));
            Assert.Equal(oldReceipt,await Scalar(db,tx,"SELECT result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",legacy.SystemhausId),("a",legacy.ActorId),("r",legacy.RequestId)));
        }
        await tx.CommitAsync(Ct);
    }
    [Theory]
    [InlineData('A','b')]
    [InlineData('a','B')]
    public async Task UppercaseV1OriginalAndLegacyUndoHashesArePreservedLiterally(char originalDigest,char legacyDigest)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);Guid port=Guid.NewGuid();
        string inner=System.Text.Json.JsonSerializer.Serialize(new{changedIds=new[]{port}});
        var original=await Original(db,tx,"ports.update",inner,Hash(originalDigest));Assert.Equal(original,await CompensationOperationStore.PublishAsync(db,tx,original,Ct));
        var legacy=original with{OperationId=Guid.NewGuid(),RequestId=Guid.NewGuid(),BeforeRevision=2,AfterRevision=3,Mode="undo",CausalOperationId=original.OperationId,
            DigestProfile="inventory-request-v1-legacy-undo",RequestSha256=Hash(legacyDigest)};
        await Receipt(db,tx,legacy,System.Text.Json.JsonSerializer.Serialize(new{changedIds=new[]{port},compensatedOperationId=original.OperationId}));
        Assert.Equal(legacy,await CompensationOperationStore.PublishAsync(db,tx,legacy,Ct));
        Assert.Equal(Hash(originalDigest),await Scalar(db,tx,"SELECT request_hash FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",original.SystemhausId),("a",original.ActorId),("r",original.RequestId)));
        Assert.Equal(Hash(legacyDigest),(await CompensationOperationStore.ResolveOwnByRequestAsync(db,tx,legacy.SystemhausId,legacy.CustomerId,legacy.ActorId,legacy.RequestId,Ct)).RequestSha256);await tx.CommitAsync(Ct);
    }
    [Fact]
    public async Task NewInverseDigestProfileStillRejectsUppercase()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var original=await Original(db,tx);await CompensationOperationStore.PublishAsync(db,tx,original,Ct);
        var undo=await Inverse(db,tx,original,"undo");await Reject(422,()=>CompensationOperationStore.PublishAsync(db,tx,undo with{RequestSha256=Hash('A')},Ct));
        Assert.Equal(undo,await CompensationOperationStore.PublishAsync(db,tx,undo,Ct));await tx.RollbackAsync(Ct);
    }
}
