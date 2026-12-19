using System;
using System.Threading;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

/// <summary>Game-thread publisher and canonical Pawn child-domain lookup.</summary>
internal static class GameRuntime
{
    private static int ownerThread;
    internal static GameRuntimeView Current { get; private set; } = new(SqueakXenotypeCatalogSnapshot.Empty);
    internal static void InitializeMainThread() => ownerThread = Thread.CurrentThread.ManagedThreadId;
    internal static bool IsOwnerThread => ownerThread == Thread.CurrentThread.ManagedThreadId;
    internal static void PublishConfiguration(GameSettings settings)
    {
        if (ownerThread != Thread.CurrentThread.ManagedThreadId) throw new InvalidOperationException("GameRuntimeOwnerThreadRequired");
        settings.PublishBehaviorConfiguration();
        Current = new GameRuntimeView(SqueakXenotypeCatalog.Current);
    }
}

internal sealed class GameRuntimeView
{
    private readonly SqueakXenotypeCatalogSnapshot definitions;
    internal GameRuntimeView(SqueakXenotypeCatalogSnapshot definitions) { this.definitions = definitions; }

    internal NativeSubjectContext ResolveContext(Pawn pawn, BehaviorConfiguration configuration)
    {
        if (!ModsConfig.BiotechActive) return new NativeSubjectContext(null);
        var actual = pawn.genes?.Xenotype;
        if (actual == null) return new NativeSubjectContext(null);
        if (!definitions.XenotypeByDefName.TryGetValue(actual.defName, out var canonical) || !ReferenceEquals(actual, canonical))
            return new NativeSubjectContext(null);
        // The native Pawn bridge: race and xenotype are read as SEPARATE axes (pawn.def.defName and the
        // canonical XenotypeDef.defName), through the one legacy-key construction origin. No package id
        // of either def enters the domain key; source identity stays on the directory records.
        return new NativeSubjectContext(HasChildDomain(pawn.def.defName, canonical.defName, configuration) ? canonical : null);
    }

    internal static bool HasChildDomain(string race, string child, BehaviorConfiguration configuration)
    {
        var domain = Kernel.AudioDomain.LegacyRaceForm(race, child);
        return configuration.HasDomain(domain) || SqueakerRuntime.Audio.HasDomain(domain)
            || SqueakerRuntime.BehaviorSources.HasDomain(domain);
    }
}

internal readonly struct NativeSubjectContext
{
    internal readonly XenotypeDef? Xenotype;
    internal NativeSubjectContext(XenotypeDef? xenotype) { Xenotype = xenotype; }
}

public enum SqueakSoundSource { None, XenotypePack, RacePack, Vanilla }
