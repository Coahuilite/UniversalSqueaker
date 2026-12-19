extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UniversalSqueaker.Kernel;
using UniversalSqueaker.Responses;
using Verse;
using A = author::UniversalSqueaker;

namespace UniversalSqueaker;

public abstract partial class NativeResponseAdapter
{
    // A cached row must not acquire a different occupant of the same Thing slot.
    private Guid? voiceSession;
    private A.SessionVoice? observedVoice;
    private bool observedByName;

    private protected void CaptureSessionVoice(Pawn pawn, BehaviorConfiguration config, ResponseFrame frame, bool record)
    {
        var selection = config.SourceMode is SelectionMode.Fallback or SelectionMode.Remix
            ? SqueakerRuntime.SessionSelection(pawn, frame.Domain) : null;
        frame.PackSelection = selection?.Allows;
        if (!record) return; // A maintenance check must not change the last decision.
        observedVoice = selection?.Voice;
        observedByName = selection?.Named != null;
    }

    internal A.SettingsPawn? DescribePawn() => Instance is Pawn pawn && pawn.Spawned && !pawn.Destroyed
        ? SqueakerRuntime.DescribePawn(pawn, stableId, voiceSession ??= Guid.NewGuid()) : null;

    internal void ReviewVoiceOnMaintenance() => reviewedConfiguration = null;
}

public static partial class SqueakerRuntime
{
    // Lifetime owns the name index. A pawn can leave a map and return as the same
    // object. Its individual choices neither keep it alive nor follow a replacement.
    internal sealed class SessionVoices
    {
        internal sealed class Selection(A.SessionVoice voice, A.NamedVoice? named = null)
        {
            internal readonly A.SessionVoice Voice = voice;
            internal readonly A.NamedVoice? Named = named;
            internal readonly Func<AudioDomain, string, bool> Allows = Filter(voice);

            private static Func<AudioDomain, string, bool> Filter(A.SessionVoice voice)
            {
                var source = AudioDomain.LegacyRaceForm(voice.Source.DefName, voice.Source.Child == "" ? null : voice.Source.Child);
                return (domain, key) => voice.Key != "" && domain == source && key == voice.Key;
            }
        }

        private readonly ConditionalWeakTable<Pawn, Dictionary<A.SettingsTarget, Selection>> individual = new();
        private readonly Dictionary<(A.SettingsTarget Target, string Name), Selection> names = new();

        internal Selection? Individual(Pawn pawn, A.SettingsTarget target) =>
            individual.TryGetValue(pawn, out var choices) ? choices.GetValueOrDefault(target) : null;
        internal Selection? ByName(A.SettingsTarget target, string name) => names.GetValueOrDefault((target, name));

        internal Selection? Resolve(Pawn pawn, A.SettingsTarget target) =>
            Individual(pawn, target) ?? (names.Count == 0 ? null : ByName(target, ShortName(pawn)));

        internal IReadOnlyList<A.NamedVoice> Names(string query) => Array.AsReadOnly(names.Values
            .Select(v => v.Named!)
            .Where(n => string.IsNullOrWhiteSpace(query) || string.Join(" ", n.Name, n.Target.DefName,
                n.Target.Child, n.Voice.Key).Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.Name, StringComparer.CurrentCulture).ToArray());

        internal bool Remove(A.NamedVoice choice)
        {
            // The row is detached and immutable. Replacing or recreating the same text
            // in a later game never grants its old button authority over a new choice.
            return ReferenceEquals(ByName(choice.Target, choice.Name)?.Named, choice)
                && names.Remove((choice.Target, choice.Name));
        }

        internal void Set(Pawn pawn, A.SetSessionVoice edit)
        {
            var target = edit.Pawn.Target;
            if (edit.ByName)
            {
                var key = (target, edit.Pawn.Name);
                if (edit.Voice == null) names.Remove(key);
                else names[key] = new Selection(edit.Voice, new(target, edit.Pawn.Name, edit.Voice));
            }
            else if (edit.Voice != null) individual.GetOrCreateValue(pawn)[target] = new Selection(edit.Voice);
            else if (individual.TryGetValue(pawn, out var choices)) choices.Remove(target);
        }
    }

    private static string ShortName(Pawn pawn)
    {
        string? name = pawn.Name is { IsValid: true } current ? current.ToStringShort : null;
        return string.IsNullOrWhiteSpace(name) ? "" : name;
    }

    internal static SessionVoices.Selection? SessionSelection(Pawn pawn, BehaviorDomain domain) =>
        active?.Voices?.Resolve(pawn, new(A.SettingsKind.Pawn, domain.Target, domain.Child));

    internal static A.SettingsPawn DescribePawn(Pawn pawn, int id, Guid session)
    {
        var context = GameRuntime.Current.ResolveContext(pawn, KernelComposition.Settings.CaptureBehaviorConfiguration());
        var target = new A.SettingsTarget(A.SettingsKind.Pawn, pawn.def.defName, context.Xenotype?.defName ?? "");
        string name = ShortName(pawn);
        var voices = active?.Voices;
        return new(id, session, target, name, voices?.Individual(pawn, target)?.Voice, voices?.ByName(target, name)?.Voice);
    }

    internal static A.SettingsResult ChangeSessionVoice(A.SettingsCommand command, IReadOnlyList<A.SettingsDomain> domains)
    {
        static A.SettingsResult Stale() => new(A.SettingsOutcome.Rejected, "US.Session.Refresh".Translate());
        if (resetting || !InCurrentGame || active == null) return Stale();
        A.SettingsTarget affected;
        string name;
        if (command is A.ClearNamedVoice clear)
        {
            if (active.Voices?.Remove(clear.Choice) != true) return Stale();
            affected = clear.Choice.Target;
            name = clear.Choice.Name;
        }
        else if (command is A.SetSessionVoice edit)
        {
            var row = edit.Pawn;
            if (!sessions.TryGetValue((false, row.Slot), out var session) || session.Instance is not Pawn pawn
                || !new NativeSubject(pawn).Present || session.DescribePawn() != row || edit.ByName && row.Name == "") return Stale();
            affected = row.Target;
            name = row.Name;
            if (edit.Voice is { } voice)
            {
                if (!A.SessionVoice.Supports(affected, voice.Source)) return Stale();
                if (voice.Key != "" && !domains.Any(d => d.Target == voice.Source && d.Editable
                    && d.Packs.Any(p => p.Key == voice.Key && p.Available))) return Stale();
            }
            if ((edit.ByName ? row.ByName : row.Individual) == edit.Voice) return new(A.SettingsOutcome.Unchanged);
            (active.Voices ??= new()).Set(pawn, edit);
            if (!edit.ByName)
            {
                session.ReviewVoiceOnMaintenance();
                return Applied();
            }
        }
        else return Stale();

        // Never run facts or reroll audio from a settings command.
        foreach (var session in sessions.Values)
            if (session.HasActiveSlot && session.Instance is Pawn pawn && pawn.def.defName == affected.DefName
                && ShortName(pawn) == name && active.Voices.Individual(pawn, affected) == null)
                session.ReviewVoiceOnMaintenance();
        return Applied();

        static A.SettingsResult Applied() => new(A.SettingsOutcome.SessionOnly, "US.Session.Applied".Translate());
    }
}
