extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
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
    internal static BehaviorValues Values(A.BehaviorValues value) => new()
    {
        Enabled = value.Enabled, TalkingEnabled = value.TalkingEnabled, AgeEnabled = value.AgeEnabled, MoodEnabled = value.MoodEnabled,
        Scope = (BehaviorScope?)value.Scope, SimulationIntervalTicks = value.SimulationIntervalTicks,
        InteractionIntervalSeconds = value.InteractionIntervalSeconds, Volume = value.Volume, Pitch = value.Pitch,
        Phase = (EatPhase?)value.Phase, NutritionScope = (EatNutritionScope?)value.NutritionScope, DrugScope = (EatDrugScope?)value.DrugScope,
        SelectRequirePlayerControlled = value.SelectRequirePlayerControlled, SelectRequireAwake = value.SelectRequireAwake,
        SelectRequireNotDowned = value.SelectRequireNotDowned, UnsupportedTiming = value.UnsupportedTiming,
        ResponseParameters = new(value.ResponseParameters, StringComparer.Ordinal), ResponseEnabled = new(value.ResponseEnabled, StringComparer.Ordinal),
        Participation = new(value.Participation, StringComparer.Ordinal),
    };

    internal static BehaviorSource Source(A.BehaviorSource value) => new()
    {
        Id = value.Id, Semantics = value.Semantics,
        Domain = new(value.Domain.Family, value.Domain.Namespace, value.Domain.Target, value.Domain.Child),
        Contributions = value.Contributions.Select(row => new BehaviorContribution
        { Action = row.Action, Values = Values(row.Values), RequiredFacts = (string[])row.RequiredFacts.Clone() }).ToList(),
    };

    private static Condition Condition(AR.Condition value) => new(value.Operation, value.Fact, value.Children.Select(Condition).ToArray());
    internal static ActionDeclaration Action(AA.ActionDeclaration value) => new()
    {
        FormatVersion = value.FormatVersion, Key = value.Key, BaseAction = value.BaseAction,
        Condition = Condition(value.Condition), Sustained = value.Sustained, Priority = value.Priority,
        Interval = value.Interval, InteractionIntervalSeconds = value.InteractionIntervalSeconds, Chance = value.Chance,
        CheckShared = value.CheckShared, WriteShared = value.WriteShared, RequiresVocal = value.RequiresVocal, TalkingEnabled = value.TalkingEnabled,
    };

    internal static NotificationContract Notification(AA.NotificationContract value)
    {
        var declaration = value.Declaration();
        return new NotificationContract(value.ActionId, declaration.Interval, declaration.Priority, Condition(declaration.Condition.Children[1]));
    }

    internal static VoicePackDeclaration Pack(AA.VoicePackDeclaration value)
    {
        var pack = new VoicePackDeclaration
        {
            Weight = value.Weight, FormatVersion = value.FormatVersion, Race = value.Race, Family = value.Family,
            Namespace = value.Namespace, Target = value.Target, Child = value.Child,
            Fallbacks = new(value.Fallbacks, StringComparer.Ordinal), Participation = new(value.Participation, StringComparer.Ordinal),
            ActionParticipation = value.ActionParticipation.ToDictionary(pair => pair.Key,
                pair => new Dictionary<string, bool>(pair.Value, StringComparer.Ordinal), StringComparer.Ordinal),
        };
        foreach (var entry in value.Entries)
            pack.Entries.Add(new VoiceEntry
            {
                Key = entry.Key, Action = entry.Action, Sound = entry.Sound, Sounds = new(entry.Sounds), Age = (Kernel.AgeBucket?)entry.Age,
                Egg = entry.Egg, Weight = entry.Weight, Enabled = entry.Enabled, Volume = entry.Volume, Pitch = entry.Pitch,
                Participation = new(entry.Participation, StringComparer.Ordinal),
            });
        return pack;
    }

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
