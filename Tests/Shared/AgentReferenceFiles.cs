using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TombLib.Workbench.AgentBridge.Reference;

namespace TestSupport;

/// <summary>
/// Compares the committed command reference of a tool in <c>docs/agents</c> with the reference that its catalog gives now, so a change of the commands that did not
/// write the reference again fails. <c>Tools/AgentReference</c> writes every reference.
/// </summary>
/// <remarks>
/// This file is linked into the test project of every tool that has an agent bridge.
/// </remarks>
internal static class AgentReferenceFiles
{
    /// <summary>Fails when the committed reference of the tool differs from the one that its catalog gives.</summary>
    /// <param name="reference">The reference of the tool, as the tool composes it.</param>
    public static void AssertCurrent(AgentToolReference reference)
    {
        string path = Path.Combine(RepositoryLocator.FindRoot(), "docs", "agents", AgentCommandReferenceWriter.FileName(reference.Tool));
        string expected = AgentCommandReferenceWriter.Write(reference);
        const string Regenerate = "Write the references again with: dotnet run --project Tools/AgentReference -p:Platform=x64";

        Assert.IsTrue(File.Exists(path), $"The command reference {path} is missing. {Regenerate}");

        string[] committed = File.ReadAllText(path).Replace("\r\n", "\n").Split('\n');
        string[] written = expected.Split('\n');

        for (int i = 0; i < Math.Max(committed.Length, written.Length); i++)
        {
            string committedLine = i < committed.Length ? committed[i] : "<end>";
            string writtenLine = i < written.Length ? written[i] : "<end>";

            if (!string.Equals(committedLine, writtenLine, StringComparison.Ordinal))
                Assert.Fail($"The command reference {path} is stale from line {i + 1}: it says [{committedLine}], the catalog gives [{writtenLine}]. {Regenerate}");
        }
    }
}
