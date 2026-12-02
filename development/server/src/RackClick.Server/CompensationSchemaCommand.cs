using System.Data;
using System.Data.Common;
using System.Text;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Closed local schema49 operator bridge. Explicit database-owner
/// credentials are its only database authority; never a browser/listener mode.
/// Research/reuse: RecoveryAdministrator, MfaBackupInventoryCommand and the
/// approved schema49 administration/backup contracts. The generic BCL builder
/// enumerates explicitly supplied keys before Npgsql applies any defaults.
/// https://www.npgsql.org/doc/basic-usage.html
/// https://learn.microsoft.com/dotnet/api/system.data.common.dbconnectionstringbuilder
/// </summary>
public static class CompensationSchemaCommand
{
    public const int MaximumInputCharacters=4*1024*1024;
    public const int MaximumArchiveListBytes=4*1024*1024;
    public const int MaximumArchiveListLines=100000;
    public const int MaximumArchiveLineCharacters=8192;
    private static readonly UTF8Encoding StrictUtf8=new(false,true);
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private sealed class Rejected(string code):Exception { public string Code=>code; }
    private static Rejected Invalid()=>new("compensation_schema_input_invalid");
    public static async Task<int> RunAsync(TextReader input,TextWriter output,CancellationToken ct)
    {
        bool committed=false;
        try
        {
            ct.ThrowIfCancellationRequested();
            string text=await ReadBounded(input,ct);
            using var document=Parse(text);var fields=Fields(document.RootElement);
            string operation=Text(fields,"operation");object result;
            switch(operation)
            {
                case "policy":
                    Exact(fields,"operation");
                    result=new{schemaVersion=1,status="ready",code="compensation_schema_policy",
                        validationQueueTables=CompensationBackupRestoreContract.ValidationQueueTables,
                        dumpExclusionArguments=CompensationBackupRestoreContract.DumpExclusionArguments};
                    break;
                case "filterRestoreList":
                    Exact(fields,"operation","archiveList");
                    string[] entries=ArchiveList(fields["archiveList"]);
                    var selected=CompensationBackupRestoreContract.SelectRestoreEntries(entries);
                    var excluded=new List<int>();int retained=0;
                    for(int i=0;i<entries.Length;i++)
                        if(retained<selected.Count&&StringComparer.Ordinal.Equals(entries[i],selected[retained]))retained++;
                        else excluded.Add(i);
                    if(retained!=selected.Count)throw new InvalidOperationException("Restore list contract changed");
                    // The caller already has the authenticated TOC and applies
                    // these zero-based indexes locally. No line, path, owner or
                    // arbitrary archive text is reflected through diagnostics.
                    result=new{schemaVersion=1,status="ready",code="compensation_restore_list_filtered",
                        lineCount=entries.Length,excludedLineIndexes=excluded};
                    break;
                case "prepare-runtime":
                    Exact(fields,"operation","connectionString","runtimeRole");
                    string role=Text(fields,"runtimeRole");
                    string connection=Connection(Text(fields,"connectionString"),role);
                    var validation=await Prepare(connection,role,ct);committed=true;
                    result=new{schemaVersion=1,status="prepared",code="compensation_runtime_prepared",validation};
                    break;
                default:throw Invalid();
            }
            ct.ThrowIfCancellationRequested();await Reply(output,result,ct);return 0;
        }
        catch(Rejected error){return await Reject(output,error.Code);}
        catch(DomainError error)
        {
            string code=error.Code is "compensation_owner_required" or "compensation_schema49_required" or "compensation_schema50_required" or "compensation_schema51_required"
                or "compensation_runtime_role_invalid" or "compensation_runtime_role_rejected" or "compensation_restore_invalid"
                or "compensation_restore_queue_not_empty" or "migration_digest_mismatch" or "schema_version_unsupported"
                ?error.Code:"compensation_schema_failed";
            return await Reject(output,code);
        }
        catch(NpgsqlException){return await Reject(output,committed?"compensation_schema_commit_uncertain":"compensation_schema_database_rejected");}
        catch(OperationCanceledException){return await Reject(output,committed?"compensation_schema_commit_uncertain":"compensation_schema_cancelled");}
        catch(IOException){return await Reject(output,committed?"compensation_schema_commit_uncertain":"compensation_schema_io_failed");}
        catch(Exception)
        {
            // Final local-process boundary, matching RecoveryAdministrator:
            // no exception text/stack/connection can escape through the CLI.
            return await Reject(output,committed?"compensation_schema_commit_uncertain":"compensation_schema_failed");
        }
    }
    private static async Task<string> ReadBounded(TextReader input,CancellationToken ct)
    {
        var buffer=new char[8192];var text=new StringBuilder(4096);
        try
        {
            while(true)
            {
                ct.ThrowIfCancellationRequested();int maximum=Math.Min(buffer.Length,MaximumInputCharacters-text.Length+1);
                int count=await input.ReadAsync(buffer.AsMemory(0,maximum),ct).AsTask().WaitAsync(ct);
                if(count==0)break;
                if(count>maximum||text.Length+count>MaximumInputCharacters)throw new Rejected("compensation_schema_input_too_large");
                text.Append(buffer,0,count);
            }
            string value=text.ToString();
            try{_=StrictUtf8.GetByteCount(value);}catch(EncoderFallbackException){throw Invalid();}
            return value;
        }
        finally{Array.Clear(buffer);text.Clear();}
    }
    private static JsonDocument Parse(string text)
    {
        try
        {
            var document=JsonDocument.Parse(text,new JsonDocumentOptions{MaxDepth=3,AllowTrailingCommas=false,CommentHandling=JsonCommentHandling.Disallow});
            if(document.RootElement.ValueKind==JsonValueKind.Object)return document;
            document.Dispose();throw Invalid();
        }
        catch(JsonException){throw Invalid();}
    }
    private static Dictionary<string,JsonElement> Fields(JsonElement root)
    {
        var result=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var property in root.EnumerateObject())
            if(!TryName(property,out string name)||!result.TryAdd(name,property.Value))throw Invalid();
        return result;
    }
    private static void Exact(Dictionary<string,JsonElement> fields,params string[] names)
    {if(fields.Count!=names.Length||fields.Keys.Any(n=>!names.Contains(n,StringComparer.Ordinal)))throw Invalid();}
    private static bool TryName(JsonProperty property,out string text)
    {
        try{text=property.Name;return true;}
        catch(InvalidOperationException){text="";return false;}
    }
    private static bool TryText(JsonElement value,out string text)
    {
        text="";if(value.ValueKind!=JsonValueKind.String)return false;
        try{text=value.GetString()??"";return true;}
        catch(InvalidOperationException){return false;}
    }
    private static string Text(Dictionary<string,JsonElement> fields,string name)
    {if(!fields.TryGetValue(name,out var value)||!TryText(value,out string text))throw Invalid();return text;}
    private static string[] ArchiveList(JsonElement value)
    {
        if(value.ValueKind!=JsonValueKind.Array||value.GetArrayLength() is <1 or >MaximumArchiveListLines)throw Invalid();
        var result=new string[value.GetArrayLength()];long bytes=0;int index=0;
        foreach(var element in value.EnumerateArray())
        {
            if(!TryText(element,out string line)||line.Length>MaximumArchiveLineCharacters
                ||line.Any(c=>char.IsControl(c)&&c!='\t'))throw Invalid();
            try{bytes+=StrictUtf8.GetByteCount(line)+1L;}catch(EncoderFallbackException){throw Invalid();}
            if(bytes>MaximumArchiveListBytes)throw Invalid();result[index++]=line;
        }
        return result;
    }
    private static string Connection(string value,string runtime)
    {
        if(value.Length is <1 or >16384)throw Invalid();
        DbConnectionStringBuilder raw;NpgsqlConnectionStringBuilder settings;
        try{raw=new DbConnectionStringBuilder{ConnectionString=value};settings=new NpgsqlConnectionStringBuilder(value);}
        catch(ArgumentException){throw Invalid();}
        var keys=raw.Keys.Cast<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] allowed=["Host","Port","Database","Username","Password","SSL Mode","Timeout","Command Timeout","Include Error Detail"];
        if(keys.Any(k=>!allowed.Contains(k,StringComparer.OrdinalIgnoreCase))
            ||new[]{"Host","Port","Database","Username","Password"}.Any(k=>!keys.Contains(k))
            ||settings.Host!="127.0.0.1"||settings.Port is <1024 or >65535||settings.Database is not{Length:38} database
            ||!database.StartsWith("rc_db_",StringComparison.Ordinal))throw Invalid();
        string suffix=database[6..];
        if(!Guid.TryParseExact(suffix,"N",out var id)||id==Guid.Empty||suffix!=id.ToString("N")
            ||settings.Username!="rc_owner_"+suffix||runtime!="rc_runtime_"+suffix
            ||settings.Password is not{Length:>0 and <=1024} password||password.Any(char.IsControl)
            ||settings.IncludeErrorDetail||(keys.Contains("SSL Mode")&&settings.SslMode!=SslMode.Disable)
            ||(keys.Contains("Timeout")&&settings.Timeout is <1 or >120)
            ||(keys.Contains("Command Timeout")&&settings.CommandTimeout is <1 or >120))throw Invalid();
        // Do not inherit PG*, configuration, passfiles, GSS/OS credentials,
        // search-path/role options or a pooled privileged session.
        settings.Pooling=false;settings.Multiplexing=false;settings.PersistSecurityInfo=false;settings.IncludeErrorDetail=false;
        settings.LogParameters=false;settings.SslMode=SslMode.Disable;settings.GssEncryptionMode=GssEncryptionMode.Disable;
        settings.Enlist=false;settings.Timeout=10;settings.CommandTimeout=30;settings.Options="";
        settings.SearchPath="pg_catalog,public";settings.ApplicationName="RackClick.CompensationSchemaCommand";
        return settings.ConnectionString;
    }
    private static async Task<CompensationRestoreValidation> Prepare(string connection,string role,CancellationToken ct)
    {
        await using var db=new NpgsqlConnection(connection);await db.OpenAsync(ct);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
        await CompensationSchemaAdministration.GrantRuntimeAsync(db,tx,role,ct);
        var validation=await CompensationSchemaAdministration.ValidateRestoreAsync(db,tx,ct);
        try{await tx.CommitAsync(ct);}
        catch(Exception error)when(error is NpgsqlException or OperationCanceledException)
        {throw new Rejected("compensation_schema_commit_uncertain");}
        return validation;
    }
    private static async Task Reply(TextWriter output,object value,CancellationToken ct)
    {await output.WriteLineAsync(JsonSerializer.Serialize(value,Json).AsMemory(),ct).WaitAsync(ct);await output.FlushAsync(ct).WaitAsync(ct);}
    private static async Task<int> Reject(TextWriter output,string code)
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(1));
        try{await Reply(output,new{schemaVersion=1,status="rejected",code},timeout.Token);}
        catch(Exception){/* A broken output stream cannot turn failure into success. */}
        return 1;
    }
}
