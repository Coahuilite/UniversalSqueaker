// Compile this file into the consuming assembly. No SDK type crosses the loading boundary.
using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace UniversalSqueaker.Sdk;

internal static class UsWire
{
    internal static readonly JsonSerializerOptions Format = new()
    {
        IncludeFields = true,
        IgnoreReadOnlyProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(null, allowIntegerValues: false) }
    };
    internal static string Write<T>(T value) => JsonSerializer.Serialize(value, Format);
    internal static T Read<T>(string value) => JsonSerializer.Deserialize<T>(value, Format)
        ?? throw new JsonException("Empty value");
}

internal class UsTarget
{
    public string Family { get; set; } = "";
    public string Namespace { get; set; } = "";
    public string Target { get; set; } = "";
    public string Child { get; set; } = "";
}

internal sealed class UsPack : UsTarget
{
    public string PackageId { get; set; } = "";
    public string DefName { get; set; } = "";
    public string Key { get; set; } = "";
    public double Weight { get; set; }
    public string[] MappedActions { get; set; } = Array.Empty<string>();
    public string? RecommendedBehaviorSource { get; set; }
    public bool HasAudio { get; set; }
}

internal sealed class UsSelection : UsTarget
{
    public string[] Keys { get; set; } = Array.Empty<string>();
}

internal sealed class UsOverride : UsTarget
{
    public string Action { get; set; } = "";
    public JsonObject Values { get; set; } = new();
}

// A read model, independent of the elected service's author XML grammar.
internal sealed class UsSourceBinding : UsTarget
{
    public string Intent { get; set; } = "";
    public string Source { get; set; } = "";
    public int Semantics { get; set; }
    public UsSourceAction[] Actions { get; set; } = Array.Empty<UsSourceAction>();
    public string[] RejectedTimingActions { get; set; } = Array.Empty<string>();
    public string RejectedTimingXml { get; set; } = "";
}

internal sealed class UsSourceAction
{
    public string Key { get; set; } = "";
    public string[] Requires { get; set; } = Array.Empty<string>();
    public JsonObject Values { get; set; } = new();
}

internal sealed class UsSourceRequest
{
    public string Operation { get; set; } = "";
    public string Xml { get; set; } = "";
    public UsTarget? Address { get; set; }
    public string? Source { get; set; }
}

internal sealed class UsSourceResult
{
    public string Xml { get; set; } = "";
    public UsSourceBinding[] Bindings { get; set; } = Array.Empty<UsSourceBinding>();
}

internal sealed class UsSnapshot
{
    public bool Enabled { get; set; } = true;
    public bool TalkingScaling { get; set; } = true;
    public bool AllowEggs { get; set; }
    public double Activity { get; set; } = 1;
    public double Volume { get; set; } = 1;
    public float FadeStart { get; set; } = 15;
    public float MaxDistance { get; set; } = 50;
    public string SourcesXml { get; set; } = "";
    public UsSelection[] Selections { get; set; } = Array.Empty<UsSelection>();
    public UsOverride[] Overrides { get; set; } = Array.Empty<UsOverride>();
    public string Logging { get; set; } = "Auto";
}

internal sealed class UsCatalog
{
    public UsScalar[] OverrideScalars { get; set; } = Array.Empty<UsScalar>();
    public UsPack[] Packs { get; set; } = Array.Empty<UsPack>();
    public string[] Actions { get; set; } = Array.Empty<string>();
    public string[] Sources { get; set; } = Array.Empty<string>();
    public string[] OtherProducts { get; set; } = Array.Empty<string>();
    public string[] Members { get; set; } = Array.Empty<string>();
    public string[] AvailableFacts { get; set; } = Array.Empty<string>();
    public string[] UnavailablePacks { get; set; } = Array.Empty<string>();
    public string[] SourceDescriptions { get; set; } = Array.Empty<string>();
    public string[] RelativeActions { get; set; } = Array.Empty<string>();
}

// Wire names, types and defaults only. Product storage is private to each SDK.
internal sealed record UsScalar(string Name, string Kind, string Default)
{
    // Frozen v2 baseline. A later Framework appends descriptors to its catalog
    // without changing the set every compatible older service must supply.
    internal static readonly UsScalar[] Known =
    {
        new("Enabled", "bool", "True"), new("TalkingEnabled", "bool", "False"),
        new("SimulationIntervalTicks", "long", "0"), new("InteractionIntervalSeconds", "number", "0"),
        new("Volume", "number", "1"), new("Pitch", "number", "1"),
        new("Scope", "label", "AnyOccurrence"), new("Phase", "label", "WholeProcess"),
        new("NutritionScope", "label", "Any"), new("DrugScope", "label", "Any"),
        new("SelectRequirePlayerControlled", "bool", "True"), new("SelectRequireAwake", "bool", "True"),
        new("SelectRequireNotDowned", "bool", "True")
    };
}

internal sealed class UsExplanation
{
    public string Action { get; set; } = "";
    public string? BaseAction { get; set; }
    public string[]? AllowedScopes { get; set; }
    public bool CanEditSeconds { get; set; }
    public bool CanEditTicks { get; set; }
    public bool UsesSelection { get; set; }
    public bool UsesEat { get; set; }
    public JsonObject Values { get; set; } = new();
    public bool Paused { get; set; }
    public string Failure { get; set; } = "";
    public System.Collections.Generic.Dictionary<string, string> Origins { get; set; } = new(StringComparer.Ordinal);
    public string[] Dependencies { get; set; } = Array.Empty<string>();
}
