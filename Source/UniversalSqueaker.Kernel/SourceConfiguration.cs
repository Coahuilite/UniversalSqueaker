using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using UniversalSqueaker.Sdk;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class RuntimeDomain
{
    // Read or prepare a candidate. The elected service never opens a product's file
    // and this operation cannot publish, adopt a candidate or change an active domain.
    internal string PrepareSources(string body)
    {
        var request = JsonSerializer.Deserialize<UsSourceRequest>(body, submission)
            ?? throw new ArgumentException("MissingSourceRequest");
        if (request.Operation == "catalog" && request.Xml == "" && request.Address == null && request.Source == null)
        {
            return UsWire.Write(new UsSourceResult
            {
                Bindings = SourceCandidates().SelectMany(entry => entry.Bindings).Select(DescribeBinding).ToArray()
            });
        }

        // Only the optional-* attributes of a saved action are safe to ignore.
        // Keep the original binding on disk, including its exact action association.
        // Declaration parsing, required facts and the publish contract stay closed.
        var retained = new HashSet<BehaviorDomain>();
        string xml = request.Xml;
        var original = xml.Length == 0 ? new XElement("behaviorSources", new XAttribute("format", 1)) : ReadXml(xml);
        var input = new XElement(original);
        foreach (var node in input.Elements("binding"))
        {
            var optional = node.Elements("snapshot").Elements("action").Attributes()
                .Where(a => a.Name.Namespace == XNamespace.None && a.Name.LocalName.Length > "optional-".Length
                    && a.Name.LocalName.StartsWith("optional-", StringComparison.Ordinal)
                    && !BehaviorSourceXml.KnownOptional(a.Name.LocalName))
                .ToArray();
            if (optional.Length == 0) continue;
            retained.Add(Address(node));
            optional.Remove();
        }
        var state = BehaviorSourceState.FromXml(input.ToString(SaveOptions.DisableFormatting));
        bool Admitted(BehaviorBinding b) =>
            OwnsTarget(b.Domain.Family, b.Domain.Namespace, b.Domain.Target, b.Domain.Child)
            && (b.Intent != BehaviorSourceIntent.Bound || !ForeignSource(b.SourceId));
        if (request.Operation == "scope" && request.Address == null && request.Source == null)
        {
            int removed = state.Bindings.RemoveAll(b => !Admitted(b));
            return UsWire.Write(new UsSourceResult
            {
                Xml = removed == 0 && retained.Count == 0 ? xml : state.ToXml(),
                Bindings = state.Bindings.Select(DescribeBinding).ToArray()
            });
        }

        var changed = new HashSet<BehaviorDomain>();
        if (request.Operation == "change" && request.Address is { } target)
        {
            var domain = new BehaviorDomain(target.Family, target.Namespace, target.Target, target.Child);
            if (!OwnsTarget(domain.Family, domain.Namespace, domain.Target, domain.Child))
                throw new ArgumentException("OutsideHostScope");
            if (request.Source == null) state.Forget(domain);
            else if (!OwnsSource(request.Source) || !state.Bind(domain, request.Source, BehaviorSources))
                throw new ArgumentException("InvalidBehaviorSource");
            changed.Add(domain);
        }
        else if (request.Operation == "refresh" && request.Address == null && request.Source == null)
        {
            // No automatic replacement of a dormant or newer snapshot. The player
            // can still explicitly change this target without affecting its siblings.
            state.Bindings.RemoveAll(b => !Admitted(b) || retained.Contains(b.Domain));
            var before = ReadXml(state.ToXml()).Elements("binding").ToDictionary(Address);
            RecoverSourceAliases(state);
            state.Refresh(BehaviorSources);
            foreach (var binding in ReadXml(state.ToXml()).Elements("binding"))
                if (!XNode.DeepEquals(before[Address(binding)], binding)) changed.Add(Address(binding));
        }
        else throw new ArgumentException("InvalidSourceRequest");

        if (changed.Count == 0) return UsWire.Write(new UsSourceResult { Xml = xml });
        var updated = ReadXml(state.ToXml()).Elements("binding").ToDictionary(Address);
        foreach (var domain in changed)
        {
            var current = original.Elements("binding").SingleOrDefault(b => Address(b).Equals(domain));
            if (current == null) original.Add(updated[domain]);
            else current.ReplaceWith(updated[domain]);
        }
        return UsWire.Write(new UsSourceResult { Xml = original.ToString(SaveOptions.DisableFormatting) });
    }

    private static XElement ReadXml(string xml)
    {
        using var reader = XmlReader.Create(new StringReader(xml),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XElement.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static BehaviorDomain Address(XElement row) => new((string?)row.Attribute("family") ?? "",
        (string?)row.Attribute("namespace") ?? "", (string?)row.Attribute("target") ?? "", (string?)row.Attribute("child") ?? "");

    private void RecoverSourceAliases(BehaviorSourceState state)
    {
        if (state.Bindings.Count == 0) return;
        foreach (var def in DefDatabase<UsBehaviorSourceDef>.AllDefsListForReading)
        {
            var pack = def.modContentPack;
            string owner = UsPackageIdentity.Of(pack);
            if (pack == null || owner == "" || pack.PackageId == owner || !ContributionAccess.Allows(def)
                || !SqueakerRuntime.Contributes(def, this)) continue;
            string old = pack.PackageId + "/" + def.defName;
            foreach (var row in state.Bindings.Where(b => b.SourceId == old && b.RejectedTimingXml == "").ToArray())
                if (BehaviorSources.FindCaptured(row.Domain, old) == null)
                    state.Bind(row.Domain, owner + "/" + def.defName, BehaviorSources);
        }
    }

    private static UsSourceBinding DescribeBinding(BehaviorBinding row) => new()
    {
        Family = row.Domain.Family, Namespace = row.Domain.Namespace, Target = row.Domain.Target, Child = row.Domain.Child,
        Intent = row.Intent.ToString(), Source = row.SourceId, Semantics = row.Snapshot?.Semantics ?? 0,
        RejectedTimingActions = row.RejectedTimingActions, RejectedTimingXml = row.RejectedTimingXml,
        Actions = row.Snapshot?.Contributions.Select(c => new UsSourceAction
        {
            Key = c.Action, Requires = c.RequiredFacts,
            Values = DescribeValues(c.Values)
        }).ToArray() ?? Array.Empty<UsSourceAction>()
    };

    // Only the read models expose author timing. The strict player submission
    // parser and OverrideScalars keep their existing field set.
    private static JsonObject DescribeValues(BehaviorValues values)
    {
        var result = JsonSerializer.SerializeToNode(values, UsWire.Format)!.AsObject();
        if (values.Chance is { } chance) result[nameof(values.Chance)] = chance;
        if (values.CheckSharedCooldown is { } check) result[nameof(values.CheckSharedCooldown)] = check;
        if (values.WriteSharedCooldown is { } write) result[nameof(values.WriteSharedCooldown)] = write;
        return result;
    }
}
