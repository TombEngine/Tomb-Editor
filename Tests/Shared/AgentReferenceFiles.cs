using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TombLib.Workbench.AgentBridge.Reference;

namespace TestSupport;

/// <summary>
/// Compares the committed command reference of a tool in <c>docs/agents</c> with the reference that its catalog gives now, so a change of the commands that did not
/// write the reference again fails. <c>Tools/AgentReference</c> writes every reference. Also checks the schemas of the arguments that the reference describes.
/// </summary>
/// <remarks>
/// This file is linked into the test project of every tool that has an agent bridge, with <c>JsonSchemaCheck.cs</c>. The reference is composed without WPF, so these
/// checks run wherever .NET runs.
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

    /// <summary>
    /// Fails when an argument of a command may be null but has no default. The command framework requires every member without a default, so a caller who leaves out
    /// such an argument, as a description that says "when left out" allows, is refused with invalid arguments.
    /// </summary>
    /// <param name="reference">The reference of the tool, as the tool composes it.</param>
    /// <param name="requiredOnPurpose">The members that must be sent although they may be null, as <c>&lt;command id&gt; &lt;path&gt;</c>, such as a value whose null removes it.</param>
    public static void AssertEveryArgumentThatMayBeNullCanBeLeftOut(AgentToolReference reference, params string[] requiredOnPurpose)
    {
        string[] found = [.. reference.Catalog.SelectMany(static descriptor => JsonSchemaCheck.FindRequiredNullableMembers(descriptor.ParameterSchema).Select(member => descriptor.Id + " " + member))];
        IEnumerable<string> unexpected = found.Except(requiredOnPurpose, StringComparer.Ordinal);
        IEnumerable<string> stale = requiredOnPurpose.Except(found, StringComparer.Ordinal);

        Assert.AreEqual(string.Empty, string.Join(", ", unexpected), "These arguments may be null but have no default, so a call that leaves them out is refused.");
        Assert.AreEqual(string.Empty, string.Join(", ", stale), "These arguments are listed as required on purpose but are not required, or are gone.");
    }
}
