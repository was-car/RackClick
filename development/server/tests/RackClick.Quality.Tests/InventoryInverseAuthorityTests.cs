using System.Diagnostics;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Isolated PG17 authority checks only; no HTTP, inventory inverse, VM or credentials.
public sealed class InventoryInverseAuthorityTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private sealed record Fixture(Actor Actor,Guid Customer,Guid Group);
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        string key=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(key)??throw new InvalidOperationException("Isolated authority fixture required"));await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);Assert.Equal(owner,(bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params(string,object)[]values)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<Fixture> Seed(params string[] capabilities)
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);
        Guid house=(Guid)(await Scalar(db,tx,"SELECT id FROM systemhaus LIMIT 1"))!,user=Guid.NewGuid(),customer=Guid.NewGuid(),group=Guid.NewGuid();
        string binding=(Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N")).ToUpperInvariant();
        await Scalar(db,tx,"""
          INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic inverse authority',7);
          INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@u,@h,@name,'unusable synthetic fixture');
          INSERT INTO user_group(id,systemhaus_id,name) VALUES(@g,@h,'Synthetic inverse authority group');
          INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES(@h,@u,@g);
          INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at,mfa_verified_at)
            VALUES(@binding,@u,@binding,clock_timestamp()+interval '1 hour',clock_timestamp())
          """,("c",customer),("h",house),("u",user),("name","synthetic_inverse_"+user.ToString("N")),("g",group),("binding",binding));
        foreach(string capability in capabilities)
            await Scalar(db,tx,"INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id) VALUES(@id,@h,@g,@cap,@c)",
                ("id",Guid.NewGuid()),("h",house),("g",group),("cap",capability),("c",customer));
        await tx.CommitAsync(Ct);return new(new Actor(user,house,"Synthetic inverse actor"){SessionTokenHash=binding},customer,group);
    }
    private static async Task Reject(int status,Func<Task> action,string? code=null)
    {var error=await Assert.ThrowsAsync<DomainError>(action);Assert.Equal(status,error.Status);if(code is not null)Assert.Equal(code,error.Code);}
    private static async Task WaitForLock(int pid,Task pending)
    {
        await using var observer=await Open();var watch=Stopwatch.StartNew();
        while(watch.Elapsed<TimeSpan.FromSeconds(5))
        {
            if(pending.IsCompleted){await pending;Assert.Fail("Expected lock wait finished prematurely");}
            if(await Scalar(observer,null,"SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE pid=@pid AND wait_event_type='Lock')",("pid",pid))is true)return;
            await Task.Delay(20,Ct);
        }
        Assert.Fail("Expected real PostgreSQL lock wait was not observed");
    }
    private static async Task Rollback(NpgsqlTransaction tx)
    {try{await tx.RollbackAsync(CancellationToken.None);}catch(Exception){/* Cleanup only. */}}
    private static async Task Settle(Task? pending)
    {if(pending is null)return;try{await pending.WaitAsync(TimeSpan.FromSeconds(5),Ct);}catch(Exception){/* Cleanup only; original assertion remains. */}}
    private static CompensationOperationMetadata Metadata(Fixture f,string source,string mode)
    {
        Guid operation=Guid.NewGuid(),original=mode=="original"?operation:Guid.NewGuid();
        return new(f.Actor.HouseId,f.Customer,f.Actor.Id,operation,Guid.NewGuid(),Guid.NewGuid(),1,2,source,mode,original,
            mode=="original"?operation:original,Guid.NewGuid(),source=="device.editPortGroups"?"group":"journal",new string('b',64),
            mode=="original"?"inventory-request-v1":"inventory-request-v2-consent",2,mode=="original"?null:Guid.NewGuid(),new string('f',64));
    }
    [Fact]
    public async Task AcquireReturnsTheCustomerRevisionUnderCurrentReadAuthority()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Assert.Equal(7,await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task HouseIsLockedBeforeAnyCustomerLookupOrLock()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var owner=await Open(true);await using var hold=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,hold,"SELECT id FROM systemhaus WHERE id=@h FOR UPDATE",("h",f.Actor.HouseId));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);Task<long>? pending=null;
        try
        {
            pending=InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);await WaitForLock(db.ProcessID,pending);
            await using var probe=await Open(true);await using var check=await probe.BeginTransactionAsync(Ct);
            Assert.Equal(f.Customer,await Scalar(probe,check,"SELECT id FROM customer WHERE id=@c FOR UPDATE NOWAIT",("c",f.Customer)));await check.RollbackAsync(Ct);
            Assert.Equal(0L,await Scalar(owner,hold,"SELECT count(*) FROM pg_locks WHERE pid=@pid AND relation='customer'::regclass",("pid",db.ProcessID)));
            await hold.CommitAsync(Ct);Assert.Equal(7,await pending);await tx.RollbackAsync(Ct);
        }
        finally{await Rollback(hold);await Settle(pending);}
    }
    [Fact]
    public async Task EditRevocationWhileWaitingForHouseIsObservedBeforeEffectAuthorization()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var owner=await Open(true);await using var hold=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,hold,"SELECT id FROM systemhaus WHERE id=@h FOR UPDATE",("h",f.Actor.HouseId));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);Task<long>? pending=null;
        try
        {
            pending=InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);await WaitForLock(db.ProcessID,pending);
            await Scalar(owner,hold,"DELETE FROM permission_grant WHERE systemhaus_id=@h AND user_group_id=@g AND capability='inventory.edit'",("h",f.Actor.HouseId),("g",f.Group));
            await hold.CommitAsync(Ct);Assert.Equal(7,await pending);
            await Reject(403,()=>InventoryInverseAuthority.RequireEffectAsync(db,tx,f.Actor,f.Customer,"site.update",false,Ct),"forbidden");await tx.RollbackAsync(Ct);
        }
        finally{await Rollback(hold);await Settle(pending);}
    }
    [Fact]
    public async Task SessionExpiresDuringHouseWaitAndIsNotAcceptedFromAPreLockSnapshot()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var owner=await Open(true);await using var hold=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,hold,"SELECT id FROM systemhaus WHERE id=@h FOR UPDATE",("h",f.Actor.HouseId));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);Task<long>? pending=null;
        try
        {
            pending=InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);await WaitForLock(db.ProcessID,pending);
            await Scalar(owner,hold,"UPDATE app_session SET expires_at=clock_timestamp()+interval '250 milliseconds' WHERE token_hash=@binding",("binding",f.Actor.SessionTokenHash!));
            await Scalar(owner,hold,"SELECT pg_sleep(0.35)");await hold.CommitAsync(Ct);await Reject(401,()=>pending,"authentication_required");await tx.RollbackAsync(Ct);
        }
        finally{await Rollback(hold);await Settle(pending);}
    }
    [Fact]
    public async Task ExclusiveMaintenanceStopsBeforeSessionCustomerAndRequestLocks()
    {
        var f=await Seed(Capabilities.InventoryRead);await using var owner=await Open(true);
        Assert.True(await Scalar(owner,null,"SELECT pg_try_advisory_lock(81726202,hashtext(current_database()))")is true);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        try
        {
            await Reject(503,()=>InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor with{SessionTokenHash=null},f.Customer,Guid.NewGuid(),Ct),"inventory_maintenance_busy");
            Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM pg_locks WHERE pid=pg_backend_pid() AND (locktype='advisory' OR relation IN('customer'::regclass,'app_session'::regclass,'systemhaus'::regclass))"));
            await tx.RollbackAsync(Ct);
        }
        finally{await Scalar(owner,null,"SELECT pg_advisory_unlock(81726202,hashtext(current_database()))");}
    }
    [Fact]
    public async Task UndoOfCreationRequiresDeleteEvenForAnEditor()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);
        await Reject(403,()=>InventoryInverseAuthority.RequireEffectAsync(db,tx,f.Actor,f.Customer,"site.create",false,Ct),"forbidden");await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task UndoOfDeletionRequiresEditAndDoesNotRequireDelete()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);await InventoryInverseAuthority.RequireEffectAsync(db,tx,f.Actor,f.Customer,"device.delete",false,Ct);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task AnUnresolvedCompensateSourceCannotChooseAnEditCapability()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);
        await Reject(409,()=>InventoryInverseAuthority.RequireEffectAsync(db,tx,f.Actor,f.Customer,"operations.compensate",false,Ct),"compensation_effect_unresolved");await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ReplayUsesItsStoredDirectionRatherThanInvertingTheEffectAgain()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);
        foreach(var(source,mode,allowed)in new[]{("site.create","original",true),("site.create","undo",false),("site.create","redo",true),
            ("device.delete","original",false),("device.delete","undo",true),("device.delete","redo",false)})
        {
            var metadata=Metadata(f,source,mode);
            if(allowed)await InventoryInverseAuthority.RequireReplayAsync(db,tx,f.Actor,f.Customer,metadata,Ct);
            else await Reject(403,()=>InventoryInverseAuthority.RequireReplayAsync(db,tx,f.Actor,f.Customer,metadata,Ct),"forbidden");
        }
        await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task EvenAnAuthorizedActorCannotReplayAnotherActorHouseOrCustomerTuple()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit,Capabilities.InventoryDelete);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);var metadata=Metadata(f,"site.create","undo");
        foreach(var wrong in new[]{metadata with{ActorId=Guid.NewGuid()},metadata with{SystemhausId=Guid.NewGuid()},metadata with{CustomerId=Guid.NewGuid()}})
            await Reject(404,()=>InventoryInverseAuthority.RequireReplayAsync(db,tx,f.Actor,f.Customer,wrong,Ct),"not_found");await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task MissingReadHidesBothExistingAndMissingCustomerScopes()
    {
        var f=await Seed(Capabilities.InventoryEdit);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        foreach(Guid customer in new[]{f.Customer,Guid.NewGuid()})await Reject(404,()=>InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,customer,Guid.NewGuid(),Ct),"not_found");await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task AnActorWithoutACurrentSessionCannotAcquireAuthority()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Reject(401,()=>InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor with{SessionTokenHash=null},f.Customer,Guid.NewGuid(),Ct),"authentication_required");await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task PreCancelledAcquireTakesNoAdmissionOrDataLocks()
    {
        var f=await Seed(Capabilities.InventoryRead);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);using var cancelled=new CancellationTokenSource();await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),cancelled.Token));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM pg_locks WHERE pid=pg_backend_pid() AND (locktype='advisory' OR relation='customer'::regclass)"));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task CancellationDuringHouseWaitCanBeRolledBackWithoutLeavingAdmission()
    {
        var f=await Seed(Capabilities.InventoryRead);await using var owner=await Open(true);await using var hold=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,hold,"SELECT id FROM systemhaus WHERE id=@h FOR UPDATE",("h",f.Actor.HouseId));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);using var cancelled=CancellationTokenSource.CreateLinkedTokenSource(Ct);Task<long>? pending=null;
        try
        {
            pending=InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),cancelled.Token);await WaitForLock(db.ProcessID,pending);await cancelled.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>pending);await tx.RollbackAsync(CancellationToken.None);
            Assert.True(await Scalar(owner,hold,"SELECT pg_try_advisory_lock(81726202,hashtext(current_database()))")is true);
            await Scalar(owner,hold,"SELECT pg_advisory_unlock(81726202,hashtext(current_database()))");await hold.RollbackAsync(Ct);
        }
        finally{await Rollback(hold);await Settle(pending);}
    }
    [Fact]
    public async Task EffectRevalidationBeforeCommitMeasuresTheSessionClockAgain()
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using(var owner=await Open(true))
            await Scalar(owner,null,"UPDATE app_session SET expires_at=clock_timestamp()+interval '2 seconds' WHERE token_hash=@binding",("binding",f.Actor.SessionTokenHash!));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);
        await Scalar(db,tx,"SELECT pg_sleep(2.1)");await Reject(401,()=>InventoryInverseAuthority.RequireEffectAsync(db,tx,f.Actor,f.Customer,"site.update",false,Ct),"authentication_required");await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task DifferentCustomersShareTheHouseAndAdmissionUntilBothTransactionsEnd()
    {
        var first=await Seed(Capabilities.InventoryRead);var second=await Seed(Capabilities.InventoryRead);
        await using var a=await Open();await using var aTx=await a.BeginTransactionAsync(Ct);await using var b=await Open();await using var bTx=await b.BeginTransactionAsync(Ct);await using var owner=await Open(true);
        var tasks=new[]{InventoryInverseAuthority.AcquireAsync(a,aTx,first.Actor,first.Customer,Guid.NewGuid(),Ct),InventoryInverseAuthority.AcquireAsync(b,bTx,second.Actor,second.Customer,Guid.NewGuid(),Ct)};
        try
        {
            Assert.Equal(new long[]{7,7},await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(5),Ct));
            Assert.False(await Scalar(owner,null,"SELECT pg_try_advisory_lock(81726202,hashtext(current_database()))")is true);
            await aTx.RollbackAsync(Ct);Assert.False(await Scalar(owner,null,"SELECT pg_try_advisory_lock(81726202,hashtext(current_database()))")is true);
            await bTx.RollbackAsync(Ct);Assert.True(await Scalar(owner,null,"SELECT pg_try_advisory_lock(81726202,hashtext(current_database()))")is true);
            await Scalar(owner,null,"SELECT pg_advisory_unlock(81726202,hashtext(current_database()))");
        }
        finally{await Rollback(aTx);await Rollback(bTx);foreach(var task in tasks)await Settle(task);}
    }
    [Theory]
    [InlineData("acquire")]
    [InlineData("effect")]
    [InlineData("replay")]
    public async Task RepeatableReadEntryPointsFailBeforeAcquiringAnyAuthority(string entry)
    {
        var f=await Seed(Capabilities.InventoryRead,Capabilities.InventoryEdit);await using var db=await Open();
        await using var tx=await db.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,Ct);
        Func<Task> action=entry switch
        {
            "acquire"=>()=>InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct),
            "effect"=>()=>InventoryInverseAuthority.RequireEffectAsync(db,tx,f.Actor,f.Customer,"site.update",false,Ct),
            _=>()=>InventoryInverseAuthority.RequireReplayAsync(db,tx,f.Actor,f.Customer,Metadata(f,"site.update","original"),Ct)
        };
        await Assert.ThrowsAsync<InvalidOperationException>(action);
        Assert.Equal(0L,await Scalar(db,tx,"""
          SELECT count(*) FROM pg_locks WHERE pid=pg_backend_pid() AND(locktype='advisory'
            OR relation IN('systemhaus'::regclass,'customer'::regclass,'app_session'::regclass,'app_user'::regclass))
          """));await tx.RollbackAsync(Ct);
    }
}
