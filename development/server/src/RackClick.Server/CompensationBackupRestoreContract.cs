namespace RackClick.Server;

/// <summary>Fixed schema49 backup transport policy. Exclude queue DATA only;
/// keep schema, original capture xids, origins and complete consent/use history.
/// This component never invokes pg_dump/pg_restore or writes an archive.</summary>
public static class CompensationBackupRestoreContract
{
    public static IReadOnlyList<string> ValidationQueueTables{get;}=Array.AsReadOnly(new[]{
        "public.inventory_compensation_group_validation","public.inventory_compensation_journal_validation","public.inventory_compensation_journal_rows_validation"});
    public static IReadOnlyList<string> DumpExclusionArguments{get;}=Array.AsReadOnly(ValidationQueueTables.Select(n=>"--exclude-table-data="+n).ToArray());
    public static IReadOnlyList<string> SelectRestoreEntries(IEnumerable<string> archiveList)
    {
        ArgumentNullException.ThrowIfNull(archiveList);var selected=new List<string>();
        foreach(string line in archiveList)
        {
            if(line is null)throw new ArgumentException("Invalid archive list");
            // pg_restore --list metadata, not archive SQL. Names here are three
            // closed ASCII identifiers; never broaden to prefixes or schemas.
            // Keep comments, queue TABLE definitions, sequences and every other
            // DATA entry, including used consent/ACK/dependent metadata history.
            string[] fields=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            bool queue=fields.Length>=8&&fields[0].EndsWith(';')&&long.TryParse(fields[0].AsSpan(0,fields[0].Length-1),out _)
                &&long.TryParse(fields[1],out _)&&long.TryParse(fields[2],out _)&&fields[3]=="TABLE"&&fields[4]=="DATA"
                &&ValidationQueueTables.Contains(fields[5]+"."+fields[6],StringComparer.Ordinal);
            if(!queue)selected.Add(line);
        }
        return selected.AsReadOnly();
    }
}
