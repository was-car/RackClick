using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using System.Xml;
using System.Runtime.Serialization.Json;

// Private, bounded IPC with the authenticated HTTP host. No paths or commands are accepted.
public sealed class RackClickDashboardCertificateInput : IDisposable
{
    const int MaxPfx = 1048576;
    const int MaxBase64 = ((MaxPfx + 2) / 3) * 4;
    const int MaxRequest = MaxBase64 + 8192; // JSON syntax and escaped password (up to 1024 UTF-16 units)

    public string Operation { get; private set; }
    public byte[] Pfx { get; private set; }
    public SecureString Password { get; private set; }
    public string Active { get; private set; }
    public string Candidate { get; private set; }

    static Exception Invalid() { return new InvalidDataException("lab_request_invalid"); }

    static string Pin(string text)
    {
        if (text.Length != 64) throw Invalid();
        foreach (char c in text) if (!Uri.IsHexDigit(c)) throw Invalid();
        return text.ToLowerInvariant();
    }

    public static RackClickDashboardCertificateInput FromStdin()
    {
        if (!Console.IsInputRedirected) throw Invalid();
        var buffer = new byte[MaxRequest + 1];
        var result = new RackClickDashboardCertificateInput();
        try {
            int count = 0;
            using (var stream = Console.OpenStandardInput()) {
                while (count < buffer.Length) {
                    int n = stream.Read(buffer, count, buffer.Length - count);
                    if (n == 0) break;
                    count += n;
                }
            }
            if (count > MaxRequest) throw new InvalidDataException("pfx_size_invalid");
            int offset = count >= 3 && buffer[0] == 239 && buffer[1] == 187 && buffer[2] == 191 ? 3 : 0;
            var quotas = new XmlDictionaryReaderQuotas { MaxDepth = 3, MaxStringContentLength = MaxRequest };
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(buffer, offset, count - offset, Encoding.UTF8, quotas, null)) {
                reader.MoveToContent();
                // The JSON reader maps a leading "__type" property to an XML attribute.
                if (reader.LocalName != "root" || reader.GetAttribute("type") != "object" ||
                    reader.GetAttribute("__type") != null || reader.IsEmptyElement)
                    throw Invalid();
                reader.ReadStartElement();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                while (reader.MoveToContent() == XmlNodeType.Element) {
                    string name = reader.LocalName;
                    if (reader.NamespaceURI.Length != 0 || reader.GetAttribute("type") != "string" || !seen.Add(name))
                        throw Invalid();
                    switch (name) {
                        case "operation":
                            result.Operation = reader.ReadElementContentAsString();
                            break;
                        case "password":
                            string pass = reader.ReadElementContentAsString();
                            if (pass.Length == 0 || pass.Length > 1024 || pass.IndexOf('\0') >= 0) throw Invalid();
                            result.Password = new SecureString();
                            foreach (char c in pass) result.Password.AppendChar(c);
                            result.Password.MakeReadOnly();
                            break;
                        case "pfxBase64":
                            string encoded = reader.ReadElementContentAsString();
                            if (encoded.Length > MaxBase64) throw new InvalidDataException("pfx_size_invalid");
                            try { result.Pfx = Convert.FromBase64String(encoded); }
                            catch (FormatException) { throw new InvalidDataException("pfx_invalid"); }
                            if (result.Pfx.Length == 0 || result.Pfx.Length > MaxPfx)
                                throw new InvalidDataException("pfx_size_invalid");
                            break;
                        case "expectedActiveSha256":
                            result.Active = Pin(reader.ReadElementContentAsString());
                            break;
                        case "expectedCandidateSha256":
                            result.Candidate = Pin(reader.ReadElementContentAsString());
                            break;
                        default: throw Invalid();
                    }
                }
                reader.ReadEndElement();
                if (reader.MoveToContent() != XmlNodeType.None) throw Invalid();
            }
            if (result.Pfx == null || result.Password == null) throw Invalid();
            if (result.Operation == "apply" && result.Active != null && result.Candidate != null) return result;
            if (result.Operation == "preview" && result.Active == null && result.Candidate == null) return result;
            throw Invalid();
        } catch (XmlException) {
            result.Dispose();
            throw Invalid();
        } catch {
            result.Dispose();
            throw;
        } finally { Array.Clear(buffer, 0, buffer.Length); }
    }

    public void Dispose()
    {
        if (Password != null) { Password.Dispose(); Password = null; }
        if (Pfx != null) { Array.Clear(Pfx, 0, Pfx.Length); Pfx = null; }
    }
}
