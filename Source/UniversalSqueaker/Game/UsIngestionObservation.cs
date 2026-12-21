using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker;

/// <summary>Ephemeral native observations only. No policy, clock, random draw or save state.</summary>
internal static class UsIngestionObservation
{
    internal static readonly MethodInfo? Setup = AccessTools.Method(typeof(JobDriver), "SetupToils", Type.EmptyTypes);
    internal static readonly MethodInfo? Cleanup = AccessTools.Method(typeof(JobDriver), "Cleanup", new[] { typeof(JobCondition) });
    internal static readonly MethodInfo? Chew = AccessTools.Method(typeof(Toils_Ingest), "ChewIngestible",
        new[] { typeof(Pawn), typeof(float), typeof(TargetIndex), typeof(TargetIndex) });
    internal static readonly MethodInfo? Current = AccessTools.PropertyGetter(typeof(JobDriver), "CurToil");
    internal static readonly MethodInfo? Ingested = AccessTools.Method(typeof(Thing), "Ingested", new[] { typeof(Pawn), typeof(float) });
    internal static bool ProcessReady => Setup != null && Cleanup != null;
    internal static bool ExecutionReady => ProcessReady && Chew != null && Current != null;
    private sealed class Process
    {
        internal readonly JobDriver Driver;
        internal readonly Job Job;
        internal readonly Pawn Recipient;
        internal Toil? Execution;
        internal TargetIndex ItemIndex = TargetIndex.A;
        internal long Generation;
        internal Process(JobDriver driver, Pawn recipient) { Driver = driver; Job = driver.job; Recipient = recipient; }
        internal bool Active => ReferenceEquals(Driver.pawn.jobs?.curDriver, Driver) && ReferenceEquals(Driver.pawn.CurJob, Job);
        internal Thing? Item => Job.GetTarget(ItemIndex).Thing;
    }
    internal sealed class Result
    {
        internal readonly Pawn Ingester;
        internal readonly string ItemId, ItemDef;
        internal readonly bool Accepted;
        internal float Nutrition;
        internal Result(Thing item, Pawn ingester)
        {
            Ingester = ingester; ItemId = item.ThingID; ItemDef = item.def.defName;
            Accepted = !item.Destroyed && item.IngestibleNow;
        }
    }
    private sealed class Records
    {
        internal readonly Dictionary<JobDriver, Process> Processes = new();
        internal readonly ConditionalWeakTable<JobDriver, object> Ended = new();
    }
#if US_SPLIT_KERNEL
    // PostLoadInit restores jobs before LoadedGame, even if the rest of loading later fails.
    // Keep those observations with the actual Game, independently of the active audio session.
    private static readonly ConditionalWeakTable<Game, Records> games = new();
    private static Records? ForCurrentGame(bool create = false)
    {
        if (Verse.Current.Game is not { } game || SqueakerRuntime.HasEnded(game)) return null;
        if (create) return games.GetValue(game, static _ => new Records());
        return games.TryGetValue(game, out var records) ? records : null;
    }
    internal static void Reset(Game game) => games.Remove(game);
#else
    private static Records records = new();
    private static Records ForCurrentGame(bool create = false) => records;
    internal static void Reset() => records = new Records();
#endif
    private static readonly HashSet<string> reported = new(StringComparer.Ordinal);
    internal static IEnumerable<FactDiagnostic> Diagnostics
    {
        get
        {
            foreach (string key in new[] { EatPolicy.Process, EatPolicy.Execution, EatPolicy.Nutrition, EatPolicy.Drug, EatPolicy.Result })
                if (!Available(key)) yield return new FactDiagnostic(key, "IngestionObservation", "MissingTarget:" + MissingTargets);
        }
    }
    internal static string MissingTargets => string.Join(";", new[] {
        Setup == null ? "Verse.AI.JobDriver.SetupToils()" : "",
        Cleanup == null ? "Verse.AI.JobDriver.Cleanup(JobCondition)" : "",
        Chew == null ? "RimWorld.Toils_Ingest.ChewIngestible(Pawn,float,TargetIndex,TargetIndex)" : "",
        Current == null ? "Verse.AI.JobDriver.get_CurToil()" : "",
        Ingested == null ? "Verse.Thing.Ingested(Pawn,float)" : "" }.Where(x => x != ""));
    internal static bool Available(string key) => key == EatPolicy.Execution ? ExecutionReady
        : key == EatPolicy.Result ? Ingested != null : key == EatPolicy.Nutrition || key == EatPolicy.Drug ? ProcessReady : true;
    internal static bool Prepare(string capability, bool ready)
    {
        if (!ready && reported.Add(capability))
            SqueakLog.CapabilityUnavailableKnown("IngestionObservation", capability, MissingTargets);
        return ready;
    }
    internal static void SetupProcess(JobDriver driver)
    {
        if (ForCurrentGame(create: true) is not { } state) return;
        state.Ended.Remove(driver);
        Pawn? recipient = driver is JobDriver_Ingest ? driver.pawn
            : driver is JobDriver_FoodFeedPatient ? driver.job.targetB.Pawn : null;
        if (recipient != null) state.Processes[driver] = new Process(driver, recipient);
    }
    internal static void EndProcess(JobDriver driver)
    {
        if (ForCurrentGame(create: true) is not { } state) return;
        state.Ended.GetValue(driver, _ => new object());
        if (state.Processes.TryGetValue(driver, out var process))
        {
            state.Processes.Remove(driver);
            SqueakerRuntime.IngestionChanged(process.Recipient);
        }
    }
    internal static void Attach(Toil toil, Pawn chewer, TargetIndex itemIndex)
    {
        var original = toil.initAction;
        Process? entered = null;
        toil.initAction = () =>
        {
            original?.Invoke(); // failed/replaced/throwing init is not entry
            var driver = toil.actor?.jobs?.curDriver;
            if (driver == null || !ReferenceEquals(Current!.Invoke(driver, null), toil)
                || ForCurrentGame() is not { } state || !state.Processes.TryGetValue(driver, out var process)
                || !process.Active || process.Recipient != chewer) return;
            process.Execution = toil; process.ItemIndex = itemIndex; process.Generation++; entered = process;
            SqueakerRuntime.IngestionChanged(chewer);
        };
        toil.AddFinishAction(() =>
        {
            var process = entered;
            if (process != null && ReferenceEquals(process.Execution, toil)
                && ForCurrentGame() is { } state && state.Processes.TryGetValue(process.Driver, out var current)
                && ReferenceEquals(current, process))
            {
                process.Execution = null;
                process.ItemIndex = TargetIndex.A; // Supported vanilla process preparation targets A; the execution override ends with its Toil.
                entered = null;
                SqueakerRuntime.IngestionChanged(process.Recipient);
            }
        });
    }
    internal static void Capture(Pawn recipient, IDictionary<string, Truth> facts)
    {
        var state = ForCurrentGame();
        Process? process = null;
        bool ambiguous = false;
        if (state != null)
        {
            foreach (var candidate in state.Processes.Values)
            {
                if (candidate.Recipient != recipient || !candidate.Active) continue;
                if (process != null) { ambiguous = true; break; }
                process = candidate;
            }
        }
        var ownDriver = recipient.jobs?.curDriver;
        // A normal self Ingest can be positively classified without a phase hook; feed never uses the feeder's identity.
        bool self = recipient.CurJob?.def == JobDefOf.Ingest && ownDriver != null && state?.Ended.TryGetValue(ownDriver, out _) != true;
        facts[EatPolicy.Process] = process != null || self ? Truth.True : ProcessReady ? Truth.False : Truth.Unknown;
        facts[EatPolicy.Execution] = !ExecutionReady || ambiguous ? Truth.Unknown
            : process?.Execution != null && ReferenceEquals(Current!.Invoke(process.Driver, null), process.Execution) ? Truth.True : Truth.False;
        Thing? item = ambiguous ? null : process?.Item ?? (self ? recipient.CurJob?.targetA.Thing : null);
        bool known = item?.def?.ingestible != null;
        facts[EatPolicy.Nutrition] = known ? Yes(item!.def.IsNutritionGivingIngestible) : Truth.Unknown;
        facts[EatPolicy.Drug] = known ? Yes(item!.def.IsDrug) : Truth.Unknown;
    }
    internal static string Describe(Pawn recipient)
        => ForCurrentGame() is not { } state ? "" : string.Join(";", state.Processes.Values.Where(x => x.Recipient == recipient && x.Active)
            .Select(x => "actor=" + x.Driver.pawn.ThingID + ",ingester=" + recipient.ThingID + ",item=" + x.Item?.ThingID + ",phaseGeneration=" + x.Generation));
    // Confirmed departure only. Refresh remaining recipients, never a respawn of the exiting pawn.
    internal static List<Pawn>? DetachPawnExiting(Pawn? pawn)
    {
        if (pawn == null || ForCurrentGame() is not { } state || state.Processes.Count == 0) return null;
        var processes = state.Processes;
        List<KeyValuePair<JobDriver, Process>>? stale = null;
        foreach (var pair in processes)
        {
            if (ReferenceEquals(pair.Value.Driver.pawn, pawn) || ReferenceEquals(pair.Value.Recipient, pawn))
            {
                stale ??= new List<KeyValuePair<JobDriver, Process>>();
                stale.Add(pair);
            }
        }
        if (stale == null) return null;
        var recipients = new HashSet<Pawn>();
        foreach (var entry in stale)
        {
            state.Ended.GetValue(entry.Key, _ => new object());
            if (processes.TryGetValue(entry.Key, out var current) && ReferenceEquals(current, entry.Value))
            {
                processes.Remove(entry.Key);
                if (!ReferenceEquals(entry.Value.Recipient, pawn)) recipients.Add(entry.Value.Recipient);
            }
        }
        return recipients.Count == 0 ? null : recipients.ToList();
    }
    internal static void NotifyDetachedRecipients(List<Pawn>? recipients)
    {
        if (recipients == null) return;
        foreach (var recipient in recipients)
        {
            SqueakerRuntime.IngestionChanged(recipient);
        }
    }
    private static Truth Yes(bool value) => value ? Truth.True : Truth.False;
}

[HarmonyPatch]
internal static class Patch_Ingestion_Setup
{
    private static bool Prepare() => UsIngestionObservation.Prepare("Process:SetupToils/Cleanup", UsIngestionObservation.ProcessReady);
    private static MethodBase TargetMethod() => UsIngestionObservation.Setup!;
    private static void Postfix(JobDriver __instance) => UsIngestionObservation.SetupProcess(__instance);
}
[HarmonyPatch]
internal static class Patch_Ingestion_Cleanup
{
    private static bool Prepare() => UsIngestionObservation.Prepare("Process:SetupToils/Cleanup", UsIngestionObservation.ProcessReady);
    private static MethodBase TargetMethod() => UsIngestionObservation.Cleanup!;
    private static void Prefix(JobDriver __instance) => UsIngestionObservation.EndProcess(__instance);
}
[HarmonyPatch]
internal static class Patch_Ingestion_Chew
{
    private static bool Prepare() => UsIngestionObservation.Prepare("Execution:ChewIngestible/CurToil/Process", UsIngestionObservation.ExecutionReady);
    private static MethodBase TargetMethod() => UsIngestionObservation.Chew!;
    private static void Postfix(Toil __result, Pawn __0, TargetIndex __2) => UsIngestionObservation.Attach(__result, __0, __2);
}
[HarmonyPatch]
internal static class Patch_Ingestion_Result
{
    private static bool Prepare() => UsIngestionObservation.Prepare("Result:Thing.Ingested", UsIngestionObservation.Ingested != null);
    private static MethodBase TargetMethod() => UsIngestionObservation.Ingested!;
    private static void Prefix(Thing __instance, Pawn __0, out UsIngestionObservation.Result __state)
        => __state = new UsIngestionObservation.Result(__instance, __0);
    private static void Postfix(float __result, UsIngestionObservation.Result __state)
    {
        if (!__state.Accepted) return; // vanilla guard return is not ingestion; a valid zero result is.
        __state.Nutrition = __result;
        SqueakerRuntime.IngestionResult(__state);
    }
}
