using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UniversalSqueaker.Kernel;

internal static partial class Program
{
    private sealed class S2Rolls : ISelectionRollSource
    {
        public readonly List<SelectionRollPurpose> Purposes = new();
        private readonly Queue<double> values;
        public S2Rolls(params double[] values) { this.values = new Queue<double>(values); }
        public double Next01() => throw new Exception("Selection purpose missing");
        public double Next01(SelectionRollPurpose purpose)
        {
            Purposes.Add(purpose);
            if (values.Count == 0) throw new Exception("Unexpected selection roll " + purpose);
            return values.Dequeue();
        }
        public void Complete() => Check(values.Count == 0, "S2 all scripted rolls consumed");
    }
    private sealed class S2Gate : ISoundGate
    {
        public readonly HashSet<string> Denied = new(StringComparer.Ordinal);
        public bool Playable(string sound, SelectionContext context) => !Denied.Contains(sound);
    }
    private static void S2Resources()
    {
        var sources = new AudioSourceIndex();
        for (int i = 0; i < 15; i++)
        {
            sources.ObserveOriginal("Ratkin" + i, "Pack.Actual");
            sources.ObserveFinal("Ratkin" + i, i == 1 ? null : "pack.actual");
        }
        sources.ObserveOriginal("Ratkin0", "other.pack");
        sources.ObserveFinal("Ratkin0", "other.pack");
        Check(!sources.TryBind("Ratkin0", true, out _, out var conflict) && conflict == "DuplicateFinalDeclaration", "S2 duplicate Work isolated");
        for (int i = 1; i < 15; i++)
            Check(sources.TryBind("Ratkin" + i, true, out var id, out _) && id.PackageId == "pack.actual", "S2 other fourteen / legal root replacement " + i);
        Check(!sources.TryBind("Ratkin2", false, out _, out var unsafePool) && unsafePool == "UnsafeNativePool", "S2 unsafe pool rejected");
        sources.ObserveOriginal("Deleted", "a");
        Check(!sources.TryBind("Deleted", true, out _, out var deleted) && deleted == "DeletedOrUnconstructed", "S2 delete never resurrects");
        sources.ObserveFinal("PatchedNew", null);
        Check(!sources.TryBind("PatchedNew", true, out _, out _), "S2 patch-new cannot invent owner");
        sources.ObserveOriginal("Foreign", "a");
        sources.ObserveFinal("Foreign", "b");
        Check(!sources.TryBind("Foreign", true, out _, out _), "S2 contradictory replacement source rejected");
        Check(new AudioId("Actual.Provider", "Work").ToString() == "actual.provider/Work", "S2 canonical owner is distinct from author entry");
        Check(AudioId.TryParse("actual.provider/Work", out _) && !AudioId.TryParse("Work", out _), "S2 missing binding cannot use bare name");
        sources.ObserveOriginal("Conditional", "a");
        sources.ObserveOriginal("Conditional", "b");
        sources.ObserveFinal("Conditional", "a", "Conditional", true);
        Check(sources.TryBind("Conditional", true, out var conditionalId, out _) && conditionalId.PackageId == "a",
            "S2 verified unique final source survives inactive same-name original");
        sources.ObserveOriginal("AmbiguousReplace", "a");
        sources.ObserveOriginal("AmbiguousReplace", "b");
        sources.ObserveFinal("AmbiguousReplace", null);
        Check(!sources.TryBind("AmbiguousReplace", true, out _, out var ambiguousReason) && ambiguousReason == "DuplicateOriginalDeclaration",
            "S2 missing-asset replacement still requires unique original source");
        sources.ObserveFinal("InheritedName", "a", null, true);
        Check(sources.TryBind("InheritedName", true, out var inheritedId, out _) && inheritedId.DefName == "InheritedName",
            "S2 native inherited name uses verified original node owner without fabricated original name");
        string first = S2RouteTrace();
        string second = S2RouteTrace();
        Check(first == second, "S2 two deterministic route replays");
        // Full historical route replay runs at 68dbd5c. Keep the original three ordinary
        // requests and their frozen expected values here, including the old case label.
        var frozen = System.IO.File.ReadAllLines(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixtures", "us-s2-golden.txt"));
        string expected = string.Join("\n", frozen.Where(line => line.StartsWith("Fallback ", StringComparison.Ordinal)
            || line.StartsWith("Bench ", StringComparison.Ordinal) || line.StartsWith("Armor ", StringComparison.Ordinal))) + "\n";
        Check(first == expected, "S2 ordinary routes match frozen rows");
        Console.Write(first);
        S2BoundRequests();
        S2WeightedAgeAndEgg();
    }
    private static VoicePackEntry S2Entry(string pack, AudioDomain domain, string sound)
    {
        return new VoicePackEntry(pack, domain, 1, new Dictionary<string, IReadOnlyList<ActionSoundSet>>
        {
            ["us.core/Work"] = new[] { new ActionSoundSet(new[] { sound }, null, 1) }
        });
    }
    private static string S2RouteTrace()
    {
        var race = AudioDomains.RaceOnly("Ratkin");
        var xeno = new AudioDomain(race.Race, new XenotypeKey("X"));
        var bench = AudioDomain.NonPawn("bench", "A");
        var armor = AudioDomain.NonPawn("armor", "A");
        var entries = new[]
        {
            S2Entry("author.a/Pack", race, "actual.provider/Race"),
            S2Entry("author.b/Pack", xeno, "other.provider/Xeno"),
            S2Entry("bench.author/Pack", bench, "bench.audio/Work"),
            S2Entry("armor.author/Pack", armor, "armor.audio/Work")
        };
        var pool = new SqueakPoolRegistry(entries);
        var text = new StringBuilder();
        void Case(string label, AudioDomain domain, S2Gate gate, params double[] draws)
        {
            var random = new S2Rolls(draws);
            var result = pool.Select(new SelectionContext(domain, "us.core/Work", AgeBucket.Adult, true), gate, random);
            random.Complete();
            Check(result.IsNone || result.Resource.HasValue, "S2 selected resource has complete identity");
            if (!result.IsNone)
            {
                // D-A separates the requesting subject from the supplying audio domain.
                var supplyingDomain = entries.Single(entry => entry.PackKey == result.PoolStableKey).Domain;
                Check(result.SelectedContext?.Domain == supplyingDomain, "S2 actual supplying domain retained");
                Check(result.SelectedContext?.ActionKey == "us.core/Work", "S2 requested action retained across source tiers");
                Check(!string.IsNullOrEmpty(result.SelectedEntryKey), "S2 actual source entry retained");
            }
            text.Append(label).Append(" ").Append(result.SoundKey ?? "None").Append(" ")
                .Append(result.PoolStableKey ?? "-").Append(" ").Append(result.Tier?.ToString() ?? "-")
                .Append(" rolls=").Append(string.Join(",", random.Purposes)).Append(" state=")
                .Append(result.IsNone ? "NoCandidate" : "Selected").Append('\n');
        }
        Case("Fallback", xeno, new S2Gate());
        Case("Bench", bench, new S2Gate());
        Case("Armor", armor, new S2Gate());
        Check(bench != armor && bench.Parent == bench, "S2 exact NonPawn namespaces have no Pawn parent");
        return text.ToString();
    }
}
