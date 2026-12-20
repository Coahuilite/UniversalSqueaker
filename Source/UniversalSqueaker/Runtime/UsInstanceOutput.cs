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
    internal UsOutputContribution(double volume)
    {
        Volume = volume;
    }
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
    internal static FloatRange Distance = new(15, 50);
#if US_SPLIT_KERNEL && US_RW17
    private static WaylithSpatialOutput? spatial;
#endif

    internal static void Initialize(Harmony harmony)
    {
        Available = false;
        OneShotAvailable = false;
        Failure = oneShotFailure = "OutputAdapterNotInitialized";
#if US_SPLIT_KERNEL && US_RW17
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
#if US_SPLIT_KERNEL && US_RW17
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
        if (sample is SampleSustainer sustained && sustained.subSustainer?.parent != null)
        {
            owner = OwnerOf(sustained.subSustainer.parent);
        }
        // A later grain can still inherit from its parent after ReleaseRequest.
        if (owner == null && requests.Count != 0) owner = FromInfo(sample.Info);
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
        double factor = owner.Volume * SqueakerRuntime.CurrentSystemVolume;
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
        if (OwnerOf(sample) == null || sample.subDef.onCamera) return;
#if US_SPLIT_KERNEL && US_RW17
        spatial?.Apply(sample, Distance);
#else
        if (sample.source == null) return;
        sample.source.minDistance = Distance.TrueMin;
        sample.source.maxDistance = Distance.TrueMax;
#endif
    }

    internal static void ReleaseSample(Sample sample) => samples.Remove(sample);
    internal static bool IsClosedOwned(Sustainer sustainer) => closedOwnedParents.TryGetValue(sustainer, out _);

    internal static bool RejectNewSample(Sustainer sustainer)
    {
        return IsClosedOwned(sustainer) || sustainer.Ended && OwnerOf(sustainer) != null;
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
    private static void Postfix(Sample __instance) => UsInstanceOutput.ReleaseSample(__instance);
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
