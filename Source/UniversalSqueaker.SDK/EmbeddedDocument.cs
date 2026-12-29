using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using Verse;

namespace UniversalSqueaker.Sdk;

// Edit only the host's own document. Project the usable rows into the current
// catalog without pruning missing packs or inactive preferences on disk.
internal sealed class EmbeddedDocument
{
    private readonly XDocument xml;
    private readonly XElement settings;
    private readonly UsCatalog catalog;
    private readonly UsClient client;
    private readonly UsScalar[] fields;
    internal bool Enabled => Flag(settings, "enabled", true);
    internal string Logging => Text(settings, "diagnosticLogging", "Auto");

    internal EmbeddedDocument(UsConfigFormat.Snapshot proof, UsCatalog catalog, UsClient client, string installedId)
    {
        this.client = client;
        fields = OverrideScalars.Fields(catalog);
        string owner = client.PackageId;
        this.catalog = catalog;
        if (!UsConfigFormat.AllowsRewrite(proof.State))
            throw new InvalidDataException(UsConfigFormat.Reason(proof.State, proof.Format));
        UsConfigFormat.ValidateForLoad(proof);
        if (proof.Bytes == null)
            xml = new XDocument(new XElement(UsConfigFormat.RootKey, new XElement(UsConfigFormat.SettingsKey)));
        else
        {
            using var stream = new MemoryStream(proof.Bytes, writable: false);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            xml = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        settings = xml.Root!.Element(UsConfigFormat.SettingsKey)!;
        if (proof.State == UsConfigFormat.DiskState.Legacy)
        {
            SetEnabled((string?)settings.Element("audioMode") is null or "Fallback" or "Remix");
            settings.Element("audioMode")?.Remove();
            settings.Element("useFallbackTable")?.Remove();
        }
        if (proof.State == UsConfigFormat.DiskState.NewFile) SetEnabled(true);
        settings.SetElementValue(UsConfigFormat.MarkerKey, UsConfigFormat.Supported);
        // Earlier Workshop installs could save the disambiguated active ID.
        // Require the actual install and its own admitted declaration as evidence.
        if (installedId == owner + "_steam")
        {
            foreach (var pack in catalog.Packs.Where(p => p.PackageId == owner))
                if (Selection(pack) is { } row)
                    foreach (var key in Rows(row, "enabledPackKeys"))
                        if (!key.HasElements && !key.HasAttributes && key.Value == installedId + ":" + pack.DefName)
                            key.Value = pack.Key;
            // Only IDs generated from the Def name track an installation alias.
            // Do not supersede an explicit declaration or a newer row for the same address.
            var overrides = Rows(settings, "playerResponses").ToArray();
            var saved = overrides.Select(r => (Address.Override(r), Text(r, "actionKey"))).ToHashSet();
            foreach (var item in overrides)
            {
                if (item.Element("actionKey") is not { HasElements: false, HasAttributes: false } action
                    || !action.Value.StartsWith(installedId + "/", StringComparison.Ordinal)
                    || catalog.Actions.Contains(action.Value)) continue;
                string current = owner + action.Value.Substring(installedId.Length);
                var address = Address.Override(item);
                if (Supports(address) && catalog.RelativeActions.Contains(current) && !saved.Contains((address, current)))
                    action.Value = current;
            }
        }
    }

    private EmbeddedDocument(EmbeddedDocument previous)
    {
        xml = new XDocument(previous.xml);
        settings = xml.Root!.Element(UsConfigFormat.SettingsKey)!;
        catalog = previous.catalog;
        client = previous.client;
        fields = previous.fields;
    }

    internal EmbeddedDocument Copy() => new(this);
    internal void Save(string path)
    {
        using (var output = XmlWriter.Create(path, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize }))
            xml.Save(output);
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        if (!XNode.DeepEquals(xml.Root, XElement.Load(reader, LoadOptions.PreserveWhitespace)))
            throw new InvalidDataException("ConfigStagedDocumentMismatch");
    }
    internal void SetEnabled(bool enabled) => settings.SetElementValue("enabled", enabled.ToString());
    internal void SetLogging(string mode)
    {
        if (mode is not ("Auto" or "Enabled" or "Disabled")) throw new InvalidDataException("InvalidLoggingMode");
        if (settings.Element("diagnosticLogging") is { } previous && (previous.HasElements || previous.HasAttributes))
            throw new InvalidDataException("UnknownLoggingContent");
        settings.SetElementValue("diagnosticLogging", mode);
    }

    private static string Text(XElement row, string field, string fallback = "")
        => row.Elements(field).SingleOrDefault()?.Value ?? fallback;
    private static bool Flag(XElement row, string field, bool fallback = false)
        => bool.Parse(Text(row, field, fallback.ToString()));
    private static double Number(XElement row, string field, double fallback = 0)
        => double.Parse(Text(row, field, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Float, CultureInfo.InvariantCulture);
    private static IEnumerable<XElement> Rows(XElement parent, string name)
        => parent.Elements(name).SingleOrDefault()?.Elements("li") ?? Enumerable.Empty<XElement>();

    private static XElement List(XElement parent, string name)
    {
        var list = parent.Elements(name).SingleOrDefault();
        if (list == null) parent.Add(list = new XElement(name));
        if (list.Attribute("IsNull") is { } nil)
        {
            if (!bool.Parse(nil.Value) || list.HasElements) throw new InvalidDataException("AmbiguousSettingsList");
            nil.Remove();
        }
        return list;
    }

    private readonly record struct Address(string Family, string Namespace, string Target, string Child)
    {
        internal static Address Of(UsPack pack) => new(pack.Family, pack.Namespace, pack.Target, pack.Child);
        internal static Address Of(UsOverride row) => new(row.Family, row.Namespace, row.Target, row.Child);
        internal static Address Override(XElement row)
        {
            string family = Text(row, "serviceFamily", "Pawn");
            if (family == "Pawn" ? Text(row, "objectTarget") != "" : Text(row, "raceDefName") != "") return default;
            return new(family, Text(row, "targetNamespace"), Text(row, family == "Pawn" ? "raceDefName" : "objectTarget"),
                Text(row, "xenotypeDefName"));
        }
        internal static Address Selection(XElement row) => Text(row, "scope") switch
        {
            "Race" when Text(row, "objectDefName") == "" => new("Pawn", "", Text(row, "raceDefName"), ""),
            "Xenotype" when Text(row, "objectDefName") == "" && Text(row, "xenotypeDefName") != "" =>
                new("Pawn", "", Text(row, "raceDefName"), Text(row, "xenotypeDefName")),
            "Thing" or "WorldObject" when Text(row, "raceDefName") == "" && Text(row, "xenotypeDefName") == "" =>
                new(Text(row, "scope"), "", Text(row, "objectDefName"), ""),
            _ => default
        };
    }

    private bool Supports(Address address) => (address.Target != "" || address.Child == "")
        && catalog.Packs.Any(p => p.Family == address.Family && p.Namespace == address.Namespace
        && (address.Target == "" || p.Target == address.Target)
        && (address.Child == "" || p.Child == "" || p.Child == address.Child));

    private XElement? Selection(UsPack pack)
        => Rows(settings, "audioSelections").LastOrDefault(r => Address.Selection(r) == Address.Of(pack));

    internal bool Selected(UsPack pack) => Selection(pack) is { } row &&
        Rows(row, "enabledPackKeys").Any(k => k.Value == pack.Key);

    internal void SetPack(UsPack pack, bool value)
    {
        var row = Selection(pack);
        if (row == null)
        {
            bool pawn = pack.Family == "Pawn";
            string scope = pawn ? (pack.Child == "" ? "Race" : "Xenotype") : pack.Family;
            row = new XElement("li", new XElement("scope", scope),
                new XElement(pawn ? "raceDefName" : "objectDefName", pack.Target));
            if (pack.Child != "") row.Add(new XElement("xenotypeDefName", pack.Child));
            List(settings, "audioSelections").Add(row);
        }
        var keys = List(row, "enabledPackKeys");
        var matches = keys.Elements("li").Where(k => k.Value == pack.Key).ToArray();
        if (matches.Any(k => k.HasAttributes || k.HasElements)) throw new InvalidDataException("UnknownPackKeyContent");
        if (value && matches.Length == 0) keys.Add(new XElement("li", pack.Key));
        else if (!value) matches.Remove();
    }

    internal UsSnapshot Snapshot()
    {
        var selections = new List<UsSelection>();
        foreach (var group in Rows(settings, "audioSelections").GroupBy(Address.Selection))
        {
            var address = group.Key;
            var allowed = catalog.Packs.Where(p => Address.Of(p) == address).Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
            if (allowed.Count == 0) continue;
            var keys = Rows(group.Last(), "enabledPackKeys").Select(k => k.Value).Where(allowed.Contains).Distinct(StringComparer.Ordinal);
            selections.Add(new UsSelection { Family = address.Family, Namespace = address.Namespace,
                Target = address.Target, Child = address.Child, Keys = keys.ToArray() });
        }
        var overrides = new List<UsOverride>();
        foreach (var row in Rows(settings, "playerResponses"))
        {
            var address = Address.Override(row);
            string action = Text(row, "actionKey");
            if (!Supports(address) || !catalog.Actions.Contains(action)) continue;
            var values = Values(row);
            if (Flag(row, "hasHardIntervalTicks"))
                values["UnsupportedTiming"] = "UnsupportedBehaviorTiming:" + action;
            overrides.Add(new UsOverride { Family = address.Family, Namespace = address.Namespace,
                Target = address.Target, Child = address.Child, Action = action, Values = values });
        }
        var range = settings.Element("outputDistance") is { } distance
            ? ParseHelper.FromString<FloatRange>(distance.Value) : new FloatRange(15f, 50f);
        return new UsSnapshot
        {
            Enabled = Enabled, Volume = Number(settings, "outputVolume", 1), Activity = Number(settings, "activity", 1),
            TalkingScaling = Flag(settings, "talkingFrequency", true), AllowEggs = Flag(settings, "eggParticipation"),
            FadeStart = range.min, MaxDistance = range.max, Logging = Logging,
            SourcesXml = Sources(), Selections = selections.ToArray(), Overrides = overrides.ToArray()
        };
    }

    private string Sources()
    {
        string text = Text(settings, "behaviorSources");
        if (text == "") return "";
        if (client.Sources(new UsSourceRequest { Operation = "scope", Xml = text }) is { } scoped)
            return scoped.Xml;
        using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var sources = XElement.Load(reader, LoadOptions.PreserveWhitespace);
        foreach (var binding in sources.Elements("binding").ToArray())
        {
            string Attr(string name) => (string?)binding.Attribute(name) ?? "";
            string id = Attr("source");
            int separator = id.IndexOf('/');
            if (!Supports(new Address(Attr("family"), Attr("namespace"), Attr("target"), Attr("child")))
                || separator > 0 && !catalog.Sources.Contains(id) && catalog.OtherProducts.Contains(id.Substring(0, separator)))
                binding.Remove();
        }
        return sources.ToString(SaveOptions.DisableFormatting);
    }

    // hasX carries presence independently of the value omitted by Scribe.
    private JsonObject Values(XElement row)
    {
        var result = new JsonObject();
        foreach (var field in fields)
            if (field.Read(row) is { } value) result[field.Name] = value;
        var enabled = new JsonObject();
        var participation = new JsonObject();
        var parameters = new JsonObject();
        foreach (var response in Rows(row, "responses"))
        {
            string key = Text(response, "key");
            if (Flag(response, "hasEnabled"))
            {
                if (key == "us.core/Age") result["AgeEnabled"] = Flag(response, "enabled");
                else if (key == "us.core/Mood") result["MoodEnabled"] = Flag(response, "enabled");
                else enabled[key] = Flag(response, "enabled");
            }
            if (Flag(response, "hasParticipation")) participation[key] = Flag(response, "apply", true);
        }
        foreach (var point in Rows(row, "responseParameters")) parameters.Add(Text(point, "key"), Number(point, "value"));
        if (enabled.Count != 0) result["ResponseEnabled"] = enabled;
        if (participation.Count != 0) result["Participation"] = participation;
        if (parameters.Count != 0) result["ResponseParameters"] = parameters;
        return result;
    }

    private XElement[] Matching(UsOverride change)
    {
        var address = Address.Of(change);
        if (!Supports(address) || !catalog.Actions.Contains(change.Action)) throw new InvalidDataException("OutsideHostScope");
        return Rows(settings, "playerResponses").Where(r => Address.Override(r) == address && Text(r, "actionKey") == change.Action).ToArray();
    }

    private static XElement NewRow(UsOverride change)
    {
        var address = Address.Of(change);
        var row = new XElement("li", new XElement("actionKey", change.Action), new XElement("serviceFamily", address.Family),
            new XElement(address.Family == "Pawn" ? "raceDefName" : "objectTarget", address.Target));
        if (address.Namespace != "") row.SetElementValue("targetNamespace", address.Namespace);
        if (address.Child != "") row.SetElementValue("xenotypeDefName", address.Child);
        return row;
    }

    // Only supplied scalar keys participate. Null removes the override from
    // every layer at this exact address, so a prior duplicate cannot revive it.
    internal void PatchFields(UsOverride change)
    {
        var rows = Matching(change);
        if (change.Values.Count == 0) throw new InvalidDataException("MissingOverrideFields");
        // A clear has no value left for snapshot validation. Check the same
        // action and field eligibility as the official controls before editing.
        var action = client.Explain(change).SingleOrDefault(a => a.Action == change.Action)
            ?? throw new InvalidDataException("UnavailableAction");
        bool Applies(string name) => name switch
        {
            "SimulationIntervalTicks" => action.CanEditTicks,
            "InteractionIntervalSeconds" => action.CanEditSeconds,
            "Phase" or "NutritionScope" or "DrugScope" => change.Family == "Pawn" && action.UsesEat,
            "SelectRequirePlayerControlled" or "SelectRequireAwake" or "SelectRequireNotDowned" =>
                change.Family == "Pawn" && action.UsesSelection,
            "Scope" or "TalkingEnabled" => change.Family == "Pawn",
            _ => true
        };
        XElement? destination = rows.LastOrDefault();
        foreach (var pair in change.Values)
        {
            var field = fields.SingleOrDefault(s => s.Name == pair.Key) ?? throw new InvalidDataException("UnsupportedOverrideFields");
            if (!Applies(field.Name)) throw new InvalidDataException("InapplicableOverrideField");
            if (field.Name == "Scope" && pair.Value != null &&
                action.AllowedScopes?.Contains(pair.Value.GetValue<string>(), StringComparer.Ordinal) != true)
                throw new InvalidDataException("UnsupportedActionScope");
            if (pair.Value == null)
            {
                foreach (var row in rows) field.Set(row, null);
                continue;
            }
            if (destination == null) List(settings, "playerResponses").Add(destination = NewRow(change));
            field.Set(destination, pair.Value);
        }
    }

    internal void ReplaceOverride(UsOverride change)
    {
        var old = Matching(change);
        if (old.Any(r => !CanReplace(r, change.Values))) throw new InvalidDataException("UnknownOverrideRowContent");
        var list = List(settings, "playerResponses");
        var row = NewRow(change);
        foreach (var field in fields)
            if (change.Values[field.Name] is { } value) field.Set(row, value);
        void Response(string key, string flag, string field, JsonNode? value)
        {
            if (value != null) List(row, "responses").Add(new XElement("li", new XElement("key", key),
                new XElement(flag, "True"), new XElement(field, value.GetValue<bool>().ToString())));
        }
        Response("us.core/Age", "hasEnabled", "enabled", change.Values["AgeEnabled"]);
        Response("us.core/Mood", "hasEnabled", "enabled", change.Values["MoodEnabled"]);
        if (change.Values["ResponseEnabled"] is JsonObject responses)
            foreach (var entry in responses) Response(entry.Key, "hasEnabled", "enabled", entry.Value);
        if (change.Values["Participation"] is JsonObject participation)
            foreach (var entry in participation) Response(entry.Key, "hasParticipation", "apply", entry.Value);
        if (change.Values["ResponseParameters"] is JsonObject parameters)
            foreach (var entry in parameters)
                List(row, "responseParameters").Add(new XElement("li", new XElement("key", entry.Key), new XElement("value", entry.Value?.ToJsonString())));
        if (!JsonNode.DeepEquals(Values(row), change.Values)) throw new InvalidDataException("UnsupportedOverrideFields");
        old.Remove();
        list.Add(row);
    }

    // Replacing a complete action row must not silently delete a newer extension.
    // Untouched rows are carried through even if this SDK does not interpret them.
    private bool CanReplace(XElement row, JsonObject replacement)
    {
        if (row.HasAttributes) return false;
        foreach (var field in row.Elements())
        {
            string name = field.Name.ToString();
            if (name is "responses" or "responseParameters")
            {
                if (field.HasAttributes && !(field.Attributes().Count() == 1 && (string?)field.Attribute("IsNull") == "True"
                    && !field.HasElements)) return false;
                foreach (var item in field.Elements())
                    if (item.Name != "li" || item.HasAttributes || item.Elements().Any(e => e.HasElements || e.HasAttributes
                        || (name == "responses" ? e.Name.ToString() is not ("key" or "hasEnabled" or "enabled" or "hasParticipation" or "apply")
                            : e.Name.ToString() is not ("key" or "value")))) return false;
                continue;
            }
            if (field.HasAttributes || field.HasElements) return false;
            if (name is "actionKey" or "serviceFamily" or "targetNamespace" or "raceDefName" or "xenotypeDefName"
                or "objectTarget" or "sourcePresetDefName" or "hasHardIntervalTicks" or "hardIntervalTicks") continue;
            var scalar = fields.SingleOrDefault(f => f.Field() == name || f.Presence() == name);
            if (scalar == null || !UsScalar.Known.Contains(scalar) && replacement[scalar.Name] == null) return false;
        }
        return true;
    }
}
