using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using UniversalSqueaker.Sdk;

namespace UniversalSqueaker;

internal sealed partial class SettingsJournal
{
    internal static ActionAddress ActionKey(XmlElement row) => new(row["serviceFamily"]?.InnerText ?? "Pawn",
        row["targetNamespace"]?.InnerText ?? "", row["objectTarget"]?.InnerText ?? "", row["raceDefName"]?.InnerText ?? "",
        row["xenotypeDefName"]?.InnerText ?? "", row["actionKey"]?.InnerText ?? "");

    private static XmlElement[] Items(XmlElement? list)
        => list?.ChildNodes.OfType<XmlElement>().ToArray() ?? Array.Empty<XmlElement>();

    private static SettingsField[]? BasicFields(string action) => action switch
    {
        CoreActions.Select => new[] { SettingsField.SelectRequirePlayerControlled,
            SettingsField.SelectRequireAwake, SettingsField.SelectRequireNotDowned },
        CoreActions.Eat => new[] { SettingsField.Phase, SettingsField.NutritionScope, SettingsField.DrugScope },
        _ => null
    };

    // A verified installation alias changes identity alone. Normalize the initial
    // discard baseline and the working copy, keeping the byte proof untouched.
    private readonly Dictionary<ActionAddress, string> aliases = new();
    internal void RecoverActionKey(ActionTuningRecord row, string current)
    {
        var address = ActionKey(row);
        if (aliases.TryAdd(address, current))
            foreach (var old in committed.Actions.Where(r => ActionKey(r) == address)) old.actionKey = current;
        row.actionKey = current;
    }

    internal XmlElement ReadSettings(byte[] bytes)
    {
        var settings = Read(bytes).DocumentElement![UsConfigFormat.SettingsKey]!;
        if (aliases.Count != 0)
            foreach (var row in Items(settings["playerResponses"]))
                if (aliases.TryGetValue(ActionKey(row), out string? key)) row["actionKey"]!.InnerText = key;
        return settings;
    }

    // Fail destructive commands before adopting a draft. The writer checks the
    // actual file and the affected rows again at commit, including after reentry.
    internal bool CanReplace(UsConfigFormat.Snapshot? proof, Func<ActionAddress, bool>? action,
        VoicePackSelectionRecord? selection)
    {
        if (proof?.State == UsConfigFormat.DiskState.NewFile) return true;
        if (proof?.Bytes == null) return false;
        try
        {
            if (action == null && selection == null) UsConfigFormat.ValidateAndReadSettingsClass(proof);
            else
            {
                var root = ReadSettings(proof.Bytes);
                if (action != null)
                    foreach (var row in Items(root["playerResponses"]).Where(r => action(ActionKey(r))))
                        UsConfigFormat.RequireReplaceableOverride(row);
                if (selection != null)
                    foreach (var row in Items(root["audioSelections"]).Where(r => ReadKey(r) == Key(selection)))
                        UsConfigFormat.RequireReplaceableSelection(row);
            }
            return true;
        }
        catch (InvalidDataException) { return false; }
    }

    private static XmlElement EnsureList(XmlElement parent, string name)
    {
        var node = parent[name];
        if (node == null) parent.AppendChild(node = parent.OwnerDocument!.CreateElement(name));
        if (node.HasAttribute("IsNull"))
        {
            if (!node.GetAttribute("IsNull").Equals("True", StringComparison.OrdinalIgnoreCase) || Items(node).Length != 0)
                throw new InvalidDataException("AmbiguousSettingsList");
            node.RemoveAttribute("IsNull");
        }
        return node;
    }

    private void MergeActions(XmlElement settings, XmlElement written, Snapshot next, long generation)
    {
        var before = committed.Actions.ToLookup(ActionKey);
        var after = next.Actions.ToLookup(ActionKey);
        var original = Items(settings["playerResponses"]).ToLookup(ActionKey);
        var staged = Items(written["playerResponses"]);
        if (!staged.Select(ActionKey).SequenceEqual(next.Actions.Select(ActionKey)))
            throw new InvalidDataException("ConfigStagedActionMismatch");
        var candidates = staged.ToLookup(ActionKey);
        var edits = pending.Where(c => c.Generation <= generation && c.Address.HasValue).ToLookup(c => c.Address!.Value);
        foreach (var address in before.Select(g => g.Key).Union(after.Select(g => g.Key)))
        {
            bool replace = address == next.Replaced;
            if (!replace && SameActions(before[address].ToArray(), after[address].ToArray())) continue;
            var oldRows = original[address].ToArray();
            var newRows = candidates[address].ToArray();
            var changes = edits[address].ToArray();
            if (!replace && oldRows.Length != 0 && changes.Length != 0 && changes.All(c => c.Fields != null))
            {
                foreach (var field in changes.SelectMany(c => c.Fields!).Distinct())
                    MergeField(oldRows, newRows.LastOrDefault(), field);
                continue;
            }

            // Reset, import or replacement owns this entire address, never sibling
            // addresses. Refuse destructive operations on opaque content.
            foreach (var row in oldRows)
            {
                UsConfigFormat.RequireReplaceableOverride(row);
                row.ParentNode!.RemoveChild(row);
            }
            foreach (var row in newRows)
                EnsureList(settings, "playerResponses").AppendChild(settings.OwnerDocument!.ImportNode(row, true));
        }
    }

    private static void MergeField(XmlElement[] rows, XmlElement? written, SettingsField field)
    {
        if (field is SettingsField.AgeEnabled or SettingsField.MoodEnabled)
        {
            string key = field == SettingsField.AgeEnabled ? "us.core/Age" : "us.core/Mood";
            bool Matches(XmlElement response) => response["key"]?.InnerText == key;
            var updated = Items(written?["responses"]).SingleOrDefault(r => Matches(r) &&
                bool.TryParse(r["hasEnabled"]?.InnerText, out bool present) && present);
            var old = rows.SelectMany(row => Items(row["responses"])).Where(Matches).ToArray();
            if (updated == null)
            {
                foreach (var row in old) Clear(row, "hasEnabled", "enabled");
            }
            else
            {
                var target = Items(rows[^1]["responses"]).LastOrDefault(Matches);
                if (target == null)
                    EnsureList(rows[^1], "responses").AppendChild(rows[^1].OwnerDocument!.ImportNode(updated, true));
                else
                {
                    ReplaceField(target, updated, "hasEnabled");
                    ReplaceField(target, updated, "enabled");
                }
            }
            return;
        }
        var scalar = UsScalar.Known.Single(s => s.Name == field.ToString());
        string presence = scalar.Presence(), name = scalar.Field();
        if (written?[presence] == null)
        {
            // All previous occurrences must inherit. Never revive a shadowed value.
            foreach (var row in rows) Clear(row, presence, name);
        }
        else
        {
            ReplaceField(rows[^1], written, presence);
            ReplaceField(rows[^1], written, name);
        }
    }

    private static void Clear(XmlElement row, string presence, string name)
    {
        if (row[presence] is { } flag) row.RemoveChild(flag);
        if (row[name] is { } value) row.RemoveChild(value);
    }
}
