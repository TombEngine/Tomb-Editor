using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The hosts move from the old alias keys (<c>Brush_Background</c>, <c>Brush_HoverHighlight</c> and the rest of the <c>aliases</c> of
/// <c>darkui-tokens.json</c>) to the token keys (R8 plan, section 2.2). The ceiling of each project is the number of reads today (resource references
/// in XAML, string literals in C#); a lane lowers it, to 0 at the end of its migration, and a merge that brings an old key back fails.
/// </summary>
[TestClass]
public class HostAliasReadTests
{
    [TestMethod]
    public void TheReadsOfTheOldAliasKeys_StayWithinTheCeilingOfEachProject()
        => HostRatchets.Check(
            "HostAliasRead",
            HostScans.AliasReads(),
            "Read the token key instead (the aliases column of DARKUI-WPF-TOKEN-TABLE.md names the token of each old key).");
}
