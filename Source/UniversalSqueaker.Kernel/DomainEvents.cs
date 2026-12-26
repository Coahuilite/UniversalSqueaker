using System;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Responses;
using Verse;

namespace UniversalSqueaker;

public static partial class SqueakerRuntime
{
    public static bool IsControlled(Pawn pawn)
    {
        var subject = new NativeSubject(pawn);
        foreach (var domain in Domains)
            if (FindNativeSession(domain, subject, false) != null) return true;
        return false;
    }

    internal static void IngestionChanged(Pawn pawn)
    {
        var subject = new NativeSubject(pawn);
        foreach (var domain in Domains)
            FindNativeSession(domain, subject, false)?.Maintain(true);
    }

    internal static void IngestionResult(UsIngestionObservation.Result result)
    {
        var subject = new NativeSubject(result.Ingester);
        foreach (var domain in Domains)
        {
            if (!domain.Accepts(result.Ingester) || !domain.Configuration.SystemEnabled) continue;
            var plans = domain.Catalog.Candidates(false, EatPolicy.Result);
            if (plans.Length != 0)
                FindNativeSession(domain, subject, true)?.Tick(EatPolicy.Result, ingestionResult: result,
                    eventInput: (EatPolicy.Result, plans));
        }
    }

    public static bool TryTick(Pawn pawn)
    {
        if (!pawn.Spawned || pawn.Destroyed)
        {
            ReleasePawn(pawn);
            return true;
        }
        var subject = new NativeSubject(pawn);
        foreach (var domain in Domains)
        {
            if (!domain.Accepts(pawn)) continue;
            // A disabled domain retains cooldowns, but does not allocate owners.
            FindNativeSession(domain, subject, domain.Configuration.SystemEnabled)?.TickState();
        }
        return true;
    }

    internal static bool TryObservedEvent(Pawn pawn, Action synchronizeMembership, string key, SqueakTriggerOrigin origin,
        SqueakInvocationSource source, string evidence, InteractionOpportunity? interaction = null)
    {
        if (!Kernel.BuiltInActionKeys.Contains(key) || !BuiltInPawnContracts.IsEvent(key)) return false;
        string fact = BuiltInPawnContracts.FactKey(key);
        var subject = new NativeSubject(pawn);
        var invocation = new SqueakTriggerInvocation(origin, source);
        bool membershipChecked = false;
        foreach (var domain in Domains)
        {
            if (!domain.Accepts(pawn) || !domain.Configuration.SystemEnabled || !domain.Catalog.HasAction(key)) continue;
            var plans = domain.Catalog.Candidates(false, fact);
            if (plans.Length == 0 && ResponseDecision.OpportunityRejection(false, fact, interaction) == null) continue;
            if (!membershipChecked)
            {
                synchronizeMembership();
                if (CompSqueaker.For(pawn)?.ControlledInvocationAllowed(invocation) != true) return true;
                membershipChecked = true;
            }
            FindNativeSession(domain, subject, true)?.Tick(key, invocation.IsActiveCommand,
                evidence: evidence, interaction: interaction, eventInput: (fact, plans));
        }
        return true;
    }
}
