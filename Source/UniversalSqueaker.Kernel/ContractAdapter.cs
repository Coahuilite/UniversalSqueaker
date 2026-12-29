extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Responses;
using A = author::UniversalSqueaker;
using AA = author::UniversalSqueaker.Authoring;
using AR = author::UniversalSqueaker.Responses;

namespace UniversalSqueaker;

// The algorithms keep their original BCL identities. Contract values are copied into those
// identities rather than cast across assemblies or passed through as runtime owners.
internal static class ContractAdapter
{
    // A rejected declaration never leaves a partially populated object on the native Def.
    // Record the short-ID decision only once the complete action parsed successfully.
    private static readonly HashSet<string> generated = new(StringComparer.Ordinal);
    internal static bool UsesDefName(UsActionDef def)
        => generated.Contains(UsPackageIdentity.Of(def.modContentPack) + "/" + def.defName);

    internal static ActionDeclaration Action(UsActionDef def, string identity)
    {
        var declaration = new ActionDeclaration();
        declaration.LoadDataFromXmlCustom(def.declaration.Node ?? throw new ArgumentException("MissingActionDeclaration"));
        var resolved = declaration.ForDef(identity);
        if (declaration.Key.Length == 0 && resolved.Key == identity) generated.Add(identity);
        return resolved;
    }

    internal static VoicePackDeclaration Pack(AA.VoicePackDeclaration value)
    {
        var pack = new VoicePackDeclaration();
        pack.LoadDataFromXmlCustom(value.Node ?? throw new ArgumentException("MissingPackDeclaration"));
        return pack;
    }

    internal static IReadOnlyList<BehaviorSource> Sources(AA.BehaviorSourceDeclaration value)
    {
        var declaration = new BehaviorSourceDeclaration();
        declaration.LoadDataFromXmlCustom(value.Node ?? throw new ArgumentException("MissingBehaviorDeclaration"));
        return declaration.Sources;
    }

    internal static (string ActionId, BehaviorValues Values) Preset(PresetActionValues item)
    {
        if (item.Node is not XmlElement node) throw new ArgumentException("MissingPresetAction");
        var document = new XmlDocument { XmlResolver = null };
        var snapshot = document.CreateElement("snapshot");
        var action = document.CreateElement("action");
        foreach (XmlAttribute attribute in node.Attributes) action.SetAttribute(attribute.Name, attribute.Value);
        foreach (XmlNode child in node.ChildNodes) action.AppendChild(document.ImportNode(child, true));
        snapshot.AppendChild(action);
        var parsed = BehaviorSourceXml.ReadSource(snapshot, new BehaviorDomain("Pawn", "", "template"), "template", preset: true)
            .Contributions.Single();
        if (parsed.RequiredFacts.Length != 0) throw new ArgumentException("PlayerTemplateCannotChangeFixedCondition");
        if (!AuthorXml.ActionId(parsed.Action) || !parsed.Values.Valid || !parsed.Values.ApplicableTo("Pawn"))
            throw new ArgumentException("InvalidPlayerTemplate");
        return (parsed.Action, parsed.Values);
    }

    private static Condition Condition(AR.Condition value) => new(value.Operation, value.Fact, value.Children.Select(Condition).ToArray());

    internal static NotificationContract Notification(AA.NotificationContract value)
        => new(value.ActionId, value.IntervalTicks, value.Priority, Condition(value.Restriction));

    internal static IUsDefinitionProvider Provider(object value) => new ProviderAdapter((AA.IUsDefinitionProvider)value);
    private sealed class ProviderAdapter : IUsDefinitionProvider
    {
        private readonly AA.IUsDefinitionProvider provider;
        internal ProviderAdapter(AA.IUsDefinitionProvider provider) { this.provider = provider; }
        public void Collect(ProviderBatch batch)
        {
            var incoming = new AA.ProviderBatch();
            provider.Collect(incoming);
            foreach (var fact in incoming.Facts) batch.AddFactSource(new FactAdapter(fact));
            foreach (var rule in incoming.Responses) batch.AddResponse(new RuleAdapter(rule));
        }
    }

    private sealed class FactAdapter : IUsFactSource
    {
        private readonly AA.IUsFactSource source;
        internal FactAdapter(AA.IUsFactSource source) { this.source = source; }
        public string Key => source.Key;
        public Truth Capture(string subject) => (Truth)source.Capture(subject);
    }

    // The one input context shared by all Core rules has one matching author context.
    // No producer or callback can reinterpret the instance as a configuration domain.
    private static readonly ConditionalWeakTable<ResponseContext, AR.ResponseContext> contexts = new();
    private sealed class RuleAdapter : IUsResponseRule
    {
        private readonly AR.IUsResponseRule rule;
        internal RuleAdapter(AR.IUsResponseRule rule) { this.rule = rule; }
        public string Key => rule.Key;
        public ResponseStage Stage => (ResponseStage)rule.Stage;
        public ResponseContribution Evaluate(ResponseContext context)
        {
            var authorContext = contexts.GetValue(context, value =>
            {
                var fact = value.Ingestion;
                return new AR.ResponseContext(value.Subject, value.Values, fact == null ? null
                    : new A.IngestionResultFact(fact.Ingester, fact.Item, fact.ItemDef, fact.Nutrition));
            });
            var contribution = rule.Evaluate(authorContext);
            return new ResponseContribution(contribution.Pitch, contribution.Volume);
        }
    }
}
