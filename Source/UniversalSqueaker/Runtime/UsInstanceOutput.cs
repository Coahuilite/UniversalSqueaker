using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Verse;
using Verse.Sound;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker;

/// <summary>Explicit request contribution. No SoundDef, Pawn or pooled source can confer ownership.</summary>
internal sealed class UsOutputContribution
{
    internal readonly double Volume;
    internal bool FaultReported;
#if US_SPLIT_KERNEL
    private readonly UsInstanceOutput.OutputBinding binding;
    internal RuntimeDomain? Runtime => binding.Runtime;
    internal UsOutputContribution(double volume, RuntimeDomain runtime)
    {
        Volume = volume;
        binding = UsInstanceOutput.Bind(runtime);
    }
#else
    internal UsOutputContribution(double volume)
    {
        Volume = volume;
    }
#endif
}

internal static class UsInstanceOutput
{
    private const string RequestParameter = "us.internal/output-request";
    private static readonly Dictionary<int, UsOutputContribution> requests = new();
    private static readonly ConditionalWeakTable<Sample, UsOutputContribution> samples = new();
    private static readonly ConditionalWeakTable<Sustainer, UsOutputContribution> sustainers = new();
    // Negative identity survives delayed grain callbacks without retaining a live parent or request.
    private static readonly ConditionalWeakTable<Sustainer, object> closedOwnedParents = new();
    private static int nextToken;
    internal static bool Available { get; private set; }
    internal static bool OneShotAvailable { get; private set; }
    private static string oneShotFailure = "OutputAdapterNotInitialized";
    internal static string Failure { get; private set; } = "OutputAdapterNotInitialized";
#if US_SPLIT_KERNEL
    private static WaylithSpatialOutput? spatial;
    private static readonly ConditionalWeakTable<Sample, System.WeakReference<Sustainer>> retiredSamples = new();
    // All requests from one domain in one game share a revocable reference. A late callback
    // keeps its own binding even when the same domain ID or subject slot is used again.
    private static readonly Dictionary<RuntimeDomain, OutputBinding> bindings = new(System.Collections.Generic.ReferenceEqualityComparer.Instance);
    private static System.WeakReference<Game>? game;
    private static bool InCurrentGame => game != null && game.TryGetTarget(out var owner)
        && ReferenceEquals(owner, Current.Game) && !SqueakerRuntime.HasEnded(owner);

    internal sealed class OutputBinding
    {
        private RuntimeDomain? domain;
        internal OutputBinding(RuntimeDomain runtime) => domain = runtime;
        internal RuntimeDomain? Runtime => domain != null && InCurrentGame ? domain : null;
        internal void Close() => domain = null;
    }

    internal static OutputBinding Bind(RuntimeDomain runtime)
    {
        ReleaseEndedGame();
        if (game == null)
        {
            if (Current.Game is not { } current || SqueakerRuntime.HasEnded(current))
                throw new InvalidOperationException("OutputGameUnavailable");
            game = new System.WeakReference<Game>(current);
        }
        if (!bindings.TryGetValue(runtime, out var binding))
            bindings.Add(runtime, binding = new OutputBinding(runtime));
        return binding;
    }

    internal static void ReleaseDomain(RuntimeDomain runtime)
    {
        if (bindings.Remove(runtime, out var binding)) binding.Close();
    }

    internal static void ReleaseEndedGame()
    {
        if (game == null || InCurrentGame) return;
        game = null;
        foreach (var binding in bindings.Values) binding.Close();
        bindings.Clear();
    }
#else
    internal static FloatRange Distance = new(15, 50);
#endif

    internal static void Initialize(Harmony harmony)
    {
        Available = false;
        OneShotAvailable = false;
        Failure = oneShotFailure = "OutputAdapterNotInitialized";
#if US_SPLIT_KERNEL
        try { spatial = new WaylithSpatialOutput(); }
        catch (ArgumentException)
        {
            spatial = null;
            Failure = oneShotFailure = "WaylithSampleLayoutUnavailable";
            return;
        }
#endif
        var targets = new MethodBase?[]
        {
            AccessTools.PropertyGetter(typeof(Sample), "Volume"),
            AccessTools.Method(typeof(Sample), nameof(Sample.Update)),
            AccessTools.Method(typeof(Sample), nameof(Sample.SampleCleanup)),
            AccessTools.Method(typeof(SampleSustainer), "TryMakeAndPlay", new[] { typeof(SubSustainer), typeof(AudioClip), typeof(float), typeof(float) }),
            AccessTools.Constructor(typeof(Sustainer), new[] { typeof(SoundDef), typeof(SoundInfo) }),
            AccessTools.Method(typeof(Sustainer), "PlaySoundOnMapOrCamera", new[] { typeof(SoundDef) }),
            AccessTools.Method(typeof(Sustainer), "Cleanup")
        };
        string[] names = { "Sample.Volume", "Sample.Update", "Sample.SampleCleanup", "SampleSustainer.TryMakeAndPlay",
            "Sustainer..ctor", "Sustainer.PlaySoundOnMapOrCamera", "Sustainer.Cleanup" };
        for (int i = 0; i < targets.Length; i++)
        {
            var target = targets[i];
            if (target == null || Harmony.GetPatchInfo(target)?.Owners.Contains(harmony.Id) != true)
            {
                Available = false;
                Failure = "RequiredOutputPatchUnavailable:" + names[i];
                if (i < 3) oneShotFailure = Failure;
                return;
            }
            // Sample ownership/volume/update/cleanup are sufficient for physical OneShot output.
            // The remaining targets and auxiliary IL validation belong to Sustainer output only.
            if (i == 2) { OneShotAvailable = true; oneShotFailure = ""; }
        }
        if (!UsSustainerAuxiliaryPatch.Validated)
        {
            Failure = "AuxiliaryCallShapeUnavailable";
            return;
        }
        Available = true;
        Failure = "";
    }

    internal static bool CanDispatch(bool sustainedMaterial, out string reason)
    {
        reason = sustainedMaterial ? Failure : oneShotFailure;
        if (!(sustainedMaterial ? Available : OneShotAvailable)) return false;
#if US_SPLIT_KERNEL
        if (!WaylithAudio.HasOutput)
        {
            reason = "WaylithAudioUnavailable";
            return false;
        }
#endif
        return true;
    }

    internal static int Mark(ref SoundInfo info, UsOutputContribution owner)
    {
        // Floats represent every integer in this bounded token space exactly; only live requests occupy it.
        do
        {
            nextToken = nextToken == 16777215 ? 1 : nextToken + 1;
        } while (requests.ContainsKey(nextToken));
        int token = nextToken;
        requests.Add(token, owner);
        try
        {
            info.SetParameter(RequestParameter, token);
            return token;
        }
        catch
        {
            // F-04/OUT-04: a failed mark must not leave a registered owner behind.
            requests.Remove(token);
            throw;
        }
    }
    internal static void ReleaseRequest(int token) => requests.Remove(token);

    private static UsOutputContribution? FromInfo(SoundInfo info)
    {
        // Only a live request can bind a token. DefinedParameters creates an iterator
        // even for unrelated native sounds with no parameters.
        if (requests.Count == 0) return null;
        foreach (var parameter in info.DefinedParameters)
        {
            if (parameter.Key == RequestParameter && requests.TryGetValue((int)parameter.Value, out var owner))
            {
                return owner;
            }
        }
        return null;
    }

    // Keep the capturing factory off the per-sample lookup path. GetValue preserves
    // the first binding when the constructor and its initial sample both see the token.
    private static void Remember<T>(ConditionalWeakTable<T, UsOutputContribution> table, T instance,
        UsOutputContribution owner) where T : class => table.GetValue(instance, _ => owner);

    internal static void CaptureSustainer(Sustainer sustainer, SoundInfo info)
    {
        if (IsClosedOwned(sustainer))
        {
            return;
        }
        var owner = FromInfo(info);
        if (owner != null)
        {
            Remember(sustainers, sustainer, owner);
        }
    }

    internal static UsOutputContribution? OwnerOf(Sustainer sustainer)
    {
        if (IsClosedOwned(sustainer))
        {
            return null;
        }
        if (sustainers.TryGetValue(sustainer, out var owner))
        {
            return owner;
        }
        owner = FromInfo(sustainer.info);
        if (owner != null)
        {
            Remember(sustainers, sustainer, owner);
        }
        return owner;
    }

    internal static void PlayAuxiliary(SoundDef sound, SoundInfo info, Sustainer parent)
    {
        if (IsClosedOwned(parent))
        {
            return;
        }
        var owner = OwnerOf(parent);
        if (owner == null)
        {
            sound.PlayOneShot(info);
            return;
        }
#if US_SPLIT_KERNEL
        if (owner.Runtime?.Configuration.SystemEnabled != true) return;
#endif
        int token = Mark(ref info, owner);
        try
        {
            sound.PlayOneShot(info);
        }
        finally
        {
            ReleaseRequest(token);
        }
    }

    private static UsOutputContribution? OwnerOf(Sample sample)
    {
        if (samples.TryGetValue(sample, out var owner))
        {
            return owner;
        }
#if US_SPLIT_KERNEL
        if (sample is SampleSustainer sustained)
        {
            if (sustained.subSustainer?.parent is not { } parent) return null;
            if (retiredSamples.TryGetValue(sample, out var retired))
            {
                if (retired.TryGetTarget(out var prior) && ReferenceEquals(prior, parent)) return null;
                retiredSamples.Remove(sample);
            }
            owner = OwnerOf(parent);
        }
        // A parent is authoritative even after its request closes. Never rebind a delayed
        // grain to another dispatch whose token happens to be live.
        else if (requests.Count != 0) owner = FromInfo(sample.Info);
#else
        if (sample is SampleSustainer sustained && sustained.subSustainer?.parent != null)
            owner = OwnerOf(sustained.subSustainer.parent);
        if (owner == null && requests.Count != 0) owner = FromInfo(sample.Info);
#endif
        if (owner != null)
        {
            Remember(samples, sample, owner);
        }
        return owner;
    }

    internal static void ApplyVolume(Sample sample, ref float originalNativeVolume)
    {
        var owner = OwnerOf(sample);
        if (owner == null)
        {
            return;
        }
#if US_SPLIT_KERNEL
        var configuration = owner.Runtime?.Configuration;
        if (configuration?.SystemEnabled != true)
        {
            originalNativeVolume = 0;
            return;
        }
        double factor = owner.Volume * configuration.SystemVolume;
#else
        double factor = owner.Volume * SqueakerRuntime.CurrentSystemVolume;
#endif
        double result = originalNativeVolume * factor;
        if (!OneShotOutput.TryPrepare(result, 1, 1, out float volume, out _))
        {
            originalNativeVolume = 0;
            if (!owner.FaultReported)
            {
                owner.FaultReported = true;
                SqueakLog.OutputVolumeInvalid();
            }
            return;
        }
        originalNativeVolume = volume;
    }

    internal static void ApplyDistance(Sample sample)
    {
        var owner = OwnerOf(sample);
        if (owner == null || sample.subDef.onCamera) return;
#if US_SPLIT_KERNEL
        if (owner.Runtime is { } runtime) spatial?.Apply(sample, runtime.Distance);
#else
        if (sample.source == null) return;
        sample.source.minDistance = Distance.TrueMin;
        sample.source.maxDistance = Distance.TrueMax;
#endif
    }

    internal static void ReleaseSample(Sample sample)
    {
        if (!samples.Remove(sample)) return;
#if US_SPLIT_KERNEL
        // A retired grain can still point to an active parent. Reuse its sample only
        // with a different parent, never by following a stale sub-sustainer.
        if (sample is SampleSustainer sustained && sustained.subSustainer?.parent is { } parent)
            retiredSamples.Add(sample, new System.WeakReference<Sustainer>(parent));
        spatial?.Restore(sample);
#endif
    }
    internal static bool IsClosedOwned(Sustainer sustainer) => closedOwnedParents.TryGetValue(sustainer, out _);

    internal static bool RejectNewSample(Sustainer sustainer)
    {
        if (IsClosedOwned(sustainer)) return true;
#if US_SPLIT_KERNEL
        var owner = OwnerOf(sustainer);
        return owner != null && (sustainer.Ended || owner.Runtime?.Configuration.SystemEnabled != true);
#else
        return sustainer.Ended && OwnerOf(sustainer) != null;
#endif
    }

    internal static void ReleaseSustainer(Sustainer sustainer)
    {
        if (OwnerOf(sustainer) != null)
        {
            closedOwnedParents.GetValue(sustainer, _ => new object());
        }
        sustainers.Remove(sustainer);
    }
}

[HarmonyPatch(typeof(SampleSustainer), "TryMakeAndPlay", new[] { typeof(SubSustainer), typeof(AudioClip), typeof(float), typeof(float) })]
internal static class UsLateSustainedSamplePatch
{
    private static bool Prepare() => AccessTools.Method(typeof(SampleSustainer), "TryMakeAndPlay",
        new[] { typeof(SubSustainer), typeof(AudioClip), typeof(float), typeof(float) }) != null;
    private static bool Prefix(SubSustainer subSus, ref SampleSustainer __result)
    {
        if (!UsInstanceOutput.RejectNewSample(subSus.parent))
        {
            return true;
        }
        __result = null!;
        return false;
    }
}

[HarmonyPatch(typeof(Sample), "get_Volume")]
internal static class UsSampleVolumePatch
{
    private static bool Prepare() => AccessTools.PropertyGetter(typeof(Sample), "Volume") != null;
    private static void Postfix(Sample __instance, ref float __result) => UsInstanceOutput.ApplyVolume(__instance, ref __result);
}
[HarmonyPatch(typeof(Sample), nameof(Sample.Update))]
internal static class UsSampleDistancePatch
{
    private static bool Prepare() => AccessTools.Method(typeof(Sample), nameof(Sample.Update)) != null;
    private static void Prefix(Sample __instance) => UsInstanceOutput.ApplyDistance(__instance);
}
[HarmonyPatch(typeof(Sample), nameof(Sample.SampleCleanup))]
internal static class UsSampleCleanupPatch
{
    private static bool Prepare() => AccessTools.Method(typeof(Sample), nameof(Sample.SampleCleanup)) != null;
#if US_SPLIT_KERNEL
    [HarmonyPriority(HarmonyLib.Priority.Last)]
    private static void Prefix(Sample __instance, bool __runOriginal)
    {
        if (__runOriginal) UsInstanceOutput.ReleaseSample(__instance);
    }
#else
    private static void Postfix(Sample __instance) => UsInstanceOutput.ReleaseSample(__instance);
#endif
}
[HarmonyPatch(typeof(Sustainer), MethodType.Constructor, new[] { typeof(SoundDef), typeof(SoundInfo) })]
internal static class UsSustainerCapturePatch
{
    private static bool Prepare() => AccessTools.Constructor(typeof(Sustainer), new[] { typeof(SoundDef), typeof(SoundInfo) }) != null;
    private static void Postfix(Sustainer __instance, SoundInfo info) => UsInstanceOutput.CaptureSustainer(__instance, info);
}
[HarmonyPatch(typeof(Sustainer), "PlaySoundOnMapOrCamera", new[] { typeof(SoundDef) })]
internal static class UsSustainerAuxiliaryPatch
{
    private static bool Prepare() => AccessTools.Method(typeof(Sustainer), "PlaySoundOnMapOrCamera", new[] { typeof(SoundDef) }) != null;
    internal static bool Validated;
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> original)
    {
        var code = original.ToList();
        var play = AccessTools.Method(typeof(SoundStarter), "PlayOneShot", new[] { typeof(SoundDef), typeof(SoundInfo) });
        var replacement = AccessTools.Method(typeof(UsInstanceOutput), nameof(UsInstanceOutput.PlayAuxiliary));
        Validated = code.Count(x => x.Calls(play)) == 2;
        if (!Validated)
        {
            return code;
        }
        var result = new List<CodeInstruction>();
        foreach (var instruction in code)
        {
            if (instruction.Calls(play))
            {
                var parent = new CodeInstruction(OpCodes.Ldarg_0);
                parent.labels.AddRange(instruction.labels);
                instruction.labels.Clear();
                result.Add(parent);
                instruction.operand = replacement;
            }
            result.Add(instruction);
        }
        return result;
    }
}
[HarmonyPatch(typeof(Sustainer), "Cleanup")]
internal static class UsSustainerCleanupPatch
{
    private static bool Prepare() => AccessTools.Method(typeof(Sustainer), "Cleanup") != null;
    private static void Postfix(Sustainer __instance) => UsInstanceOutput.ReleaseSustainer(__instance);
}
