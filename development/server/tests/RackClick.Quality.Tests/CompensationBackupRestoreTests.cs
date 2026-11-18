using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;
using static RackClick.Quality.Tests.CompensationMigration49Tests;

namespace RackClick.Quality.Tests;

// Transport selection and owner revalidation, not the Windows installer. A real
// pg_dump/pg_restore process roundtrip remains the coordinator's separate runner.
[Collection("CompensationSchema49")]
public sealed class CompensationBackupRestoreTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    [Fact]
    public void DumpExcludesOnlyTheDataOfTheThreeTransactionQueues()
    {
        string[] expected=["public.inventory_compensation_group_validation","public.inventory_compensation_journal_validation","public.inventory_compensation_journal_rows_validation"];
        Assert.Equal(expected,CompensationBackupRestoreContract.ValidationQueueTables);
        Assert.Equal(expected.Select(n=>"--exclude-table-data="+n),CompensationBackupRestoreContract.DumpExclusionArguments);
    }
    [Fact]
    public void RestoreListKeepsAllConsentUseHistoryAndTheQueueSchemas()
    {
        string[] rows=["; synthetic TOC", "1; 1259 900 TABLE public inventory_compensation_group_validation owner",
            "2; 0 900 TABLE DATA public inventory_compensation_group_validation owner",
            "3; 0 901 TABLE DATA public inventory_compensation_journal_validation owner",
            "4; 0 902 TABLE DATA public inventory_compensation_journal_rows_validation owner",
            "5; 0 903 TABLE DATA public inventory_compensation_preview owner",
            "6; 0 904 TABLE DATA public inventory_compensation_consent owner",
            "7; 0 905 TABLE DATA public inventory_compensation_consent_use owner",
            "8; 0 906 TABLE DATA public inventory_compensation_native_reserved owner",
            "9; 0 907 TABLE DATA public inventory_compensation_native_ack owner"];
        Assert.Equal(new[]{rows[0],rows[1]}.Concat(rows.Skip(5)),CompensationBackupRestoreContract.SelectRestoreEntries(rows));
    }
    [Fact]
    public void SimilarNamesAreNotBroadenedIntoAdditionalRestoreExclusions()
    {
        string[] rows=["1; 0 900 TABLE DATA other inventory_compensation_group_validation owner",
            "2; 0 901 TABLE DATA public inventory_compensation_group_validation_extra owner",
            "3; 1259 902 TABLE public inventory_compensation_journal_rows_validation owner"];
        Assert.Equal(rows,CompensationBackupRestoreContract.SelectRestoreEntries(rows));
    }
    [Fact]
    public async Task OwnerCanValidateAnEmptyNew49WithoutCreatingAnyQueueRows()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);
        var result=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct);Assert.Equal(new(0,0,0,0,0),result);
        foreach(string queue in CompensationBackupRestoreContract.ValidationQueueTables)Assert.Equal(0L,await Sql(db,tx,"SELECT count(*) FROM "+queue));
        await tx.RollbackAsync(Ct);
    }
    [Theory]
    [InlineData("inventory_compensation_group_validation","evidence_id")]
    [InlineData("inventory_compensation_journal_validation","operation_id")]
    [InlineData("inventory_compensation_journal_rows_validation","evidence_id")]
    public async Task RestoredQueueRowsAreRejectedRatherThanRewritingTheirOldXids(string table,string key)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);
        await Sql(db,tx,$"INSERT INTO public.{table}({key},validation_xid) VALUES(@id,pg_current_xact_id())",("id",Guid.NewGuid()));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct));Assert.Equal(409,error.Status);
        Assert.Equal(1L,await Sql(db,tx,$"SELECT count(*) FROM public.{table}"));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RuntimeCannotInvokeTheOwnerRestoreValidator()
    {
        await using var db=await Open(false);await using var tx=await db.BeginTransactionAsync(Ct);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct));Assert.Equal(403,error.Status);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task A48DatabaseIsNotSilentlyPromotedByTheRestoreValidator()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);Assert.Equal(48L,await Sql(db,tx,"SELECT count(*) FROM schema_migration"));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct));Assert.Equal(409,error.Status);
        Assert.Equal(48L,await Sql(db,tx,"SELECT count(*) FROM schema_migration"));await tx.RollbackAsync(Ct);
    }
    private sealed record Native(CompensationJournalEvidencePublication Publication,Guid H,Guid C,Guid A,Guid Device,Guid Request);
    private static async Task<Native> SeedNative(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        Guid h,a;
        await using(var cmd=new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1",db,tx))
        await using(var row=await cmd.ExecuteReaderAsync(Ct)){Assert.True(await row.ReadAsync(Ct));h=row.GetGuid(0);a=row.GetGuid(1);}
        Guid customer=Guid.NewGuid(),site=Guid.NewGuid(),building=Guid.NewGuid(),room=Guid.NewGuid(),rack=Guid.NewGuid(),device=Guid.NewGuid(),group=Guid.NewGuid(),port=Guid.NewGuid(),op=Guid.NewGuid(),request=Guid.NewGuid();
        await Sql(db,tx,"""
          INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic restore49',1);
          INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES(@site,@h,@c,'Site');
          INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES(@building,@h,@c,@site,'Building');
          INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES(@room,@h,@c,@building,'Room');
          INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u) VALUES(@rack,@h,@c,@room,'Rack',42);
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order) VALUES(@device,@h,@c,'rackEquipment',@rack,'Device',1,0);
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES(@g,@h,@c,@device,'rj45','LAN','',0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,watts) VALUES(@p,@h,@c,@device,@g,'rj45',1,0,'Before',0.12345678901234567890123456789);
          """,("c",customer),("h",h),("site",site),("building",building),("room",room),("rack",rack),("device",device),("g",group),("p",port));
        var draft=await CompensationJournalEvidenceRepository.BeginAsync(db,tx,h,customer,a,request,op,"ports.update",Ct);
        await Sql(db,tx,"UPDATE inventory_port SET label='After' WHERE id=@id",("id",port));
        await Sql(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
           VALUES(@op,@h,@a,@q,'inventory.ports.update',@device,
            jsonb_build_object('customerId',@c,'revision',1,'data',(SELECT jsonb_agg(old_json ORDER BY row_id) FROM inventory_compensation_journal_event WHERE operation_id=@op)),
            jsonb_build_object('customerId',@c,'revision',2,'data',(SELECT jsonb_agg(new_json ORDER BY row_id) FROM inventory_compensation_journal_event WHERE operation_id=@op)));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
           VALUES(@h,@a,@q,repeat('A',64),jsonb_build_object('customerId',@c,'revision',2,'operationId',@op,'requestId',@q,
            'result',jsonb_build_object('resourceId',@device,'changedIds',jsonb_build_array(@p::uuid))));
          UPDATE customer SET revision=2 WHERE id=@c;
          """,("op",op),("h",h),("a",a),("q",request),("device",device),("c",customer),("p",port));
        var publication=await CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,device,1,2,async(id,ct)=>
        {await using var capture=new NpgsqlCommand("SELECT public.rc_comp_journal_capture_scope(@id)",db,tx);capture.Parameters.AddWithValue("id",id);await capture.ExecuteScalarAsync(ct);},Ct);
        await CompensationOperationStore.PublishAsync(db,tx,new(h,customer,a,op,request,device,1,2,"ports.update","original",op,op,op,"journal",publication.Document.RootSha256,
            "inventory-request-v1",2,null,new string('A',64)),Ct);
        // Simulates only the restored-destination shape after queue DATA was
        // excluded. No source backup, historical header or capture xid is changed.
        await Sql(db,tx,"SELECT set_config('rackclick.compensation_journal_context','',true)");
        foreach(string queue in CompensationBackupRestoreContract.ValidationQueueTables)await Sql(db,tx,"DELETE FROM "+queue);
        return new(publication,h,customer,a,device,request);
    }
    [Fact]
    public async Task NativeRowsAndMetadataAreRevalidatedWithoutRequiringTheOldCurrentRevision()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);var source=await SeedNative(db,tx);
        await Sql(db,tx,"UPDATE customer SET revision=revision+1 WHERE id=@c",("c",source.C));
        var value=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct);Assert.Equal(1,value.Journals);Assert.Equal(1,value.Operations);
        Assert.Equal(source.Publication.Identity.SourceOperationId,source.Publication.Identity.EvidenceId);await tx.RollbackAsync(Ct);
    }
    [Theory][InlineData("manifestRoot")][InlineData("metadataWithRecomputedChecksum")]
    public async Task ValidLookingHashesDoNotReplaceCheckingTheActualRootAndReceiptBindings(string fault)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);var source=await SeedNative(db,tx);Guid op=source.Publication.Identity.SourceOperationId;
        if(fault=="manifestRoot")await Sql(db,tx,"UPDATE inventory_compensation_evidence_manifest SET root_sha256=repeat('f',64) WHERE evidence_id=@op AND section='before.inventory_port'",("op",op));
        else await Sql(db,tx,"""
          UPDATE inventory_compensation_operation_metadata SET request_sha256=repeat('B',64) WHERE operation_id=@op;
          UPDATE inventory_compensation_operation_metadata m SET metadata_sha256=rc_comp_operation_metadata_checksum(m) WHERE operation_id=@op;
          """,("op",op));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct));Assert.Equal(409,error.Status);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExpiredConsumedConsentHistoryIsPreservedWithoutRevivingTheOldIssuerEpoch()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);var source=await SeedNative(db,tx);
        Guid original=source.Publication.Identity.SourceOperationId;var oldIssuer=new CompensationConsentIssuer();
        var context=new CompensationConsentContext(source.H,source.C,source.A,source.Device,original,original,oldIssuer.Epoch,new string('a',64),"undoV2",2,
            original,source.Publication.Document.RootSha256,new string('b',64),new string('c',64),new string('d',64));
        var preview=await CompensationNativeConsentStore.IssuePreviewAsync(db,tx,context,(_,_,_,_)=>Task.CompletedTask,Ct);
        await using var body=new MemoryStream(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {previewId=preview.PreviewId,expectedRevision=2,acknowledgedImpact=true,reservedPortIds=Array.Empty<Guid>(),acknowledgedReserved=false}));
        var consent=await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,context,preview.PreviewId,body,Ct);
        await CompensationJournalTransition.ApplyAsync(db,tx,source.Publication.Identity,false,_=>Task.CompletedTask,(_,_)=>Task.CompletedTask,_=>Task.CompletedTask,Ct);
        Guid request=Guid.NewGuid(),undo=Guid.NewGuid();await CompensationConsentStore.ConsumeAsync(db,tx,context,consent.ConsentId,request,undo,new string('f',64),Ct);
        await Sql(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@undo,@h,@a,@request,'inventory.operations.compensate',@device,
              jsonb_build_object('customerId',@c,'revision',2,'data',(SELECT jsonb_agg(row_data ORDER BY row_id) FROM inventory_compensation_journal_rows_row WHERE evidence_id=@original AND phase='after' AND table_name='inventory_port')),
              jsonb_build_object('customerId',@c,'revision',3,'data',(SELECT jsonb_agg(to_jsonb(p) ORDER BY id) FROM inventory_port p WHERE device_id=@device)));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@h,@a,@request,repeat('f',64),jsonb_build_object('customerId',@c,'revision',3,'operationId',@undo,'requestId',@request,
              'result',jsonb_build_object('resourceId',@device,'compensatedOperationId',@original)));
          UPDATE customer SET revision=3 WHERE id=@c;
          """,("undo",undo),("h",source.H),("a",source.A),("request",request),("device",source.Device),("c",source.C),("original",original));
        await CompensationOperationStore.PublishAsync(db,tx,new(source.H,source.C,source.A,undo,request,source.Device,2,3,"ports.update","undo",original,original,
            original,"journal",source.Publication.Document.RootSha256,"inventory-request-v2-consent",2,consent.ConsentId,new string('f',64)),Ct);
        await CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,context,consent.ConsentId,request,undo,Ct);
        // Deliberate OWNER clock fixture: preserve static issued/ACK/use ordering
        // while representing old, expired successful history. No runtime repair.
        await Sql(db,tx,"""
          WITH stamp AS MATERIALIZED(SELECT clock_timestamp()-interval '1 day' AS expired)
            UPDATE inventory_compensation_preview SET issued_at=stamp.expired-interval '300 seconds',expires_at=stamp.expired FROM stamp WHERE preview_id=@preview;
          UPDATE inventory_compensation_consent c SET acknowledged_at=p.expires_at-interval '1 second',expires_at=p.expires_at
            FROM inventory_compensation_preview p WHERE p.preview_id=c.preview_id AND c.consent_id=@consent;
          UPDATE inventory_compensation_consent_use u SET used_at=c.expires_at-interval '500 milliseconds'
            FROM inventory_compensation_consent c WHERE c.consent_id=u.consent_id AND u.consent_id=@consent;
          """,("preview",preview.PreviewId),("consent",consent.ConsentId));
        var value=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct);Assert.Equal(1,value.HistoricalConsents);Assert.Equal(2,value.Operations);
        var newIssuer=new CompensationConsentIssuer();var rejected=Assert.Throws<DomainError>(()=>newIssuer.RequireEpoch(oldIssuer.Epoch));Assert.Equal(409,rejected.Status);
        Assert.Equal(1L,await Sql(db,tx,"SELECT count(*) FROM inventory_compensation_consent_use WHERE consent_id=@id",("id",consent.ConsentId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RestoreMustRejectPublicExecuteOnTheDefinerWithoutRepairingItDuringValidation()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);var source=await SeedNative(db,tx);
        await CompensationSchemaAdministration.GrantRuntimeAsync(db,tx,RuntimeRole,Ct);
        var control=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct);Assert.Equal(1,control.Journals);Assert.Equal(1,control.Operations);
        const string acl="SELECT count(*) FROM pg_proc p CROSS JOIN LATERAL aclexplode(coalesce(p.proacl,acldefault('f',p.proowner))) a WHERE p.oid='public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid)'::regprocedure AND a.grantee=0 AND a.privilege_type='EXECUTE'";
        Assert.Equal(0L,await Sql(db,tx,acl));
        // pg_restore --no-acl recreates the default function ACL. This is the
        // precise catalog state of concern, not an altered function body/SID.
        await Sql(db,tx,"GRANT EXECUTE ON FUNCTION public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO PUBLIC");Assert.Equal(1L,await Sql(db,tx,acl));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct));Assert.Equal(409,error.Status);
        Assert.Equal(1L,await Sql(db,tx,acl)); // Validation is read-only, never an ACL repair.
        await CompensationSchemaAdministration.GrantRuntimeAsync(db,tx,RuntimeRole,Ct);Assert.Equal(0L,await Sql(db,tx,acl));
        var repaired=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct);Assert.Equal(control,repaired);
        Assert.Equal(source.Publication.Identity.SourceOperationId,source.Publication.Identity.EvidenceId);await tx.RollbackAsync(Ct);
    }
    private static async Task<Guid> SeedGroup(NpgsqlConnection db,NpgsqlTransaction tx,Native source)
    {
        var draft=await CompensationGroupEvidenceRepository.CaptureBeforeAsync(db,tx,source.H,source.C,source.Device,Ct);
        await Sql(db,tx,"UPDATE inventory_port_group SET name='After group Ω' WHERE systemhaus_id=@h AND customer_id=@c AND device_id=@device",("h",source.H),("c",source.C),("device",source.Device));
        await CompensationGroupEvidenceRepository.CaptureAfterAsync(db,tx,draft,Ct);Guid operation=Guid.NewGuid(),request=Guid.NewGuid();
        await Sql(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@op,@h,@a,@request,'inventory.device.editPortGroups',@device,
              jsonb_build_object('customerId',@c,'revision',2,'data','{}'::jsonb),jsonb_build_object('customerId',@c,'revision',3,'data','{}'::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@h,@a,@request,repeat('A',64),jsonb_build_object('customerId',@c,'revision',3,'operationId',@op,'requestId',@request,
              'result',jsonb_build_object('resourceId',@device,'createdIds','[]'::jsonb,'removedIds','[]'::jsonb)));
          UPDATE customer SET revision=3 WHERE id=@c;
          """,("op",operation),("h",source.H),("a",source.A),("request",request),("device",source.Device),("c",source.C));
        var value=await CompensationGroupEvidenceRepository.SealAsync(db,tx,draft,source.A,operation,request,2,3,Ct);
        await CompensationOperationStore.PublishAsync(db,tx,new(source.H,source.C,source.A,operation,request,source.Device,2,3,"device.editPortGroups","original",operation,operation,
            value.Identity.EvidenceId,"group",value.Document.RootSha256,"inventory-request-v1",2,null,new string('A',64)),Ct);
        foreach(string queue in CompensationBackupRestoreContract.ValidationQueueTables)await Sql(db,tx,"DELETE FROM "+queue);return operation;
    }
    [Theory][InlineData("journal")][InlineData("group")]
    public async Task RestoreMustRejectADocumentWhoseOriginalMetadataWasRemoved(string kind)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);var source=await SeedNative(db,tx);
        Guid operation=kind=="journal"?source.Publication.Identity.SourceOperationId:await SeedGroup(db,tx,source);
        var control=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct);
        Assert.Equal(1,control.Journals);Assert.Equal(kind=="group"?1:0,control.Groups);Assert.Equal(kind=="group"?2:1,control.Operations);
        Assert.Equal(1L,await Sql(db,tx,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE operation_id=@op",("op",operation)));
        await Sql(db,tx,"DELETE FROM inventory_compensation_operation_metadata WHERE operation_id=@op",("op",operation));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct));Assert.Equal(409,error.Status);
        Assert.Equal(0L,await Sql(db,tx,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE operation_id=@op",("op",operation)));await tx.RollbackAsync(Ct);
    }
    private sealed record ConfirmedInverse(Native Source,Guid Operation,Guid Consent,int Uses);
    private static async Task<ConfirmedInverse> SeedConfirmedInverse(NpgsqlConnection db,NpgsqlTransaction tx,bool includeRedo)
    {
        var source=await SeedNative(db,tx);Guid original=source.Publication.Identity.SourceOperationId,causal=original,lastConsent=Guid.Empty;var issuer=new CompensationConsentIssuer();
        int uses=includeRedo?2:1;
        for(int step=0;step<uses;step++)
        {
            bool redo=step!=0;long revision=2+step;
            var context=new CompensationConsentContext(source.H,source.C,source.A,source.Device,original,causal,issuer.Epoch,new string('a',64),redo?"redoV2":"undoV2",revision,
                original,source.Publication.Document.RootSha256,new string('b',64),new string('c',64),new string('d',64));
            var preview=await CompensationNativeConsentStore.IssuePreviewAsync(db,tx,context,(_,_,_,_)=>Task.CompletedTask,Ct);
            await using var body=new MemoryStream(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
                {previewId=preview.PreviewId,expectedRevision=revision,acknowledgedImpact=true,reservedPortIds=Array.Empty<Guid>(),acknowledgedReserved=false}));
            var consent=await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,context,preview.PreviewId,body,Ct);
            await CompensationJournalTransition.ApplyAsync(db,tx,source.Publication.Identity,redo,_=>Task.CompletedTask,(_,_)=>Task.CompletedTask,_=>Task.CompletedTask,Ct);
            Guid request=Guid.NewGuid(),operation=Guid.NewGuid();await CompensationConsentStore.ConsumeAsync(db,tx,context,consent.ConsentId,request,operation,new string('f',64),Ct);
            await Sql(db,tx,"""
              INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
                VALUES(@op,@h,@a,@request,@action,@device,
                  jsonb_build_object('customerId',@c,'revision',@revision,'data',(SELECT jsonb_agg(row_data ORDER BY row_id) FROM inventory_compensation_journal_rows_row WHERE evidence_id=@original AND phase=@phase AND table_name='inventory_port')),
                  jsonb_build_object('customerId',@c,'revision',@next,'data',(SELECT jsonb_agg(to_jsonb(p) ORDER BY id) FROM inventory_port p WHERE device_id=@device)));
              INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
                VALUES(@h,@a,@request,repeat('f',64),jsonb_build_object('customerId',@c,'revision',@next,'operationId',@op,'requestId',@request,
                  'result',jsonb_build_object('resourceId',@device,'compensatedOperationId',@original)));
              UPDATE customer SET revision=@next WHERE id=@c;
              """,("op",operation),("h",source.H),("a",source.A),("request",request),("device",source.Device),("c",source.C),("original",original),
                ("action",redo?"inventory.operations.redo":"inventory.operations.compensate"),("phase",redo?"before":"after"),("revision",revision),("next",revision+1));
            await CompensationOperationStore.PublishAsync(db,tx,new(source.H,source.C,source.A,operation,request,source.Device,revision,revision+1,"ports.update",redo?"redo":"undo",original,causal,
                original,"journal",source.Publication.Document.RootSha256,"inventory-request-v2-consent",2,consent.ConsentId,new string('f',64)),Ct);
            await CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,context,consent.ConsentId,request,operation,Ct);causal=operation;lastConsent=consent.ConsentId;
        }
        return new(source,causal,lastConsent,uses);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task RestoreMustRejectConsumedConsentWhoseUndoOrRedoMetadataWasRemoved(bool redo)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);var source=await SeedConfirmedInverse(db,tx,redo);
        var control=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct);Assert.Equal(source.Uses,control.HistoricalConsents);Assert.Equal(source.Uses+1,control.Operations);
        Assert.Equal(true,await Sql(db,tx,"SELECT public.rc_comp_operation_metadata_valid(@op)",("op",source.Operation)));
        await Sql(db,tx,"DELETE FROM inventory_compensation_operation_metadata WHERE operation_id=@op",("op",source.Operation));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,Ct));Assert.Equal(409,error.Status);
        Assert.Equal(1L,await Sql(db,tx,"SELECT count(*) FROM inventory_compensation_consent_use WHERE consent_id=@id",("id",source.Consent)));await tx.RollbackAsync(Ct);
    }
}
