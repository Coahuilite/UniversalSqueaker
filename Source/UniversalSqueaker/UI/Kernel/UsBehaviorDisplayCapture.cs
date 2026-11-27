using System;
using System.Collections.Generic;
using System.Linq;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

// The concrete production sheet and the built-in full-window author enroll explicitly.
// Ordinary bindings remain registered: this detached display input is not a binding-access proxy.
internal sealed class UsBehaviorDisplayCapture
{
    internal readonly struct Stamp : IEquatable<Stamp>
    {
        internal readonly long Data, Actions, Results, Sheet;
        private readonly int language;
        private readonly string selection, diagnostic, culture;
        internal Stamp(long data, long actions, long results, long sheet, int language, string selection, string diagnostic, string culture)
        { Data = data; Actions = actions; Results = results; Sheet = sheet; this.language = language;
            this.selection = selection; this.diagnostic = diagnostic; this.culture = culture; }
        public bool Equals(Stamp other) => Data == other.Data && Actions == other.Actions && Results == other.Results && Sheet == other.Sheet
            && language == other.language && selection == other.selection && diagnostic == other.diagnostic && culture == other.culture;
        internal bool SameData(Stamp other) => Data == other.Data && language == other.language && culture == other.culture;
        internal bool Selects(string action) => selection == action;
        internal bool SameDiagnostic(Stamp other) => diagnostic == other.diagnostic;
    }

    private readonly Func<Stamp> observe;
    private readonly Func<string, long> actionRevision;
    private readonly Func<bool> active;
    private readonly Func<IReadOnlyList<string>> keys;
    private readonly Dictionary<string, Item> items = new(StringComparer.Ordinal);
    private Stamp accepted;
    private IReadOnlyList<string>? acceptedOrder;
    private UiRegionSnapshot? snapshot;
    internal readonly UiRegionReadMap Reads = new UiRegionReadMap()
        .Value<IReadOnlyList<string>>("b-action-keys", UiRegionUse.Layout)
        .ItemValue<bool>("b-action-keys", "collapsed", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "context", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "details", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "editable", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "expanded", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "explanation", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-effective", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-group", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-group-first", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-help-context", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-is-boolean", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-is-interaction-seconds", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-is-interval", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-is-parameter", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-is-pitch", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-is-volume", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-note", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-provenance", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-title", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-topic", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "field-value", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "field-visible", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "footer", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "group", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "group-first", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "has-field-note", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "has-row-result", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "has-scope-hint", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "header", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "not-editable", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "payload", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "preset-anchor", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "row-result", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<BehaviorScope?>("b-action-keys", "scope", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "scope-display", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "scope-effective", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "source", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "source-controls-visible", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "source-status", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "source-technical", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "source-topic", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "source-visible", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "technical-key", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "timing-kind", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "timing-kind-choice", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<string>("b-action-keys", "title", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemValue<bool>("b-action-keys", "visible", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemChoices<string>("b-action-keys", "field-options", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemChoices<BehaviorScope?>("b-action-keys", "scope-options", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemChoices<string>("b-action-keys", "source-options", UiRegionUse.Layout | UiRegionUse.Display)
        .ItemChoices<string>("b-action-keys", "timing-kind-options", UiRegionUse.Layout | UiRegionUse.Display);
    internal UsBehaviorDisplayCapture(Func<Stamp> observe, Func<string, long> actionRevision, Func<IReadOnlyList<string>> keys, Func<bool> active)
    { this.observe = observe; this.actionRevision = actionRevision; this.keys = keys; this.active = active; }

    internal Item Add(string key, string action, bool header, bool footer, Func<long> presentationRevision, Func<bool> visible)
    {
        var item = new Item(action, header, footer, () => actionRevision(action), presentationRevision, visible);
        items.Add(key, item);
        return item;
    }

    internal UiRegionSnapshot? CaptureCurrent()
    {
        // The actual enclosing page gate owns this domain. Registration may precede materialization;
        // do not enter the hidden page's business/item getters merely to certify an old packet.
        if (!active()) return null;
        Stamp current = observe(); // Every legal boundary; no leaf reads/factory on this return path.
        if (snapshot != null && current.Equals(accepted)) return snapshot;
        var ordered = keys();
        var packets = new UiRegionSnapshot[ordered.Count];
        // The Repeat owner replaces, never mutates, its ordered key vector. Do not publish
        // another region version when a result/shape change leaves every item unchanged.
        bool changed = snapshot == null || !ReferenceEquals(acceptedOrder, ordered);
        for (int i = 0; i < ordered.Count; i++)
        {
            packets[i] = items[ordered[i]].Capture(current);
            if (!changed && !ReferenceEquals(snapshot!.Item("b-action-keys", ordered[i]), packets[i])) changed = true;
        }
        if (!changed) { accepted = current; return snapshot; }
        var frozenKeys = Array.AsReadOnly(ordered.ToArray());
        var next = UiRegionSnapshot.Create(values => {
            values.Value<IReadOnlyList<string>>("b-action-keys", frozenKeys);
            for (int i = 0; i < ordered.Count; i++) values.Item("b-action-keys", ordered[i], packets[i]);
        });
        accepted = current; acceptedOrder = ordered; snapshot = next;
        return next;
    }

    private interface ICell
    {
        bool Observe();
        void Write(UiRegionValues values);
        void Commit();
    }
    private sealed class ValueCell<T> : ICell
    {
        private readonly string key;
        private readonly Func<T> read;
        private readonly Func<bool> active;
        private T value = default!, pending = default!;
        private bool included, pendingIncluded, initialized;
        internal ValueCell(string key, Func<T> read, Func<bool> active)
        { this.key = key; this.read = read; this.active = active; }
        public bool Observe()
        {
            pendingIncluded = active();
            if (!pendingIncluded) return included;
            pending = read();
            return !included || !initialized || !EqualityComparer<T>.Default.Equals(value, pending);
        }
        public void Write(UiRegionValues values) { if (pendingIncluded) values.Value(key, pending); }
        public void Commit()
        {
            included = pendingIncluded;
            if (included) { value = pending; initialized = true; }
        }
    }
    private sealed class ChoiceCell<T> : ICell
    {
        private readonly string key;
        private readonly Func<IReadOnlyList<UiChoice<T>>> read;
        private readonly Func<bool> active;
        private bool included, pendingIncluded;
        private IReadOnlyList<UiChoice<T>>? value, pending;
        internal ChoiceCell(string key, Func<IReadOnlyList<UiChoice<T>>> read, Func<bool> active)
        { this.key = key; this.read = read; this.active = active; }
        public bool Observe()
        {
            pendingIncluded = active();
            if (!pendingIncluded) return included;
            var next = read();
            bool changed = value == null || !ReferenceEquals(value, next) && !value.SequenceEqual(next);
            pending = changed ? UsBehaviorChoices.Freeze(next) : value;
            return !included || changed;
        }
        public void Write(UiRegionValues values) { if (pendingIncluded) values.Choices(key, pending!); }
        public void Commit() { included = pendingIncluded; if (included) value = pending; }
    }
    internal sealed class Item
    {
        private readonly string action;
        private readonly bool header, footer;
        private readonly Func<long> actionRevision, presentationRevision;
        private readonly Func<bool> visible;
        private readonly List<ICell> cells = new();
        private Stamp accepted;
        private long acceptedAction, acceptedPresentation;
        private bool wasVisible;
        private UiRegionSnapshot? snapshot;
        internal Item(string action, bool header, bool footer, Func<long> actionRevision, Func<long> presentationRevision, Func<bool> visible)
        { this.action = action; this.header = header; this.footer = footer; this.actionRevision = actionRevision;
            this.presentationRevision = presentationRevision; this.visible = visible; }
        internal void Value<T>(string key, Func<T> read, Func<bool> active)
        {
            cells.Add(new ValueCell<T>(key, read, active));
        }
        internal void Choices<T>(string key, Func<IReadOnlyList<UiChoice<T>>> read, Func<bool> active)
        {
            cells.Add(new ChoiceCell<T>(key, read, active));
        }
        internal UiRegionSnapshot Capture(Stamp current)
        {
            bool selected = current.Selects(action);
            long data = actionRevision(), presentation = presentationRevision();
            // Selection affects just the previous/new action; a closed drawer cannot depend
            // on its timing/details, source diagnostics or footer results until it opens again.
            // The shared data clock still covers domain, native facts and all configuration changes.
            if (snapshot != null && current.SameData(accepted) && data == acceptedAction && selected == accepted.Selects(action)
                && (!selected || presentation == acceptedPresentation
                    && (!footer || current.Results == accepted.Results)
                    && (!header || current.SameDiagnostic(accepted)))) return snapshot;
            bool currentVisible = visible(); // The real parent gate, before any child read.
            bool changed = snapshot == null || currentVisible != wasVisible;
            if (currentVisible)
                foreach (var cell in cells) changed |= cell.Observe();
            if (changed)
                snapshot = UiRegionSnapshot.Create(values => {
                    if (currentVisible) foreach (var cell in cells) cell.Write(values);
                    else values.Value("visible", false);
                });
            if (currentVisible) foreach (var cell in cells) cell.Commit();
            accepted = current; acceptedAction = data; acceptedPresentation = presentation; wasVisible = currentVisible;
            return snapshot!;
        }
    }
}
