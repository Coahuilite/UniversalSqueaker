using System;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker.Authoring
{
    public static partial class AuthorXml
    {
        public static bool ActionId(string value) => ExactKey(value) && value.IndexOf('/') > 0 && !value.EndsWith("/", StringComparison.Ordinal);
        public static bool ExactKey(string value) => !string.IsNullOrWhiteSpace(value) && value == value.Trim();
    }

    public static partial class BuiltInPawnContracts
    {
        // Canonical scope capabilities for the official contracts. Settings and UI query the
        // same definition; presentation labels cannot change a saved value or runtime default.
        public static ActionScopeSupport SupportedScopes(string key) => key switch
        {
            CoreActions.Draft or CoreActions.Undraft => ActionScopeSupport.ActiveCommand,
            CoreActions.Attack or CoreActions.Work or CoreActions.Equip => ActionScopeSupport.AnyOccurrence | ActionScopeSupport.ActiveCommand,
            _ when Kernel.BuiltInActionKeys.Contains(key) => ActionScopeSupport.AnyOccurrence,
            _ => throw new ArgumentException("NoOfficialScopeContract:" + key, nameof(key))
        };

        // Retained declaration/Dev default. Ordinary runtime inputs can supply another supported scope.
        public static BehaviorScope DefaultScope(string key) => key == CoreActions.Work || key == CoreActions.Equip
            || SupportedScopes(key) == ActionScopeSupport.ActiveCommand ? BehaviorScope.ActiveCommand : BehaviorScope.AnyOccurrence;

        public static BehaviorScope NormalizeScope(string key, BehaviorScope scope)
        {
            var supported = SupportedScopes(key);
            if (scope == BehaviorScope.Disabled) return scope;
            var required = scope == BehaviorScope.ActiveCommand ? ActionScopeSupport.ActiveCommand : ActionScopeSupport.AnyOccurrence;
            return (supported & required) != 0 ? scope : DefaultScope(key);
        }
    }
}

namespace UniversalSqueaker
{
    public sealed partial class UsResponsePolicy
    {
        internal static bool IsOfficialInteraction(string key)
            => key == CoreActions.Select || key == CoreActions.Draft || key == CoreActions.Undraft;
    }
}

namespace UniversalSqueaker.Responses
{
    public static partial class BehaviorContract
    {
        public static string InvalidTimingUnit(string action, BehaviorValues behavior)
            => UsResponsePolicy.IsOfficialInteraction(action) && behavior.SimulationIntervalTicks.HasValue
                ? "InteractionUsesRealSeconds:RemoveSimulationIntervalTicks:" + action
                : BuiltInActionKeys.Contains(action) && !UsResponsePolicy.IsOfficialInteraction(action) && behavior.InteractionIntervalSeconds.HasValue
                    ? "SimulationUsesGameTicks:RemoveInteractionIntervalSeconds:" + action : "";
    }
}
