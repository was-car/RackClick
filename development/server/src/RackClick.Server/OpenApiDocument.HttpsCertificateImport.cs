namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddHttpsCertificateImports(Dictionary<string,object?> paths, Dictionary<string,object?> schemas)
    {
        var binary = Obj(("type", "string"), ("format", "byte"), ("writeOnly", true), ("maxLength", 1398104));
        var password = Obj(("type", "string"), ("format","password"), ("writeOnly",true), ("maxLength",1024));
        var pin = Obj(("type", "string"), ("pattern", "^[a-fA-F0-9]{64}$"));
        schemas["CertificateUploadPreview"] = Shape(["pfxBase64","password"], ("pfxBase64",binary), ("password",password));
        schemas["CertificateUploadApply"] = Shape(["pfxBase64","password","expectedActiveSha256","expectedCandidateSha256","accountPassword","operationId"],
            ("pfxBase64",binary), ("password",password), ("expectedActiveSha256",pin), ("expectedCandidateSha256",pin),
            ("accountPassword",password), ("operationId",Text("uuid")));
        schemas["CertificatePreviewResult"] = Shape(["activeSha256","candidateSha256","expiresUtc"],
            ("activeSha256",pin), ("candidateSha256",pin), ("expiresUtc",Text("date-time")), ("subject",Text()), ("issuer",Text()),
            ("notBeforeUtc",Text("date-time")));
        var nullableText = Obj(("type","string"),("nullable",true));
        schemas["CertificateOperationReceipt"] = Shape(["operationId","status"], ("operationId",Text("uuid")),
            ("status",Obj(("type","string"), ("enum",new[] {"pending","applied","failed"}))), ("code",nullableText), ("activeSha256",nullableText));
        foreach (bool apply in new[] {false,true})
        {
            string status = apply ? "202" : "200";
            string name = apply ? "CertificateUploadApply" : "CertificateUploadPreview";
            var operation = (Dictionary<string,object?>)Operation(apply ? "applyHttpsCertificate" : "previewHttpsCertificate",
                "Requires HTTPS, global security.manage + systemhaus.manage and CSRF. Apply also reauthenticates and binds both certificate fingerprints.",
                status, Ref(apply ? "CertificateOperationReceipt" : "CertificatePreviewResult"), mutation:true);
            operation["requestBody"] = Obj(("required",true), ("description","Password-protected PFX/P12, up to 1 MiB decoded."),
                ("content",Obj(("application/json",Obj(("schema",Ref(name)))))));
            var responses = (Dictionary<string,object?>)operation["responses"]!;
            if (apply) responses["202"] = Response("Accepted work. Poll operation receipt for verified HTTPS or a reported failure.",Ref("CertificateOperationReceipt"));
            foreach (var code in new[] {"409","413","415","422","429"}) responses[code] = Response("Request rejected.",Ref("Error"));
            paths[HttpsCertificateImport.Route+(apply?"/apply":"/preview")] = Obj(("post",operation));
        }
        var poll = (Dictionary<string,object?>)Operation("readHttpsCertificateOperation","Durable receipt of the initiating administrator in the same Systemhaus. An interrupted application with no verified outcome remains unconfirmed and is never automatically repeated.",
            "200",Ref("CertificateOperationReceipt"));
        poll["parameters"] = new[] { Obj(("in","path"),("name","operationId"),("required",true),("schema",Text("uuid"))) };
        ((Dictionary<string,object?>)poll["responses"]!)["404"] = Response("Operation unavailable.",Ref("Error"));
        paths[HttpsCertificateImport.Route+"/operations/{operationId}"] = Obj(("get",poll));
    }
}
