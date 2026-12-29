using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Verse;

namespace UniversalSqueaker.Hosting;

/// <summary>Call directly from the owning Mod constructor, including when another Mod supplies the image.</summary>
public static class UsHost
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static UsHostBinding Attach(ModContentPack content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return UsLocatorEntry.Attach(content, Assembly.GetCallingAssembly());
    }
}

/// <summary>Live status of this caller. Acceptance precedes native definitions and resource readiness.</summary>
public sealed class UsHostBinding
{
    private readonly BootstrapContext? context;
    private readonly Assembly caller;
    private readonly string rejection;

    internal UsHostBinding(string packageId, Assembly caller, string rejection, BootstrapContext? context = null)
    {
        PackageId = packageId;
        this.caller = caller;
        this.rejection = rejection;
        this.context = context;
    }

    public string PackageId { get; }
    public string CarrierPackageId => context?.Carrier ?? "";
    public string FrameworkVersion => context?.Version ?? "";
    public string FrameworkSha256 => context?.FrameworkDigest ?? "";
    public string BootstrapCarrierPackageId => context?.BootstrapCarrier ?? "";
    public string BootstrapSha256 => context?.BootstrapDigest ?? "";
    public bool IsAccepted => Service != null;
    public bool IsReady => Service?.ReadyFor(PackageId) == true;
    public string Failure => rejection.Length != 0 ? rejection : context?.Failure ??
        Service?.FailureFor(PackageId) ?? "HostInactive";

    private IFrameworkService? Service => rejection.Length == 0 && context != null &&
        context.Active(PackageId) && context.OwnerOf(caller) == PackageId ? context.Service : null;

    /// <summary>Resolve a capability for this exact calling assembly. Unsupported capabilities return null.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public Delegate? Resolve(string id, int major)
    {
        if (!ReferenceEquals(Assembly.GetCallingAssembly(), caller) || string.IsNullOrWhiteSpace(id) || major <= 0)
            return null;
        return Service?.Resolve(caller, id, major);
    }
}

// Private handoff, shared only with the elected Framework.
internal interface IBootstrapContext
{
    IReadOnlyDictionary<string, ModContentPack> Hosts { get; }
    string? OwnerOf(Assembly caller);
    bool Admits(Assembly caller);
    bool AdmitsContent(string packageId);
    bool Active(string packageId);
    void Emit(int level, string text);
    void Fail(string reason);
}

internal interface IFrameworkService : INativeKernel
{
    bool ReadyFor(string packageId);
    string FailureFor(string packageId);
    Delegate? Resolve(Assembly caller, string id, int major);
}
