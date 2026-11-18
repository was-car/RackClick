using RackClick.Domain;
using System.Security.Cryptography;
using System.Text;

namespace RackClick.Server;

/// <summary>Process issuer. Epoch changes only after an actual successful Restore,
/// not for unrelated house/customer revisions. Binding never contains a cookie.</summary>
public sealed class CompensationConsentIssuer
{
    private sealed record Generation(Guid Id);
    private Generation current=new(Guid.NewGuid());
    private readonly SemaphoreSlim commitGate=new(1,1);
    public Guid Epoch=>Volatile.Read(ref current).Id;
    public async Task CommitAsync(Guid epoch,Func<CancellationToken,Task> validate,Func<CancellationToken,Task> commit,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(validate);ArgumentNullException.ThrowIfNull(commit);
        await commitGate.WaitAsync(ct);
        try{RequireEpoch(epoch);await validate(ct);RequireEpoch(epoch);await commit(ct);}
        finally{commitGate.Release();}
    }
    public async Task CommitRestoreAsync(Func<CancellationToken,Task> validate,Func<CancellationToken,Task> commit,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(validate);ArgumentNullException.ThrowIfNull(commit);
        await commitGate.WaitAsync(ct);
        try
        {
            await validate(ct);await commit(ct);
            // No accepted pending commit can enter between the actual Restore
            // commit and rotation. Failure of either callback leaves it intact.
            Volatile.Write(ref current,new(Guid.NewGuid()));
        }
        finally{commitGate.Release();}
    }
    public void RotateAfterRestore()
    {
        commitGate.Wait();try{Volatile.Write(ref current,new(Guid.NewGuid()));}finally{commitGate.Release();}
    }
    public void RequireEpoch(Guid epoch)
    {if(epoch==Guid.Empty||epoch!=Epoch)throw new DomainError(409,"compensation_consent_epoch_changed");}
    public static string SessionBinding(Actor actor)
    {
        if(actor is null||actor.Id==Guid.Empty||actor.HouseId==Guid.Empty||actor.SessionTokenHash is not{Length:64} hash
            ||!hash.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F'))
            throw new DomainError(422,"compensation_session_binding_invalid");
        string input=$"I02/consent/session/v2\n{actor.HouseId:D}\n{actor.Id:D}\n{hash}\n";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
    }
}
