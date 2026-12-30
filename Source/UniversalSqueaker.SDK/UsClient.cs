using System;
using System.Runtime.CompilerServices;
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
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal Delegate? Resolve(string id, int major) => binding.Resolve(id, major);
    // Added in Framework 0.8.4. A missing capability or package never means zero volume.
    internal double? PackVolume(string defName)
        => Resolve("us.audio.packVolume", 1) is Func<string, double?> read ? read(defName) : null;

    internal bool CanWrite => Accepted && Resolve("us.configuration.owner", 1) is Func<bool> owns && owns();
    internal bool DelegateTo(string packageId) => Accepted
        && Resolve("us.configuration.delegate", 1) is Func<string, bool> change && change(packageId);

    internal void OnCatalog(Action<UsCatalog> receive)
    {
        if (receive == null) throw new ArgumentNullException(nameof(receive));
        if (Resolve("us.configuration.catalog", 1) is not Action<Action<string>> register)
            throw new InvalidOperationException("ConfigurationCatalogUnavailable");
        register(json => receive(UsWire.Read<UsCatalog>(json)));
    }

    internal string Validate(UsSnapshot snapshot) => Submit("us.configuration.validate", snapshot);
    internal string Publish(UsSnapshot snapshot) => Submit("us.configuration.publish", snapshot);
    internal UsSourceResult? Sources(UsSourceRequest request)
        => Resolve("us.configuration.sources", 1) is Func<string, string> prepare
            ? UsWire.Read<UsSourceResult>(prepare(UsWire.Write(request))) : null;
    private string Submit(string capability, UsSnapshot snapshot)
        => CanWrite && Resolve(capability, 1) is Func<string, string> submit
            ? submit(UsWire.Write(snapshot)) : "ConfigurationUnavailable";

    internal UsExplanation[] Explain(UsTarget target)
        => Resolve("us.configuration.explain", 1) is Func<string, string> explain
            ? UsWire.Read<UsExplanation[]>(explain(UsWire.Write(target))) : Array.Empty<UsExplanation>();

    internal string Observe(string query) => Resolve("us.diagnostics.history", 1) is Func<string, string> observe
        ? observe(query) : "";
}
