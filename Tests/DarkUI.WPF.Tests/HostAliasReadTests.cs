using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The hosts move from the old alias keys (<c>Brush_Background</c>, <c>Brush_HoverHighlight</c> and the rest of the <c>aliases</c> of
/// <c>darkui-tokens.json</c>) to the token keys. The ceiling of each project is the number of reads (resource references
/// in XAML, string literals in C#); a project lowers it as it migrates, to 0 at the end, and a merge that brings an old key back fails.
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
