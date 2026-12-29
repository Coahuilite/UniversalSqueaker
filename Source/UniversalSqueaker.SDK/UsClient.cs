using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using UniversalSqueaker.Hosting;

namespace UniversalSqueaker.Sdk;

/// <summary>Compile in the Mod calling Attach. Resolve authenticates this assembly, including
/// during initialization. Only native types, strings and BCL delegates cross into the service.</summary>
internal sealed class UsClient
{
    private readonly UsHostBinding binding;
    internal UsClient(UsHostBinding binding) => this.binding = binding ?? throw new ArgumentNullException(nameof(binding));
    internal bool Accepted => binding.IsAccepted;
    internal bool Ready => binding.IsReady;
    internal string PackageId => binding.PackageId;
    internal string Failure => binding.Failure;
    internal Delegate? Resolve(string id, int major) => binding.Resolve(id, major);
    // Added in Framework 0.8.4. A missing capability or package never means zero volume.
    internal double? PackVolume(string defName)
        => binding.Resolve("us.audio.packVolume", 1) is Func<string, double?> read ? read(defName) : null;

    internal bool CanWrite => Accepted && binding.Resolve("us.configuration.owner", 1) is Func<bool> owns && owns();
    internal bool DelegateTo(string packageId) => Accepted
        && binding.Resolve("us.configuration.delegate", 1) is Func<string, bool> change && change(packageId);

    internal void OnCatalog(Action<UsCatalog> receive)
    {
        if (receive == null) throw new ArgumentNullException(nameof(receive));
        if (binding.Resolve("us.configuration.catalog", 1) is not Action<Action<string>> register)
            throw new InvalidOperationException("ConfigurationCatalogUnavailable");
        register(json => receive(UsWire.Read<UsCatalog>(json)));
    }

    internal string Validate(UsSnapshot snapshot) => Submit("us.configuration.validate", snapshot);
    internal string Publish(UsSnapshot snapshot) => Submit("us.configuration.publish", snapshot);
    internal UsSourceResult? Sources(UsSourceRequest request)
        => binding.Resolve("us.configuration.sources", 1) is Func<string, string> prepare
            ? UsWire.Read<UsSourceResult>(prepare(UsWire.Write(request))) : null;
    private string Submit(string capability, UsSnapshot snapshot)
        => CanWrite && binding.Resolve(capability, 1) is Func<string, string> submit
            ? submit(UsWire.Write(snapshot)) : "ConfigurationUnavailable";

    internal UsExplanation[] Explain(UsTarget target)
        => binding.Resolve("us.configuration.explain", 1) is Func<string, string> explain
            ? UsWire.Read<UsExplanation[]>(explain(UsWire.Write(target))) : Array.Empty<UsExplanation>();

    internal string Observe(string query) => binding.Resolve("us.diagnostics.history", 1) is Func<string, string> observe
        ? observe(query) : "";
}

// The v2 sparse scalar convention. A future service may add a field, never
// reinterpret a baseline field, an address, a response list or timing evidence.
internal static class OverrideScalars
{
    internal static string Field(this UsScalar scalar) => scalar.Name == "Phase" ? "eatPhase"
        : char.ToLowerInvariant(scalar.Name[0]) + scalar.Name.Substring(1);
    internal static string Presence(this UsScalar scalar) => scalar.Name == "Phase" ? "hasEatPhase" : "has" + scalar.Name;

    internal static UsScalar[] Fields(UsCatalog catalog)
    {
        if (catalog.OverrideScalars.Length == 0) return UsScalar.Known;
        // An unimplemented encoding for an added field leaves that field opaque.
        // Changing the encoding or default of a baseline field is incompatible.
        var fields = catalog.OverrideScalars.Where(s => s.Kind is "bool" or "number" or "long" or "label"
            || UsScalar.Known.Any(k => k.Name == s.Name)).ToArray();
        if (fields.Any(s => string.IsNullOrEmpty(s.Name) || !char.IsAsciiLetterUpper(s.Name[0])
                || !s.Name.All(char.IsAsciiLetterOrDigit) || s.Default == null)
            || UsScalar.Known.Except(fields).Any()
            || fields.SelectMany(s => new[] { s.Field(), s.Presence() }).Distinct().Count() != fields.Length * 2
            || fields.Except(UsScalar.Known).Any(s => s.Field() is "actionKey" or "serviceFamily" or "targetNamespace"
                or "raceDefName" or "objectTarget" or "xenotypeDefName" or "sourcePresetDefName" or "hardIntervalTicks"
                or "hasHardIntervalTicks" or "responses" or "responseParameters" or "participation" or "responseEnabled"
                or "ageEnabled" or "moodEnabled" or "unsupportedTiming" or "responseConfigurationFormat"))
            throw new InvalidDataException("IncompatibleOverrideScalars");
        return fields;
    }

    internal static JsonNode? Read(this UsScalar field, XElement row)
    {
        string? ReadText(string name)
        {
            var value = row.Elements(name).SingleOrDefault();
            if (value != null && (value.HasElements || value.HasAttributes))
                throw new InvalidDataException("InvalidOverrideScalar");
            return value?.Value;
        }
        if (!bool.Parse(ReadText(field.Presence()) ?? "False")) return null;
        string value = ReadText(field.Field()) ?? field.Default;
        return field.Kind switch
        {
            "bool" => JsonValue.Create(bool.Parse(value)),
            "long" => JsonValue.Create(long.Parse(value, CultureInfo.InvariantCulture)),
            "number" => JsonValue.Create(double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)),
            "label" => JsonValue.Create(value),
            _ => throw new InvalidDataException("UnsupportedOverrideScalar")
        };
    }

    internal static void Set(this UsScalar field, XElement row, JsonNode? value)
    {
        foreach (var name in new[] { field.Field(), field.Presence() })
            if (row.Elements(name).SingleOrDefault() is { } node && (node.HasElements || node.HasAttributes))
                throw new InvalidDataException("InvalidOverrideScalar");
        row.SetElementValue(field.Presence(), value == null ? null : "True");
        row.SetElementValue(field.Field(), value is JsonValue v && v.TryGetValue<string>(out var text) ? text : value?.ToJsonString());
        if (!JsonNode.DeepEquals(field.Read(row), value)) throw new InvalidDataException("InvalidOverrideScalar");
    }
}
