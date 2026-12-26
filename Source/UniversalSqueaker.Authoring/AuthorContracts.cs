using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Responses;

// These signatures and defaults are shared by every compiled provider in this
// Bootstrap generation. Selection, validation and evaluation live in Framework.
namespace UniversalSqueaker
{
    public sealed class IngestionResultFact
    {
        public readonly string Ingester, Item, ItemDef;
        public readonly double Nutrition;
        public IngestionResultFact(string ingester, string item, string itemDef, double nutrition)
        { Ingester = ingester; Item = item; ItemDef = itemDef; Nutrition = nutrition; }
    }
}

namespace UniversalSqueaker.Authoring
{
    public interface IUsDefinitionProvider
    {
        void Collect(ProviderBatch batch);
    }

    public interface IUsFactSource
    {
        string Key { get; }
        Truth Capture(string subject);
    }

    public sealed class ProviderBatch
    {
        private readonly List<IUsFactSource> facts = new();
        private readonly List<IUsResponseRule> responses = new();
        public IReadOnlyList<IUsFactSource> Facts => facts;
        public IReadOnlyList<IUsResponseRule> Responses => responses;

        public void AddResponse(IUsResponseRule response)
            => responses.Add(response ?? throw new ArgumentNullException(nameof(response)));

        public void AddFactSource(IUsFactSource fact)
            => facts.Add(fact ?? throw new ArgumentNullException(nameof(fact)));
    }

    public sealed class NotificationContract
    {
        public string ActionId { get; }
        public string FactId => ActionId + "/Notification";
        internal long IntervalTicks { get; }
        internal int Priority { get; }
        internal Condition Restriction { get; }

        internal static bool IsActionId(string value) => !string.IsNullOrWhiteSpace(value) && value == value.Trim()
            && value.IndexOf('/') > 0 && !value.EndsWith("/", StringComparison.Ordinal);

        public NotificationContract(string actionId, long intervalTicks = 0, int priority = 0, Condition? restriction = null)
        {
            if (!IsActionId(actionId)) throw new ArgumentException("Complete ActionId required", nameof(actionId));
            if (intervalTicks < 0) throw new ArgumentOutOfRangeException(nameof(intervalTicks));
            ActionId = actionId;
            IntervalTicks = intervalTicks;
            Priority = priority;
            Restriction = restriction ?? new Condition("all");
        }
    }
}

namespace UniversalSqueaker.Responses
{
    public enum Truth { False = 0, True = 1, Unknown = 2 }
    public enum ResponseStage { Age = 0, Mood = 1 }

    public sealed class Condition
    {
        public readonly string Operation;
        public readonly string Fact;
        public IReadOnlyList<Condition> Children { get; }

        public Condition(string operation, string fact = "", params Condition[] children)
        {
            if (operation != "ref" && operation != "all" && operation != "any" && operation != "not")
                throw new ArgumentException("Unknown condition operation");
            if (children == null || children.Any(x => x == null)
                || operation == "not" && children.Length != 1
                || operation == "ref" && (string.IsNullOrWhiteSpace(fact) || children.Length != 0))
                throw new ArgumentException("Invalid condition shape");
            Operation = operation;
            Fact = fact;
            Children = Array.AsReadOnly((Condition[])children.Clone());
        }

        public IEnumerable<string> RequiredFacts()
        {
            if (Operation == "ref") yield return Fact;
            foreach (var child in Children)
                foreach (string key in child.RequiredFacts()) yield return key;
        }
    }

    public readonly struct ResponseContribution
    {
        public readonly double Pitch;
        public readonly double Volume;
        public ResponseContribution(double pitch, double volume)
        { Pitch = pitch; Volume = volume; }
    }

    public sealed class ResponseContext
    {
        public readonly string Subject;
        public readonly IngestionResultFact? Ingestion;
        private readonly Dictionary<string, double> values;

        public ResponseContext(string subject, IEnumerable<KeyValuePair<string, double>> values,
            IngestionResultFact? ingestion = null)
        {
            Subject = subject;
            Ingestion = ingestion;
            this.values = values.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
        }

        public bool TryRead(string key, out double value) => values.TryGetValue(key, out value);
        public double Require(string key) => values.TryGetValue(key, out double value)
            ? value : throw new InvalidOperationException("MissingResponseInput:" + key);
        public double Optional(string key, double identity) => values.TryGetValue(key, out double value) ? value : identity;
    }

    public interface IUsResponseRule
    {
        string Key { get; }
        ResponseStage Stage { get; }
        ResponseContribution Evaluate(ResponseContext context);
    }
}
