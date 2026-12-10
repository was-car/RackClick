using System.Text.Json;
using System.Text;
using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Literal document fields belonging to one customer. Empty text and an absent logo are valid.</summary>
public sealed record CustomerDocumentProfile(string Technician, string ProjectTitle, string Notes, string? LogoPngBase64)
{
    public static CustomerDocumentProfile Empty { get; } = new("", "", "", null);
    internal const int MaximumLogoBytes = DocumentLogoPng.MaximumBytes;
    internal const int MaximumBase64Length = ((MaximumLogoBytes + 2) / 3) * 4;

    public static CustomerDocumentProfile Parse(JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object) throw Invalid();
        try
        {
            var fields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in input.EnumerateObject())
                if (field.Name is not ("technician" or "projectTitle" or "notes" or "logoPngBase64") || !fields.Add(field.Name))
                    throw Invalid();
            if (fields.Count != 4) throw Invalid();
            string technician = ReadText(input, "technician", 160);
            string title = ReadText(input, "projectTitle", 200);
            string notes = ReadText(input, "notes", 2000);
            var logo = input.GetProperty("logoPngBase64");
            if (logo.ValueKind == JsonValueKind.Null) return new(technician, title, notes, null);
            if (logo.ValueKind != JsonValueKind.String) throw InvalidLogo();
            string base64 = logo.GetString()!;
            if (base64.Length is 0 or > MaximumBase64Length) throw InvalidLogo();
            byte[] bytes;
            try { bytes = Convert.FromBase64String(base64); }
            catch (FormatException) { throw InvalidLogo(); }
            if (bytes.Length > MaximumLogoBytes || Convert.ToBase64String(bytes) != base64) throw InvalidLogo();
            DocumentLogoPng.Validate(bytes);
            return new(technician, title, notes, base64);
        }
        catch (InvalidOperationException) { throw Invalid(); } // Malformed escaped UTF-16 in a JSON string.
    }

    private static DomainError Invalid() => new(422, "document_profile_invalid");
    private static DomainError InvalidLogo() => new(422, "document_logo_invalid");
    private static string ReadText(JsonElement input, string name, int maximum)
    {
        var field = input.GetProperty(name);
        if (field.ValueKind != JsonValueKind.String) throw Invalid();
        string value = field.GetString()!;
        if (name != "notes" && value.Any(char.IsControl)) throw Invalid();
        if (value.EnumerateRunes().Any(rune => (rune.Value & 0xffff) >= 0xfffe)) throw Invalid();
        try { return FreeText.Validate(value, maximum); }
        catch (DomainError) { throw Invalid(); }
    }

    // The caller holds the customer's row lock, or reads it in a consistent export transaction.
    internal static async Task<CustomerDocumentProfile> Read(NpgsqlConnection db, NpgsqlTransaction tx,
        Guid house, Guid customer, CancellationToken ct, bool includeLogo = true)
        => await ReadStored(db, tx, house, customer, ct, includeLogo) ?? Empty;

    internal static async Task<CustomerDocumentProfile?> ReadStored(NpgsqlConnection db, NpgsqlTransaction tx,
        Guid house, Guid customer, CancellationToken ct, bool includeLogo = true)
        => (await ReadRow(db, tx, house, customer, ct, includeLogo))?.Profile;

    internal sealed record StoredProfile(CustomerDocumentProfile Profile, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

    internal static async Task<StoredProfile?> ReadRow(NpgsqlConnection db, NpgsqlTransaction tx,
        Guid house, Guid customer, CancellationToken ct, bool includeLogo = true)
    {
        await using var cmd = new NpgsqlCommand("""
            SELECT technician,project_title,notes,CASE WHEN @includeLogo THEN logo_png END,created_at,updated_at
            FROM public.customer_document_profile
            WHERE systemhaus_id=@house AND customer_id=@customer
            """, db, tx);
        cmd.Parameters.AddWithValue("house", house);
        cmd.Parameters.AddWithValue("customer", customer);
        cmd.Parameters.AddWithValue("includeLogo", includeLogo);
        await using var row = await cmd.ExecuteReaderAsync(ct);
        if (!await row.ReadAsync(ct)) return null;
        string? logo = null;
        if (!row.IsDBNull(3))
        {
            var bytes = row.GetFieldValue<byte[]>(3);
            DocumentLogoPng.Validate(bytes);
            logo = Convert.ToBase64String(bytes);
        }
        return new(new(row.GetString(0), row.GetString(1), row.GetString(2), logo),
            row.GetFieldValue<DateTimeOffset>(4), row.GetFieldValue<DateTimeOffset>(5));
    }

    // Input is the validated profile from Parse, or Empty for an explicit reset.
    internal async Task<(DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)> Save(NpgsqlConnection db, NpgsqlTransaction tx,
        Guid house, Guid customer, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO public.customer_document_profile(systemhaus_id,customer_id,technician,project_title,notes,logo_png)
            VALUES(@house,@customer,@technician,@title,@notes,@logo)
            ON CONFLICT(systemhaus_id,customer_id) DO UPDATE SET technician=excluded.technician,
                project_title=excluded.project_title,notes=excluded.notes,logo_png=excluded.logo_png,
                updated_at=greatest(customer_document_profile.updated_at,statement_timestamp())
            RETURNING created_at,updated_at
            """, db, tx);
        cmd.Parameters.AddWithValue("house", house);
        cmd.Parameters.AddWithValue("customer", customer);
        cmd.Parameters.AddWithValue("technician", Technician);
        cmd.Parameters.AddWithValue("title", ProjectTitle);
        cmd.Parameters.AddWithValue("notes", Notes);
        cmd.Parameters.AddWithValue("logo", NpgsqlDbType.Bytea, LogoPngBase64 is null ? DBNull.Value : Convert.FromBase64String(LogoPngBase64));
        await using var row = await cmd.ExecuteReaderAsync(ct);
        if (!await row.ReadAsync(ct)) throw new InvalidOperationException("Saved customer profile missing.");
        return (row.GetFieldValue<DateTimeOffset>(0), row.GetFieldValue<DateTimeOffset>(1));
    }
}

public sealed record CustomerDocumentProfileResponse(Guid CustomerId, long Revision, CustomerDocumentProfile Profile,
    DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt);

// Applied only to PUT /customers/{id}/document-profile, after routing.
internal sealed class DocumentProfileBodyLimit
{
    internal const int Bytes = 256 * 1024;
}
