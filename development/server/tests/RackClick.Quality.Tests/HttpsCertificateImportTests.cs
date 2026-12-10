using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class HttpsCertificateImportTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"pfxBase64\":\"AA==\",\"password\":\"\"}")]
    [InlineData("{\"pfxBase64\":\"AA==\",\"password\":\"test\",\"path\":\"x\"}")]
    [InlineData("{\"pfxBase64\":\"AA==\",\"password\":\"one\",\"password\":\"two\"}")]
    [InlineData("{\"pfxBase64\":\"!\",\"password\":\"pw\"}")]
    public async Task MalformedPayloadIsRejected(string json)
    {
        await using var body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        await Assert.ThrowsAsync<DomainError>(() => CertificateUpload.Read(body, false, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AcceptsOneMiBAndErasesPfxWhenDisposed()
    {
        var binary = new byte[1024 * 1024];
        RandomNumberGenerator.Fill(binary);
        var json = JsonSerializer.SerializeToUtf8Bytes(new { pfxBase64 = binary, password = "fixture" });
        await using var body = new MemoryStream(json);
        var upload = await CertificateUpload.Read(body, false, TestContext.Current.CancellationToken);
        var copy = upload.PfxBase64!;
        Assert.True(copy.AsSpan().SequenceEqual(binary));
        upload.Dispose();
        Assert.False(copy.AsSpan().ContainsAnyExcept((byte)0));
    }

    [Fact]
    public async Task ApplyRequiresPinsAccountPasswordAndRequestId()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new { pfxBase64 = new byte[] { 1 }, password = "fixture" });
        await using var body = new MemoryStream(json);
        await Assert.ThrowsAsync<DomainError>(() => CertificateUpload.Read(body, true, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ContractIncludesPreviewApplyAndActorScopedStatus()
    {
        var paths = JsonSerializer.SerializeToElement(OpenApiDocument.Create()).GetProperty("paths");
        foreach (var suffix in new[] {"/preview", "/apply", "/operations/{operationId}"})
            Assert.True(paths.TryGetProperty("/api/v1/admin/https-certificate" + suffix, out _));
    }

    [Fact]
    public async Task OperationIsBoundToOwnerAndPinsAndRunsOnce()
    {
        var fake = new PausedOperator();
        var journal = new TestJournal();
        var jobs = new CertificateOperations(fake,journal);
        var ct = TestContext.Current.CancellationToken;
        var actor = new Actor(Guid.NewGuid(), Guid.NewGuid(), "fixture");
        var id = Guid.NewGuid();
        CertificateUpload NewUpload(byte data = 1) => new()
        {
            Password = "fixture", PfxBase64 = [data], OperationId = id,
            ExpectedActiveSha256 = new('a',64), ExpectedCandidateSha256 = new('b',64)
        };
        var first = NewUpload();
        Assert.Equal("pending",(await jobs.Start(actor, first,ct)).Status);
        await fake.Started.Task.WaitAsync(TimeSpan.FromSeconds(5),TestContext.Current.CancellationToken);
        Assert.Equal("pending",(await jobs.Start(actor, NewUpload(),ct)).Status);
        var restarted = new CertificateOperations(fake,journal);
        Assert.Equal("certificate_result_unconfirmed",(await restarted.Get(actor,id,ct)).Code);
        Assert.Equal("certificate_result_unconfirmed",(await restarted.Start(actor,NewUpload(),ct)).Code);
        using var changed = NewUpload(2);
        Assert.Equal("certificate_operation_conflict",(await Assert.ThrowsAsync<DomainError>(() => jobs.Start(actor,changed,ct))).Code);
        Assert.Equal(404, (await Assert.ThrowsAsync<DomainError>(() => jobs.Get(actor with { Id = Guid.NewGuid() }, id,ct))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<DomainError>(() => jobs.Get(actor with { HouseId = Guid.NewGuid() }, id,ct))).Status);
        using var other = NewUpload();
        other.OperationId = Guid.NewGuid();
        Assert.Equal("certificate_operation_busy", (await Assert.ThrowsAsync<DomainError>(() => jobs.Start(actor,other,ct))).Code);
        fake.Resume.SetResult();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        while((await jobs.Get(actor,id,timeout.Token)).Status == "pending") await Task.Delay(10,timeout.Token);
        Assert.Equal("https_verified", (await restarted.Get(actor,id,ct)).Code);
        Assert.Equal("applied",(await restarted.Start(actor, NewUpload(),ct)).Status);
        Assert.Equal(1,fake.Calls);
        Assert.Null(first.PfxBase64);
    }

    private sealed class TestJournal : ICertificateJournal
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<(Guid,Guid,Guid),SavedCertificateOperation> records = new();
        public Task<bool> Reserve(Actor actor, Guid id, string intent, string active, string candidate,CancellationToken ct)
            => Task.FromResult(records.TryAdd((actor.HouseId,actor.Id,id),new(intent,null)));
        public Task<SavedCertificateOperation?> Find(Actor actor, Guid id,CancellationToken ct)
            => Task.FromResult(records.GetValueOrDefault((actor.HouseId,actor.Id,id)));
        public Task Finish(Actor actor, CertificateReceipt receipt,CancellationToken ct)
        {
            var key = (actor.HouseId,actor.Id,receipt.OperationId);
            records[key] = records[key] with { Result=receipt };
            return Task.CompletedTask;
        }
    }

    private sealed class PausedOperator : ICertificateOperator
    {
        internal TaskCompletionSource Started {get;} = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Resume {get;} = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Calls {get; private set;}
        public async Task<CertificatePreview> Invoke(CertificateUpload data,bool apply,CancellationToken ct)
        {
            Calls++;
            Started.TrySetResult();
            await Resume.Task.WaitAsync(ct);
            return new(data.ExpectedCandidateSha256!,data.ExpectedCandidateSha256!,DateTimeOffset.UtcNow,null,null,null);
        }
    }

    [Fact]
    public void ChildOutputRequiresBothMatchingPinsAndVerifiedCodeForSuccess()
    {
        string intended = new('a',64), other = new('b',64);
        string Output(string active, string code, bool ok = true) => JsonSerializer.Serialize(new
            {ok, code, activeSha256=active,candidateSha256=intended,expiresUtc=DateTimeOffset.UtcNow});
        Assert.Equal(intended,LabCertificateOperator.ParseReply(Output(intended,"https_verified"),0,true,intended).ActiveSha256);
        foreach (var reply in new[] { Output(other,"https_verified"), Output(intended,"preview_ok"), Output(intended,"internal secret",false) })
            Assert.Equal("certificate_result_unconfirmed",Assert.Throws<DomainError>(
                ()=>LabCertificateOperator.ParseReply(reply,0,true,intended)).Code);
    }
}
