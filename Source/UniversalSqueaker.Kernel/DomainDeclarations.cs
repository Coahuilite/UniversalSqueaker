using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Authoring;
using Verse;

namespace UniversalSqueaker;

public static partial class SqueakerRuntime
{
    private static string Origin(Def def) => UsPackageIdentity.Of(def.modContentPack);
    private static string Identity(Def def) => Origin(def) + "/" + def.defName;
    private static RuntimeDomain? Route(Def def) => ContributionAccess.Allows(def) ? Contribution(Origin(def)) : null;

    /// <summary>Collect identity claims across the load once. Resolve inheritance, facts, packs and
    /// author callbacks only against the recipient's own catalog, including its built-in actions.</summary>
    public static void Initialize()
    {
        var pending = SqueakerNotifications.CloseDeclarations();
        ordinaryPolicy = null;
        products.Clear();
        Domains = KernelComposition.RuntimeSettings.Keys.OrderBy(id => id, StringComparer.Ordinal)
            .Select(id => new RuntimeDomain(id)).ToArray();
        foreach (var domain in Domains) products.Add(domain.Id, domain);
        var actions = new List<(RuntimeDomain Domain, string Source, ActionDeclaration Action)>();
        var notifications = new List<(RuntimeDomain Domain, string Package, string Source, NotificationContract Contract)>();
        foreach (var def in DefDatabase<UsActionDef>.AllDefsListForReading)
        {
            if (Route(def) is not { } owner) continue;
            string key = Identity(def);
            try { actions.Add((owner, key, ContractAdapter.Action(def.declaration.ForDef(key)))); }
            catch (Exception error) { Invalid(owner, def, "InvalidAction", error); }
        }
        foreach (var entry in pending)
        {
            if (KernelComposition.CallerId(entry.Caller) is not { } package || Contribution(package) is not { } owner) continue;
            notifications.Add((owner, package, package + "/C#", ContractAdapter.Notification(entry.Contract)));
        }
        foreach (var def in DefDatabase<UsNotificationDef>.AllDefsListForReading)
        {
            if (Route(def) is not { } owner) continue;
            try { notifications.Add((owner, Origin(def), Identity(def), new NotificationContract(def.actionId, def.intervalTicks, def.priority))); }
            catch (Exception error) { Invalid(owner, def, "InvalidNotification", error); }
        }
        var claims = actions.Select(x => (x.Domain, x.Action.Key, x.Source))
            .Concat(notifications.Select(x => (x.Domain, Key: x.Contract.ActionId, x.Source)));
        var conflicts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in claims.GroupBy(x => x.Key, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            conflicts.Add(group.Key);
            string owners = string.Join(", ", group.Select(c => c.Source).OrderBy(x => x, StringComparer.Ordinal));
            foreach (var domain in group.Select(c => c.Domain).Distinct())
                domain.Catalog.AddIssue("Action:" + group.Key + ":Duplicate identity: " + owners, "Action", "DuplicateIdentity",
                    claim: AuthoringIssue.Inputs(group.Key, owners));
        }
        var facts = new HashSet<string>(StringComparer.Ordinal);
        var responses = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in notifications)
            if (!conflicts.Contains(item.Contract.ActionId))
                item.Domain.RegisterNotification(item.Package, item.Contract);
        foreach (var runtime in Domains) facts.UnionWith(runtime.Catalog.FactKeys);
        foreach (var def in DefDatabase<UsProviderDef>.AllDefsListForReading)
        {
            if (Route(def) is not { } owner) continue;
            try
            {
                if (!DiscoveryRuntime.Admits(def.providerClass.Assembly)
                    || KernelComposition.CallerId(def.providerClass.Assembly) is not { } package
                    || Contribution(package) != owner) continue;
                owner.Catalog.AddProvider(ContractAdapter.Provider(Activator.CreateInstance(def.providerClass)!),
                    def.providerClass.FullName ?? def.providerClass.Name, facts, responses);
            }
            catch (Exception error) { Invalid(owner, def, "InvalidProvider", error); }
        }
        foreach (var runtime in Domains)
            runtime.Catalog.AddActions(actions.Where(x => x.Domain == runtime && !conflicts.Contains(x.Action.Key)).Select(x => x.Action));
        foreach (var def in DefDatabase<UsBehaviorSourceDef>.AllDefsListForReading)
        {
            if (Route(def) is not { } owner) continue;
            try
            {
                foreach (var target in def.declaration.Sources)
                {
                    var source = ContractAdapter.Source(target);
                    source.Id = Identity(def);
                    owner.RegisterSource(source);
                }
            }
            catch (Exception error) { Invalid(owner, def, "InvalidSource", error); }
        }
        foreach (var def in DefDatabase<UsVoicePackDef>.AllDefsListForReading)
        {
            if (Route(def) is not { } owner) continue;
            try
            {
                var declaration = ContractAdapter.Pack(def.declaration);
                var target = ResolvePackSubject(def.defName, declaration, owner.Catalog);
                if (target == null) continue;
                var pack = new VoicePackInfo { defName = def.defName, modContentPack = def.modContentPack };
                if (pack.TryGetPackKey(out string key))
                    owner.Inputs.AddPack(pack.OwnerId, def.defName, declaration, target, UsAudioBindings.KeyForName, key, def.defName);
                else owner.Catalog.AddIssue(def.defName + ":SelectionIdentityUnavailable", def.defName, "SelectionIdentityUnavailable");
            }
            catch (Exception error) { Invalid(owner, def, "InvalidTarget", error); }
        }

        foreach (var runtime in Domains)
        {
            runtime.Complete();
            ReportAuthoringIssues(runtime.Catalog);
        }
        var shared = DomainFor(KernelComposition.PackageId);
        catalog = shared?.Catalog ?? new DefinitionCatalog(720, 216, fullDevCandidate: true).Publish();
        Audio = shared?.Audio ?? Kernel.AudioCatalog.Empty;
        AudioSnapshot = shared?.AudioRevision ?? 0;
        var admitted = Domains.SelectMany(r => r.Inputs.Packs).ToArray();
        IndexNativeObjects(admitted);
        VoicePackDirectory.RefreshWithAdmissions(Domains.SelectMany(r => r.Inputs.Entries).ToArray(), admitted);
    }

    private static void Invalid(RuntimeDomain domain, Def def, string reason, Exception error)
        => domain.Catalog.AddIssue(def.defName + ":" + reason + ":" + error.Message, def.defName, reason, detail: error.Message);

    private static void ReportAuthoringIssues(DefinitionCatalog definitions)
    {
        foreach (var issue in definitions.IssueRecords)
            if (!issue.DetailOnly)
                SqueakLog.AuthoringRejectedKnown(issue.Detail, issue.Target, issue.Reason, issue.Source, issue.Action, issue.Claim);
        var described = new HashSet<string>(definitions.IssueRecords.Select(x => x.Message), StringComparer.Ordinal);
        foreach (var message in definitions.Issues.Where(x => !described.Contains(x)))
            SqueakLog.AuthoringRejected(message);
    }
}
