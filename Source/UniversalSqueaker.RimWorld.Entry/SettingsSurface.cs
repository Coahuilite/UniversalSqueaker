using System.Collections.Generic;

namespace UniversalSqueaker
{
    // Window-scoped, main-thread port. Navigation/search/drafts belong to the view. Projections
    // are detached, read-only snapshots, never live settings, native entities or audio services.
    internal interface IUsRuntimeQueries
    {
        SettingsSnapshot Read();
        SettingsBehavior Behavior(SettingsTarget target);
        SettingsInstances Instances(string query);
    }

    internal interface IUsRuntimeSettings : IUsRuntimeQueries
    {
        bool HasPendingEdits { get; }
        SettingsResult Execute(SettingsCommand command);
        string? PrepareClose(SettingsClose intent);
        SettingsCloseResult Close(SettingsClose intent);
    }

    // Kind is the presentation specialization, not an instance ID or a third host root.
    internal enum SettingsKind { Pawn, Thing, WorldObject }
    internal readonly record struct SettingsTarget(SettingsKind Kind, string DefName, string Child = "");
    internal sealed record SettingsPack(string Key, string Label, bool Selected, bool Available,
        string Author = "", string Source = "", bool HasBoundSounds = false, bool Missing = false)
    {
        internal string? Recommendation { get; init; }
    }
    internal enum PackGuide { None, Assign, Replace }
    internal sealed record SettingsDomain(SettingsTarget Target, string Label, string Status,
        bool Editable, IReadOnlyList<SettingsPack> Packs)
    {
        // Neither a disabled DLC nor a catalog entry without playable audio proves absence.
        internal bool TargetUnloaded { get; init; }
        internal bool Dormant { get; init; }
        // An explicit empty selection is a decision, not a first visit.
        internal bool HasSelectionRecord { get; init; }
        internal PackGuide Guide
        {
            get
            {
                if (!Editable) return PackGuide.None;
                bool missing = false, offer = false;
                foreach (var pack in Packs)
                {
                    if (pack.Selected && !pack.Missing) return PackGuide.None;
                    missing |= pack.Selected && pack.Missing;
                    offer |= pack.Available && pack.HasBoundSounds && !pack.Selected;
                }
                if (!offer) return PackGuide.None;
                return missing ? PackGuide.Replace : HasSelectionRecord ? PackGuide.None : PackGuide.Assign;
            }
        }
    }

    // RaceGroup is a directory heading only. Only a SettingsDomain supplies a target.
    internal sealed record SettingsDefinition(string DefName, string Label, string Source, string PackageId,
        bool IsXenotype, bool IsHuman = false, bool IsHar = false, string? RaceGroup = null, bool IsBaseliner = false);

    internal enum SettingsDistance { Conservative, Balanced, Strong, Custom }
    internal enum SettingsLogging { Auto, Enabled, Disabled }
    // The output route and the stored level are independent, including while off.
    internal readonly record struct OutputStatus(bool Off, bool Muted)
    {
        internal static OutputStatus From(bool enabled, float volume) =>
            new(!enabled, volume == 0f);
    }

    internal sealed record SettingsOutput(float Volume, bool Enabled, double Activity,
        SettingsDistance Distance, float Start, float End, bool Talking, bool EasterEggs,
        bool MainMenu, bool Options, SettingsLogging Logging)
    {
        internal bool MoveWholeWindow { get; init; }
        internal OutputStatus Status => OutputStatus.From(Enabled, Volume);
    }

    internal enum SettingsSave { Idle, Dirty, Saving, Saved, Failed }
    internal sealed record SettingsSnapshot(bool Readable, SettingsOutput Output,
        IReadOnlyList<SettingsDomain> Domains, SettingsSave Save, bool PublicationPending,
        string Failure = "")
    {
        internal IReadOnlyList<SettingsDefinition> PawnDefinitions { get; init; } = System.Array.Empty<SettingsDefinition>();
        internal bool HasPendingEdits { get; init; }
    }

    // A command receipt describes only this operation. Read back current state after editing.
    internal enum SettingsOutcome { Rejected, Unchanged, Queued, Committed, CommittedPending }
    internal sealed record SettingsResult(SettingsOutcome Outcome, string Detail = "");
    internal enum SettingsClose { Save, Retry, Discard }
    internal sealed record SettingsCloseResult(bool Closed, bool PublicationPending = false,
        string Failure = "");

    internal abstract record SettingsCommand;
    internal sealed record SetPack(SettingsTarget Target, string Key, bool Enabled) : SettingsCommand;
    internal sealed record RemoveMissingPack(SettingsTarget Target, string Key) : SettingsCommand;
    internal sealed record ForgetUnloadedAssignment(SettingsTarget Target, string Key) : SettingsCommand;
    internal sealed record SetVolume(float Value) : SettingsCommand;
    internal sealed record SetActivity(double Value) : SettingsCommand;
    internal sealed record SetDistancePreset(SettingsDistance Value) : SettingsCommand;
    internal sealed record SetDistanceRange(float Start, float End) : SettingsCommand;
    internal enum SettingsSwitch { Talking, EasterEggs, MainMenu, Options, MoveWholeWindow, Enabled }
    internal sealed record SetSwitch(SettingsSwitch Key, bool Value) : SettingsCommand;
    internal sealed record SetLogging(SettingsLogging Value) : SettingsCommand;
    internal sealed record RetrySave : SettingsCommand;
    internal enum SettingsReset { Distance, Basics, Diagnostics, All }
    internal sealed record ResetSettings(SettingsReset Area) : SettingsCommand;

    // Only supported fields are projected. Null Own means inherit; false and zero are explicit.
    // A write is a one-field patch on the latest sparse row, not a replacement with effective values.
    internal enum SettingsField
    {
        Enabled, Scope, Volume, Pitch, InteractionIntervalSeconds, SimulationIntervalTicks,
        TalkingEnabled, AgeEnabled, MoodEnabled, SelectRequirePlayerControlled,
        SelectRequireAwake, SelectRequireNotDowned, Phase, NutritionScope, DrugScope
    }
    internal abstract record ActionField(SettingsField Key, string Source);
    internal sealed record ActionField<T>(SettingsField Key, T? Own, T? Effective,
        string Source = "", IReadOnlyList<T>? Choices = null) : ActionField(Key, Source) where T : struct;
    internal sealed record SettingsAction(string Id, string Label, IReadOnlyList<ActionField> Fields,
        string Status = "")
    {
        internal string? Parent { get; init; }
        internal bool Relevant { get; init; }
        internal bool HasOverride { get; init; }
    }
    internal sealed record SettingsOption(string Key, string Label)
    {
        internal IReadOnlyList<string> Actions { get; init; } = System.Array.Empty<string>();
    }
    internal sealed record SettingsBehavior(IReadOnlyList<SettingsAction> Actions,
        IReadOnlyList<SettingsOption> Sources, string? SourceId, bool CanChangeSource,
        IReadOnlyList<SettingsOption> Presets, string Status = "")
    {
        internal bool Unconfigured { get; init; }
        internal bool RejectedTiming { get; init; }
        internal IReadOnlyList<string> BoundActions { get; init; } = System.Array.Empty<string>();
    }
    internal interface IFieldEdit { SettingsField Field { get; } }
    internal sealed record SetAction<T>(SettingsTarget Target, string Action, SettingsField Field,
        T? Value) : SettingsCommand, IFieldEdit where T : struct;
    internal sealed record ResetAction(SettingsTarget Target, string Action) : SettingsCommand;
    internal sealed record SetSource(SettingsTarget Target, string? SourceId) : SettingsCommand;
    internal sealed record ImportPreset(SettingsTarget Target, string PresetId) : SettingsCommand;

    // Browsing never selects a game object or redirects recording.
    internal sealed record SettingsDecision(SettingsTarget Target, long Tick, string Action, string Reason,
        string Result, string ReceiptReason, string SourceDomain, string Tier, string Pack, string Entry, string Sound, string IntervalSource,
        string VolumeSource, double? Seconds, long? Ticks)
    {
        internal long EvaluationOrder { get; init; }
        internal long? OperationId { get; init; }
        internal string Gate { get; init; } = "";
        internal (double Value, string Source)? Chance { get; init; }
        internal (bool Value, string Source)? CheckSharedCooldown { get; init; }
        internal (bool Value, string Source)? WriteSharedCooldown { get; init; }
    }
    internal sealed record SettingsInstance(string Id, string Label, SettingsDecision Latest,
        SettingsDecision? LastEvent);
    internal sealed record SettingsInstances(IReadOnlyList<SettingsInstance> Items, bool Truncated,
        string Status = "");
}
