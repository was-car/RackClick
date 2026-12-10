using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CertificateJournalIntegrationTests
{
    public static bool HasFixture => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RACKCLICK_TEST_HTTPS_AUDIT_PG"));

    [Fact(Skip = "Requires the isolated PostgreSQL certificate journal fixture.", SkipUnless = nameof(HasFixture))]
    public async Task PersistsIncompleteAndConfirmedWorkAcrossCoordinators()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("RACKCLICK_TEST_HTTPS_AUDIT_PG")!);
        await using var cmd = db.CreateCommand("SELECT id,systemhaus_id,username FROM app_user WHERE username='https-audit-fixture'");
        Actor actor;
        await using (var row = await cmd.ExecuteReaderAsync(ct))
        {
            Assert.True(await row.ReadAsync(ct));
            actor = new(row.GetGuid(0),row.GetGuid(1),row.GetString(2));
        }
        var journal = new CertificateJournal(db, "https://127.0.0.1:43872");
        var id = Guid.NewGuid();
        string active = new('a',64),candidate = new('b',64),intent = new('c',64);
        Assert.True(await journal.Reserve(actor,id,intent,active,candidate,ct));
        Assert.False(await journal.Reserve(actor,id,intent,active,candidate,ct));
        Assert.Null(await journal.Find(actor with { Id = Guid.NewGuid() }, id,ct));
        var next = new CertificateJournal(db, "https://127.0.0.1:43872");
        var incomplete = Assert.IsType<SavedCertificateOperation>(await next.Find(actor,id,ct));
        Assert.Equal(intent,incomplete.Intent);
        Assert.Null(incomplete.Result);
        var result = new CertificateReceipt(id,"applied","https_verified",candidate);
        await next.Finish(actor,result,ct);
        Assert.Equal(result,(await journal.Find(actor,id,ct))!.Result);
        await using var inspect = db.CreateCommand("""
            SELECT action,after_json::text FROM audit_event WHERE request_id=@id AND actor_id=@actor
            ORDER BY action
            """);
        inspect.Parameters.AddWithValue("id",id);
        inspect.Parameters.AddWithValue("actor",actor.Id);
        await using var events = await inspect.ExecuteReaderAsync(ct);
        Assert.True(await events.ReadAsync(ct)); Assert.Equal("https.certificate.applied",events.GetString(0));
        Assert.Contains("https_verified",events.GetString(1));
        Assert.True(await events.ReadAsync(ct)); Assert.Equal("https.certificate.requested",events.GetString(0));
        Assert.Contains("https://127.0.0.1:43872",events.GetString(1));
        Assert.False(await events.ReadAsync(ct));
    }
}
