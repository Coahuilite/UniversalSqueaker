using System;
using System.Collections.Generic;

namespace UniversalSqueaker;

public sealed partial class BehaviorConfiguration
{
    internal EffectiveBehavior ResolveAction(BehaviorDomain domain, Responses.ActionPlan action, UsResponsePolicy policy,
        BehaviorSourceDirectory directory, Func<string, bool> implementationAvailable)
        => ResolveCore(domain, domain.Family, domain.Namespace, action.Key, policy.Defaults(action, domain.Family),
            directory, implementationAvailable, action.RequiredFacts, ownsDefaults: true);
}

public sealed partial class BehaviorSourceDirectory
{
    internal BehaviorSourceDirectory(IEnumerable<BehaviorSource> sources, IEnumerable<Responses.ActionPlan> actions) : this(sources)
    {
        // The catalog already validated every parent and rejected cycles. Keep this
        // index with the captured revision, including when a notification is added.
        foreach (var plan in actions) plans.Add(plan.Key, (plan.Key, plan.BaseAction, plan.InheritTicks, plan.InheritSeconds));
        foreach (var plan in plans.Values)
        {
            var path = new List<string> { plan.Key };
            for (var item = plan; item.BaseAction != "" && item.BaseAction != item.Key; item = plans[item.BaseAction])
                path.Add(item.BaseAction);
            path.Reverse();
            lineages.Add(plan.Key, path.ToArray());
        }
    }
}
