using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Verse;

namespace UniversalSqueaker.HostingTests.ForeignUi;

/// <summary>Exercises Mod.SettingsCategory() polymorphically from a third CLR assembly distinct
/// from both UniversalSqueaker.Bootstrap and the host Mod assembly, matching RimWorld's
/// Assembly-CSharp Mod Options loop under .NET 10 Tier-1 Dynamic PGO.</summary>
public static class ModOptionsDriver
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int CountEmptyCategories(IReadOnlyList<Mod> mods, int iterations)
    {
        int empty = 0;
        for (int i = 0; i < iterations; i++)
        {
            for (int m = 0; m < mods.Count; m++)
            {
                if (mods[m].SettingsCategory().Length == 0) empty++;
            }
        }
        return empty;
    }
}
