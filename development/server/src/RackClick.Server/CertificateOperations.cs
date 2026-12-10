using System.Security.Cryptography;
using RackClick.Domain;

namespace RackClick.Server;

// One local worker. PostgreSQL retains the admitted intent and final result across host restarts.
internal sealed class CertificateOperations(ICertificateOperator certificateOperator, ICertificateJournal journal)
{
    private readonly SemaphoreSlim single = new(1, 1);
    private readonly SemaphoreSlim admission = new(1, 1);
    private readonly object sync = new();
    private (Guid House,Guid Actor,Guid Request)? running;

    internal async Task<CertificatePreview> Preview(CertificateUpload upload, CancellationToken ct)
    {
        if (!single.Wait(0)) throw new DomainError(409, "certificate_operation_busy");
        try { return await certificateOperator.Invoke(upload, false, ct); }
        finally { single.Release(); }
    }

    internal async Task<CertificateReceipt> Start(Actor actor, CertificateUpload upload, CancellationToken ct)
    {
        var id = upload.OperationId!.Value;
        string digest = Convert.ToHexString(SHA256.HashData(upload.PfxBase64!));
        string active = upload.ExpectedActiveSha256!.ToLowerInvariant();
        string candidate = upload.ExpectedCandidateSha256!.ToLowerInvariant();
        string intent = Secrets.Digest(active + "|" + candidate + "|" + digest);
        await admission.WaitAsync(ct);
        try
        {
            if (await journal.Find(actor,id,ct) is { } existing)
            {
                if (existing.Intent != intent) throw new DomainError(409, "certificate_operation_conflict");
                upload.Dispose();
                return await Get(actor,id,ct);
            }
            if (!single.Wait(0)) throw new DomainError(409, "certificate_operation_busy");
            try
            {
                if (!await journal.Reserve(actor,id,intent,active,candidate,ct))
                    throw new DomainError(409, "certificate_operation_conflict");
                lock (sync) running = (actor.HouseId,actor.Id,id);
                _ = Task.Run(() => Complete(actor,id,upload));
                return new(id,"pending",null,null);
            }
            catch { single.Release(); throw; }
        }
        finally { admission.Release(); }
    }

    private async Task Complete(Actor actor, Guid id, CertificateUpload upload)
    {
        CertificateReceipt result;
        try
        {
            var verified = await certificateOperator.Invoke(upload, true, CancellationToken.None);
            result = new(id, "applied", "https_verified", verified.ActiveSha256);
        }
        catch (DomainError e) { result = new(id, "failed", e.Code, null); }
        catch (Exception) { result = new(id, "failed", "certificate_result_unconfirmed", null); }
        finally { upload.Dispose(); }
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await journal.Finish(actor,result,timeout.Token);
        }
        catch (Exception)
        {
            // The durable start row remains. Reconciliation reports uncertainty, never reruns a side effect.
        }
        finally
        {
            lock (sync) running = null;
            single.Release();
        }
    }

    internal async Task<CertificateReceipt> Get(Actor actor, Guid id,CancellationToken ct)
    {
        lock (sync)
        {
            if (running == (actor.HouseId,actor.Id,id)) return new(id,"pending",null,null);
        }
        var saved = await journal.Find(actor,id,ct) ?? throw new DomainError(404,"not_found");
        return saved.Result ?? new(id,"failed","certificate_result_unconfirmed",null);
    }
}
