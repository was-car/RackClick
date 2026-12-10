namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddCustomerDocumentProfile(Dictionary<string,object?> paths, Dictionary<string,object?> schemas)
    {
        object field(int maximum, string description) => Obj(("type","string"),("maxLength",maximum),("description",description));
        var profile = (Dictionary<string,object?>)Shape(["technician","projectTitle","notes","logoPngBase64"],
            ("technician",field(160,"Document technician, single line, literal text including empty.")),
            ("projectTitle",field(200,"Document title, single line, literal text including empty.")),
            ("notes",field(2000,"Literal document notes. CR, LF and tab are allowed.")),
            ("logoPngBase64",Obj(("type","string"),("format","byte"),("nullable",true),("maxLength",CustomerDocumentProfile.MaximumBase64Length),
                ("description","Canonical base64 of a validated static PNG, at most 128 KiB and 512 by 512 pixels. Null clears the logo."))));
        profile["additionalProperties"] = false;
        schemas["CustomerDocumentProfile"] = profile;
        object date = Obj(("type","string"),("format","date-time"),("nullable",true),
            ("description","UTC timestamp of the local database write. Null until the profile is first saved."));
        schemas["CustomerDocumentProfileResponse"] = Shape(["customerId","revision","profile","createdAt","updatedAt"],
            ("customerId",Text("uuid")),("revision",Obj(("type","integer"),("format","int64"),("minimum",1),("maximum",9007199254740991L))),
            ("profile",Ref("CustomerDocumentProfile")),("createdAt",date),("updatedAt",date));
        var get = (Dictionary<string,object?>)Operation("readCustomerDocumentProfile",
            "Requires current inventory.read for this customer. Existing customers without a profile return empty texts and a null logo.",
            "200",Ref("CustomerDocumentProfileResponse"),customer:true,etag:true);
        ((Dictionary<string,object?>)get["responses"]!)["404"] = Response("Customer absent or outside visible scope.",Ref("Error"));
        var put = (Dictionary<string,object?>)Operation("setCustomerDocumentProfile",
            "Replace all four fields with inventory.read and customer.manage for this customer. A committed retry returns the original revision and profile.",
            "200",Ref("CustomerDocumentProfileResponse"),"CustomerDocumentProfile",mutation:true,customer:true,etag:true);
        var parameters = (List<object>)put["parameters"]!;
        parameters.Add(Header("If-Match","Original quoted customer revision, including on retry."));
        parameters.Add(Header("Idempotency-Key","Nonempty UUID for this actor and intent.",Text("uuid")));
        parameters.Add(Header("X-RackClick-Actor","UUID of the original authenticated actor.",Text("uuid")));
        ((Dictionary<string,object?>)put["requestBody"]!)["description"] = "JSON document profile. Maximum 262144 bytes.";
        var responses = (Dictionary<string,object?>)put["responses"]!;
        responses["404"] = Response("Customer absent or outside visible scope.",Ref("Error"));
        responses["409"] = Response("Key already used for a different intent, changed actor, or customer revision exhausted.",Ref("Error"));
        responses["412"] = Response("Customer revision changed.",Ref("Error"));
        responses["413"] = Response("Request exceeds 262144 bytes.",Ref("Error"));
        responses["422"] = Response("Invalid document profile, logo, actor, key or revision.",Ref("Error"));
        responses["428"] = Response("If-Match revision is required.",Ref("Error"));
        paths["/api/v1/customers/{id}/document-profile"] = Obj(("get",get),("put",put));
    }
}
