using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker.UI;

// Both views present the same alternatives. Only the Kernel can authorize them.
internal static class SessionChoices
{
    internal sealed record Option(string Label, string Detail, SessionVoice? Voice);
    private static string T(string key) => key.Translate();

    internal static IEnumerable<Option> For(SettingsSnapshot state, SettingsPawn pawn)
    {
        var packs = state.Domains.Where(d => SessionVoice.Supports(pawn.Target, d.Target))
            .SelectMany(d => d.Packs.Where(p => p.Available).Select(p =>
                new Option(p.Label, FieldText.Id(d.Target) + " · " + p.Key
                    + (p.HasBoundSounds ? "" : " · " + T("US.Panel.EmptyPack")), new SessionVoice(d.Target, p.Key))))
            .ToArray();
        if (packs.Length == 0 && pawn.Individual == null && pawn.ByName == null) yield break;
        yield return new(T("US.Session.Inherit"), T("US.Session.Priority"), null);
        yield return new(T("US.Session.NoPacks"), T("US.Session.Final"), new(pawn.Target, ""));
        foreach (var pack in packs) yield return pack;
    }

    internal static string Title(SettingsPawn pawn) => T("US.Session.Title") + " · " + FieldText.Id(pawn.Target)
        + (pawn.Name == "" ? "" : " · " + "US.Session.Name".Translate(pawn.Name));

    internal static string Describe(SettingsSnapshot state, SessionVoice voice)
    {
        if (voice.Key == "") return T("US.Session.NoPacks");
        var pack = state.Domains.FirstOrDefault(d => d.Target == voice.Source)?.Packs
            .FirstOrDefault(p => p.Key == voice.Key && p.Available);
        return pack == null ? T("US.B.Unavailable") + " · " + voice.Key
            : pack.Label + " · " + voice.Key;
    }

    internal static string Current(SettingsSnapshot state, SettingsPawn pawn) =>
        pawn.Individual != null ? T("US.Session.Individual") + " · " + Describe(state, pawn.Individual)
        : pawn.ByName != null ? T("US.Session.ByName") + " · " + Describe(state, pawn.ByName)
        : T("US.Session.Ordinary");
}
