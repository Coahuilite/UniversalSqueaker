using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using UniversalSqueaker.Sdk;

namespace UniversalSqueaker;

/// <summary>Closed strict write-contract JSON reader shared by Framework submission and Hosting tests.
/// Read models may grow optional fields via UsWire.Format; write contracts reject unknown or duplicate properties.</summary>
internal static class SubmissionWire
{
    internal static readonly JsonSerializerOptions Strict = new(UsWire.Format)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    internal static UsSnapshot? ReadSnapshot(string body)
        => JsonSerializer.Deserialize<UsSnapshot>(body, Strict);

    internal static BehaviorValues? ReadValues(JsonObject values)
        => values.Deserialize<BehaviorValues>(Strict);

    internal static UsSourceRequest? ReadSourceRequest(string body)
        => JsonSerializer.Deserialize<UsSourceRequest>(body, Strict);
}
