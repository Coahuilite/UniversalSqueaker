using System;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker.Authoring;

/// <summary>An explicitly declared notification, not an arbitrary string converted into a plan.</summary>
public sealed class NotificationContract
{
    public string ActionId { get; }
    public string FactId => ActionId + "/Notification";
    internal long IntervalTicks { get; }
    internal int Priority { get; }
    internal Condition Restriction { get; }

    public NotificationContract(string actionId, long intervalTicks = 0, int priority = 0, Condition? restriction = null)
    {
        if (!AuthorXml.ActionId(actionId)) throw new ArgumentException("Complete ActionId required", nameof(actionId));
        if (intervalTicks < 0) throw new ArgumentOutOfRangeException(nameof(intervalTicks));
        ActionId = actionId;
        IntervalTicks = intervalTicks;
        Priority = priority;
        Restriction = restriction ?? new Condition("all");
    }
}
