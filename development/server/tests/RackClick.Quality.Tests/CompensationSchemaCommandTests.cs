using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Npgsql;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationSchemaCommandTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private static async Task<(int Exit,string Output)> Run(string input,CancellationToken? ct=null)
    {
        using var reader=new StringReader(input);using var writer=new StringWriter();
        int exit=await CompensationSchemaCommand.RunAsync(reader,writer,ct??Ct);return(exit,writer.ToString());
    }
    private static async Task Rejected(string input,string code="compensation_schema_input_invalid")
    {
        var result=await Run(input);Assert.Equal(1,result.Exit);
        Assert.Equal("{\"schemaVersion\":1,\"status\":\"rejected\",\"code\":\""+code+"\"}"+Environment.NewLine,result.Output);
    }
    [Fact]
    public async Task PolicyReturnsOnlyTheThreeQueueDataExclusionsWithoutDatabaseConfiguration()
    {
        var result=await Run("{\"operation\":\"policy\"}");Assert.Equal(0,result.Exit);
        using var doc=JsonDocument.Parse(result.Output);var root=doc.RootElement;
        Assert.Equal("compensation_schema_policy",root.GetProperty("code").GetString());
        Assert.Equal(CompensationBackupRestoreContract.ValidationQueueTables,root.GetProperty("validationQueueTables").EnumerateArray().Select(x=>x.GetString()!));
        Assert.Equal(CompensationBackupRestoreContract.DumpExclusionArguments,root.GetProperty("dumpExclusionArguments").EnumerateArray().Select(x=>x.GetString()!));
        Assert.Equal(1,result.Output.Count(c=>c=='\n'));
    }
    [Fact]
    public async Task RestoreFilterReturnsOnlyExcludedLineIndexesAndRetainsSchemaAndAllConsentHistory()
    {
        string[] entries=["; synthetic private-path-marker", "1; 1259 900 TABLE public inventory_compensation_group_validation owner",
            "2; 0 900 TABLE DATA public inventory_compensation_group_validation owner",
            "3; 0 901 TABLE DATA public inventory_compensation_journal_validation owner",
            "4; 0 902 TABLE DATA public inventory_compensation_journal_rows_validation owner",
            "5; 0 903 TABLE DATA public inventory_compensation_preview owner",
            "6; 0 904 TABLE DATA public inventory_compensation_consent owner",
            "7; 0 905 TABLE DATA public inventory_compensation_consent_use owner",
            "8; 0 906 TABLE DATA public inventory_compensation_native_reserved owner",
            "9; 0 907 TABLE DATA public inventory_compensation_native_ack owner",
            "10; 0 908 TABLE DATA other inventory_compensation_group_validation owner",
            "11; 0 909 TABLE DATA public inventory_compensation_group_validation_extra owner"];
        var result=await Run(JsonSerializer.Serialize(new{operation="filterRestoreList",archiveList=entries},Json));Assert.Equal(0,result.Exit);
        using var doc=JsonDocument.Parse(result.Output);var root=doc.RootElement;
        Assert.Equal("compensation_restore_list_filtered",root.GetProperty("code").GetString());
        Assert.Equal(entries.Length,root.GetProperty("lineCount").GetInt32());
        int[] excluded=root.GetProperty("excludedLineIndexes").EnumerateArray().Select(x=>x.GetInt32()).ToArray();Assert.Equal(new[]{2,3,4},excluded);
        Assert.Equal(CompensationBackupRestoreContract.SelectRestoreEntries(entries),entries.Where((_,i)=>!excluded.Contains(i)));
        Assert.DoesNotContain("private-path-marker",result.Output,StringComparison.Ordinal);Assert.DoesNotContain("owner",result.Output,StringComparison.Ordinal);
    }
    [Fact]
    public async Task RepeatedQueueEntriesAreExcludedByTheirOwnIndexesWithoutDeduplicatingTheToc()
    {
        string q="2; 0 900 TABLE DATA public inventory_compensation_group_validation owner";
        var result=await Run(JsonSerializer.Serialize(new{operation="filterRestoreList",archiveList=new[]{q,q,"; retained",q}},Json));
        Assert.Equal(0,result.Exit);using var doc=JsonDocument.Parse(result.Output);
        Assert.Equal(new[]{0,1,3},doc.RootElement.GetProperty("excludedLineIndexes").EnumerateArray().Select(x=>x.GetInt32()));
    }
    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{bad}")]
    [InlineData("{\"operation\":\"policy\",}")]
    [InlineData("{/*comment*/\"operation\":\"policy\"}")]
    [InlineData("{\"operation\":\"policy\",\"operation\":\"policy\"}")]
    [InlineData("{\"operation\":\"policy\",\"operati\\u006fn\":\"policy\"}")]
    [InlineData("{\"operation\":\"policy\",\"private-path-marker\":\"ignored\"}")]
    [InlineData("{\"operation\":\"unknown-private-marker\"}")]
    [InlineData("{\"operation\":true}")]
    [InlineData("{\"operation\":\"prepare-runtime\"}")]
    [InlineData("{\"operation\":\"filterRestoreList\",\"archiveList\":null}")]
    [InlineData("{\"operation\":\"filterRestoreList\",\"archiveList\":[123]}")]
    [InlineData("{\"operation\":\"filterRestoreList\",\"archiveList\":[\"line\\nsecond\"]}")]
    [InlineData("{\"operation\":\"filterRestoreList\",\"archiveList\":[\"line\\u0000second\"]}")]
    [InlineData("{\"operation\":\"\\ud800\"}")]
    [InlineData("{\"\\ud800\":\"policy\"}")]
    [InlineData("{\"operation\":\"filterRestoreList\",\"archiveList\":[\"\\udc00\"]}")]
    public Task MalformedOrUnpairedUnicodeIsSanitized(string input)=>Rejected(input);
    [Fact]
    public async Task ValidSupplementaryUnicodeInAFieldNameIsDecodedThenRejectedWithoutACrash()
        =>await Rejected("{\"operation\":\"policy\",\"\\ud83d\\ude00\":\"private-marker\"}");
    [Fact]
    public async Task EscapedKnownPropertyNameStillSelectsPolicy()
    {var result=await Run("{\"operati\\u006fn\":\"policy\"}");Assert.Equal(0,result.Exit);}
    [Theory]
    [InlineData("missing-host")]
    [InlineData("localhost")]
    [InlineData("remote")]
    [InlineData("wrong-db")]
    [InlineData("wrong-owner")]
    [InlineData("missing-password")]
    [InlineData("options")]
    [InlineData("searchpath")]
    [InlineData("passfile")]
    [InlineData("pooling")]
    [InlineData("details")]
    [InlineData("runtime-other")]
    [InlineData("runtime-injection")]
    public async Task PrepareRequiresAnExplicitNativeOwnerConnectionAndMatchingRuntimeBeforeOpeningDatabase(string shape)
    {
        const string suffix="c76d6f6b1caa46dd932c1a04c442ab22";
        string connection="Host=127.0.0.1;Port=55441;Database=rc_db_"+suffix+";Username=rc_owner_"+suffix+";Password=private-password-marker";
        connection=shape switch{
            "missing-host"=>connection.Replace("Host=127.0.0.1;","",StringComparison.Ordinal),
            "localhost"=>connection.Replace("127.0.0.1","localhost",StringComparison.Ordinal),
            "remote"=>connection.Replace("127.0.0.1","192.0.2.99",StringComparison.Ordinal),
            "wrong-db"=>connection.Replace("rc_db_","another_",StringComparison.Ordinal),
            "wrong-owner"=>connection.Replace("rc_owner_","rc_runtime_",StringComparison.Ordinal),
            "missing-password"=>connection.Replace(";Password=private-password-marker","",StringComparison.Ordinal),
            "options"=>connection+";Options=-c role=postgres",
            "searchpath"=>connection+";Search Path=evil,public",
            "passfile"=>connection+";Passfile=C:\\private-path-marker",
            "pooling"=>connection+";Pooling=true",
            "details"=>connection+";Include Error Detail=true",
            _=>connection};
        string runtime=shape=="runtime-other"?"rc_runtime_00000000000000000000000000000001":shape=="runtime-injection"?"runtime;DROP TABLE private_marker":"rc_runtime_"+suffix;
        await Rejected(JsonSerializer.Serialize(new{operation="prepare-runtime",connectionString=connection,runtimeRole=runtime},Json));
    }
    [Fact]
    public async Task OversizedInputIsStoppedAtTheClosedCharacterLimit()
    {
        using var reader=new SpaceReader();using var output=new StringWriter();
        Assert.Equal(1,await CompensationSchemaCommand.RunAsync(reader,output,Ct));
        Assert.InRange(reader.Count,CompensationSchemaCommand.MaximumInputCharacters+1,CompensationSchemaCommand.MaximumInputCharacters+1);
        Assert.Contains("compensation_schema_input_too_large",output.ToString(),StringComparison.Ordinal);
    }
    [Fact]
    public async Task TooManyTocLinesAreRejectedBeforeFiltering()
        =>await Rejected(JsonSerializer.Serialize(new{operation="filterRestoreList",archiveList=Enumerable.Repeat("",100001)},Json));
    [Fact]
    public async Task TooLongTocLineIsRejectedBeforeFiltering()
        =>await Rejected(JsonSerializer.Serialize(new{operation="filterRestoreList",archiveList=new[]{new string('x',8193)}},Json));
    [Fact]
    public async Task InputIoFailureDoesNotReflectItsMessageOrPath()
    {
        using var reader=new FailingReader();using var output=new StringWriter();
        Assert.Equal(1,await CompensationSchemaCommand.RunAsync(reader,output,Ct));
        Assert.Equal("{\"schemaVersion\":1,\"status\":\"rejected\",\"code\":\"compensation_schema_io_failed\"}"+Environment.NewLine,output.ToString());
    }
    [Fact]
    public async Task CancellationEndsAnUncooperativeReaderWithoutPositiveOutput()
    {
        using var reader=new NeverReader();using var output=new StringWriter();using var cancel=CancellationTokenSource.CreateLinkedTokenSource(Ct);cancel.CancelAfter(50);
        Assert.Equal(1,await CompensationSchemaCommand.RunAsync(reader,output,cancel.Token).WaitAsync(TimeSpan.FromSeconds(2),Ct));
        Assert.Contains("compensation_schema_cancelled",output.ToString(),StringComparison.Ordinal);
    }
    [Theory]
    [InlineData("--migrate","cli_mode_conflict")]
    [InlineData("--unknown","compensation_schema_arguments_invalid")]
    public async Task EarlyCliBranchRejectsMixedOrExtraArgumentsBeforeBuildingTheHost(string extra,string code)
    {
        var result=await ProcessRun("{}","--compensation-schema",extra);
        Assert.Equal(1,result.Exit);Assert.Contains(code,result.Output,StringComparison.Ordinal);Assert.Equal("",result.Error);
    }
    [Fact]
    public async Task PolicyProcessIgnoresPoisonedHostConfigurationAndNeverOpensAListener()
    {
        var result=await ProcessRun("{\"operation\":\"policy\"}","--compensation-schema");
        Assert.Equal(0,result.Exit);Assert.Equal("",result.Error);Assert.Contains("compensation_schema_policy",result.Output,StringComparison.Ordinal);
        Assert.DoesNotContain("listening",result.Output,StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private-path-marker",result.Output,StringComparison.Ordinal);
    }
    private static async Task<(int Exit,string Output,string Error)> ProcessRun(string stdin,params string[] arguments)
    {
        var start=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"RackClick.Server.exe")){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=AppContext.BaseDirectory};
        foreach(string arg in arguments)start.ArgumentList.Add(arg);
        start.Environment["ConnectionStrings__RackClick"]="invalid-private-password-marker";
        start.Environment["MfaKeyStore__Enabled"]="true";start.Environment["MfaKeyStore__InstancesRoot"]="C:\\private-path-marker";
        using var process=Process.Start(start)??throw new InvalidOperationException("CLI process unavailable");
        await process.StandardInput.WriteAsync(stdin);process.StandardInput.Close();
        var stdout=process.StandardOutput.ReadToEndAsync(Ct);var stderr=process.StandardError.ReadToEndAsync(Ct);
        try{await process.WaitForExitAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30),Ct);}
        catch{if(!process.HasExited)process.Kill(true);throw;}
        return(process.ExitCode,await stdout,await stderr);
    }
    private sealed class SpaceReader:TextReader
    {
        public int Count {get;private set;}
        public override ValueTask<int> ReadAsync(Memory<char> buffer,CancellationToken ct=default)
        {buffer.Span.Fill(' ');Count+=buffer.Length;return ValueTask.FromResult(buffer.Length);}
    }
    private sealed class FailingReader:TextReader
    {public override ValueTask<int> ReadAsync(Memory<char> buffer,CancellationToken ct=default)=>ValueTask.FromException<int>(new IOException("C:\\private-path-marker private-password-marker"));}
    private sealed class NeverReader:TextReader
    {public override ValueTask<int> ReadAsync(Memory<char> buffer,CancellationToken ct=default)=>new(new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously).Task);}
}

// This tests the existing private version-reader matrix only, not a successful
// backup for a faked migration history. Every change is rolled back on the same
// synthetic source48 connection; no schema object or receipt is manufactured.
[Collection("CompensationSchema49")]
public sealed class CompensationSchemaBackupVersionTests
{
    [Theory]
    [InlineData(44,false)][InlineData(45,true)][InlineData(46,true)][InlineData(47,true)][InlineData(48,true)][InlineData(49,true)][InlineData(50,true)][InlineData(51,true)][InlineData(52,true)][InlineData(53,false)]
    public async Task BackupVersionReaderAcceptsOnlyTheClosedContiguousFortyFiveToFiftyTwoMatrix(int last,bool accepted)
    {
        var ct=TestContext.Current.CancellationToken;await using var db=await CompensationMigration49Tests.Open();await using var tx=await db.BeginTransactionAsync(ct);
        await CompensationMigration49Tests.Sql(db,tx,"DELETE FROM schema_migration WHERE version>@last; INSERT INTO schema_migration(version,digest) SELECT n,repeat('A',64) FROM generate_series(1,@last)n ON CONFLICT DO NOTHING",("last",last));
        var method=typeof(InventoryStore).Assembly.GetType("RackClick.Server.MfaBackupInventoryCommand")!
            .GetMethod("ValidateSchemaVersion",BindingFlags.Static|BindingFlags.NonPublic)!;
        var call=(Task)method.Invoke(null,[db,tx,ct])!;
        if(accepted)await call;else{var error=await Assert.ThrowsAnyAsync<Exception>(()=>call);Assert.Equal("Rejected",error.GetType().Name);}
        await tx.RollbackAsync(ct);
    }
}
