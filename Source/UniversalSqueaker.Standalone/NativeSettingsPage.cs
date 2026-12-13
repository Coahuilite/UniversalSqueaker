using System;
using System.Linq;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

// A real native editor, not a second set of settings. The same target and pack identities
// are used for the visible row and the command, including unavailable saved selections.
internal sealed class NativeSettingsPage(bool failed = false)
{
    private SettingsTarget? selected;
    private Vector2 scroll;

    internal SettingsCommand? Draw(Rect body, SettingsSnapshot state)
    {
        SettingsCommand? edit = null;
        float width = body.width, y = body.y;
        float packBottom = body.yMax - 110f;
        float volume = state.Output.Volume;
        var volumeRect = new Rect(0f, packBottom + 14f, width, 44f);
        string volumeLabel = "US.Basic.Volume".Translate() + "  " + (int)Math.Round(volume * 100f) + "%";
        if (state.Readable)
        {
            float next = Widgets.HorizontalSlider(volumeRect, volume, 0f, 1f, true, volumeLabel);
            if (Math.Abs(next - volume) >= .0001f) edit = new SetVolume(next);
        }
        else Widgets.Label(volumeRect, volumeLabel);
        Widgets.Label(new Rect(0f, packBottom + 68f, width, 42f),
            (failed ? "US.Panel.Recovered" : "US.Panel.Basic").Translate());

        var domains = state.Domains;
        var domain = domains.FirstOrDefault(x => x.Target == selected);
        if (domain == null)
        {
            domain = domains.FirstOrDefault(x => x.Editable && x.Packs.Any(p => p.Available))
                ?? domains.FirstOrDefault(x => x.Packs.Count != 0) ?? domains.FirstOrDefault();
            Select(domain?.Target);
        }
        if (domain == null)
        {
            Widgets.Label(new Rect(0f, y, width, 64f), "US.Panel.NoTargets".Translate());
            return edit;
        }

        Widgets.Label(new Rect(0f, y, width, 26f), "US.Panel.Target".Translate());
        y += 28f;
        if (Widgets.ButtonText(new Rect(0f, y, width, 36f), TargetName(domain)))
        {
            var options = domains.OrderByDescending(x => x.Packs.Any(p => p.Available))
                .Select(item => new FloatMenuOption(TargetName(item), () => Select(item.Target))).ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }
        y += 44f;
        float statusHeight = Text.CalcHeight(domain.Status, width);
        Widgets.Label(new Rect(0f, y, width, statusHeight), domain.Status);
        y += statusHeight + 12f;

        // A saved disabled/fallback-only policy survives removal of the optional UI.
        // Never change it implicitly just because the player edited an assignment.
        if (state.Readable && state.Output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla)
        {
            if (Widgets.ButtonText(new Rect(0f, y, width, 36f), "US.Panel.UsePacks".Translate()))
                edit = new SetMode(SettingsMode.Fallback);
            y += 44f;
        }

        var view = new Rect(0f, y, width, Math.Max(1f, packBottom - y));
        if (domain.Packs.Count == 0)
        {
            Widgets.Label(view, "US.B.NoPackHelp".Translate());
            return edit;
        }

        float inner = width - 20f;
        float Height(SettingsPack pack) => Math.Max(38f, Text.CalcHeight(Name(pack), inner - 52f) + 8f);
        var content = new Rect(0f, 0f, inner, Math.Max(view.height - 1f, domain.Packs.Sum(Height)));
        Widgets.BeginScrollView(view, ref scroll, content);
        try
        {
            float rowY = 0f;
            foreach (var pack in domain.Packs)
            {
                bool value = pack.Selected;
                bool editable = state.Readable && domain.Editable && pack.Available;
                float height = Height(pack);
                var row = new Rect(6f, rowY, inner - 12f, height);
                Widgets.CheckboxLabeled(row, Name(pack), ref value, disabled: !editable);
                TooltipHandler.TipRegion(row, pack.Key);
                if (editable && value != pack.Selected) edit = new SetPack(domain.Target, pack.Key, value);
                rowY += height;
            }
        }
        finally { Widgets.EndScrollView(); }
        return edit;
    }

    private static string Name(SettingsPack pack)
        => pack.Label + (!pack.Available ? "  (" + "US.Basic.Missing".Translate() + ")"
            : pack.BoundActions == 0 ? "  (" + "US.Panel.NoBoundEntries".Translate() + ")" : "");

    private static string TargetName(SettingsDomain item)
    {
        var t = item.Target;
        return item.Label + "  [" + ("US.Panel.Kind." + t.Kind).Translate() + " · " + t.DefName
            + (t.Child == "" ? "" : "/" + t.Child) + "]";
    }

    private void Select(SettingsTarget? target) { selected = target; scroll = default; }
}
