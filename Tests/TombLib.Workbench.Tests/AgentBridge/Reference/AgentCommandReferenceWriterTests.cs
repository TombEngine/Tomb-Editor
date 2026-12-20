using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;

namespace TombLib.Workbench.Tests.AgentBridge.Reference;

[TestClass]
public class AgentCommandReferenceWriterTests
{
    private static readonly AgentTool s_tool = new("sample", "Sample Tool", "Sample.exe", IsAvailable: true) { RelayArguments = ["--mcp-relay", "projects"] };

    [TestMethod]
    public void EachCommandSaysWhatTheModesLetItDo()
    {
        string text = Write();

        StringAssert.Contains(text, "| [`doc.read`](#docread) | Query | runs | Read Document |");
        StringAssert.Contains(text, "| [`doc.insert`](#docinsert) | Action | runs | Insert Text |");
        StringAssert.Contains(text, "| [`doc.save`](#docsave) | Action | asks | Save Document |");
        StringAssert.Contains(text, "| [`history.undo`](#historyundo) | Action | Full control only | Undo |");

        StringAssert.Contains(Section(text, "doc.read"), "Query: it reads and never asks.");
        StringAssert.Contains(Section(text, "doc.insert"), "Action, recommended: Auto runs it without asking.");
        StringAssert.Contains(Section(text, "doc.save"), "Action, off by default: Auto asks the user first");
        StringAssert.Contains(Section(text, "history.undo"), "Action, Full control only");
    }

    [TestMethod]
    public void TheCommandsAreGroupedByCategory_InTheOrderTheCategoriesFirstAppear_AndTheOrderOfTheToolWithin()
    {
        string text = Write();

        int documents = text.IndexOf("## Documents\n", StringComparison.Ordinal);
        int history = text.IndexOf("## History\n", StringComparison.Ordinal);
        int read = text.IndexOf("### `doc.read`", StringComparison.Ordinal);
        int insert = text.IndexOf("### `doc.insert`", StringComparison.Ordinal);
        int save = text.IndexOf("### `doc.save`", StringComparison.Ordinal);
        int undo = text.IndexOf("### `history.undo`", StringComparison.Ordinal);

        Assert.IsTrue(documents >= 0 && history > documents, "Documents appears first in the list of the tool.");
        Assert.IsTrue(read > documents && insert > read && save > insert && save < history, "The documents commands, the save listed after the undo included, sit under Documents in the order of the tool.");
        Assert.IsTrue(undo > history);
    }

    [TestMethod]
    public void TheArgumentsAndTheAnswerAreTables_AndACommandWithoutThemSaysSo()
    {
        string text = Write();
        string insert = Section(text, "doc.insert");
        string read = Section(text, "doc.read");
        string save = Section(text, "doc.save");

        StringAssert.Contains(insert, "| `line` | integer | yes |  | The line, from 1. |");
        StringAssert.Contains(insert, "| `text` | string or null | no |  | The text \\| with a bar, in one line. |", "A bar is escaped and a line break is a space, so the cell stays one cell.");
        StringAssert.Contains(insert, "| `inserted` | integer | The number of characters inserted. |");
        StringAssert.Contains(read, "**Arguments**\n\nNone.");
        StringAssert.Contains(save, "No data: the command answers whether it ran.");
    }

    [TestMethod]
    public void TheIntroductionNamesTheEntryOfTheAgentAndQuotesTheInstructions()
    {
        string text = Write();

        StringAssert.StartsWith(text, "# Sample Tool: agent commands\n");
        StringAssert.Contains(text, "`sample`, which starts `Sample.exe --mcp-relay projects`");
        StringAssert.Contains(text, "> Start with doc.read. Then edit.");
    }

    [TestMethod]
    public void TheTextIsTheSameForTheSameCatalog_WithLineFeedsAndOneAtTheEnd()
    {
        string first = Write();

        Assert.AreEqual(first, Write());
        Assert.IsFalse(first.Contains('\r'));
        Assert.IsTrue(first.EndsWith("\n", StringComparison.Ordinal) && !first.EndsWith("\n\n", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TheReferenceRequiresEveryListedCommand()
    {
        AgentToolReference reference = CreateReference();

        Assert.AreSame(reference, reference.RequireEvery(["doc.read", "history.undo"]));

        InvalidOperationException missing = Assert.ThrowsException<InvalidOperationException>(() => reference.RequireEvery(["doc.read", "doc.close"]));

        StringAssert.Contains(missing.Message, "doc.close");
    }

    [TestMethod]
    public void TheFileOfAToolIsNamedAfterItsId()
        => Assert.AreEqual("sample-commands.md", AgentCommandReferenceWriter.FileName(s_tool));

    private static string Write()
        => AgentCommandReferenceWriter.Write(CreateReference());

    private static AgentToolReference CreateReference()
    {
        CommandDescriptor[] catalog =
        [
            CommandDescriptor.Create<string>("doc.read", CommandKind.Query, static (_, _) => Task.FromResult("text"))
                .WithTitle("Read Document").WithCategory("Documents").WithDescription("Reads the document."),
            CommandDescriptor.Create<InsertArguments, InsertAnswer>("doc.insert", CommandKind.Action, static (_, _, _) => Task.FromResult(new InsertAnswer(0)))
                .WithTitle("Insert Text").WithCategory("Documents").WithDescription("Inserts text."),
            CommandDescriptor.CreateWithoutResult("history.undo", CommandKind.Action, static (_, _) => Task.CompletedTask)
                .WithTitle("Undo").WithCategory("History").WithDescription("Undoes the newest step."),
            CommandDescriptor.CreateWithoutResult("doc.save", CommandKind.Action, static (_, _) => Task.CompletedTask)
                .WithTitle("Save Document").WithCategory("Documents").WithDescription("Saves the document.")
        ];

        AgentPermissionSet permissions = AgentPermissionSet.FromCatalog(catalog, ["doc.read", "doc.insert", "doc.save"], offByDefault: ["doc.save"], fullControlOnly: ["history.undo"]);

        return new AgentToolReference(s_tool, "Start with doc.read.\nThen edit.", permissions, catalog);
    }

    // The text of one command, from its heading to the next heading of a command or of a category.
    private static string Section(string text, string id)
    {
        int start = text.IndexOf("### `" + id + "`", StringComparison.Ordinal);
        int end = text.IndexOf("\n#", start + 1, StringComparison.Ordinal);

        return end < 0 ? text[start..] : text[start..end];
    }

    private sealed record InsertArguments(
        [property: System.ComponentModel.Description("The line, from 1.")] int Line,
        [property: System.ComponentModel.Description("The text | with a bar,\nin one line.")] string? Text = null);

    private sealed record InsertAnswer([property: System.ComponentModel.Description("The number of characters inserted.")] int Inserted);
}
