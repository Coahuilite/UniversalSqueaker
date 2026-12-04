namespace UniversalSqueaker;

public enum BehaviorScope { Disabled, AnyOccurrence, ActiveCommand }

#if !US_DISCOVERY_CONTRACT
[System.Flags]
public enum ActionScopeSupport { None = 0, AnyOccurrence = 1, ActiveCommand = 2 }
#endif
