using LevelTimes;
using TombLib.Utils;

namespace TombLib.Data.Tests.Tools;

/// <summary>LevelTimes builds levels in the game folder of a user, and a build empties the folder with the node scripts. The files of that folder are the same again afterwards, whatever goes wrong.</summary>
[TestClass]
public sealed class KeptScriptsTests
{
    private string _game = null!;
    private string _scripts = null!;

    [TestInitialize]
    public void CreateGame()
    {
        _game = Directory.CreateTempSubdirectory("te-kept-scripts-").FullName;
        _scripts = Path.Combine(_game, ScriptingUtils.GameNodeScriptPath);
    }

    [TestCleanup]
    public void DeleteGame()
        => Directory.Delete(_game, recursive: true);

    [TestMethod]
    public void AfterABuildTheFolderIsAsItWas()
    {
        WriteScripts(("a.lua", "own"), ("mine.lua", "own"));

        string copies;

        using (Keep(out StringWriter messages))
        {
            copies = CopiesNamedIn(messages);
            Build();
        }

        AssertScripts(("a.lua", "own"), ("mine.lua", "own"));
        Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(copies)));
    }

    [TestMethod]
    public void AFolderThatDidNotExistIsGoneAgain()
    {
        using (Keep(out _))
        {
            Directory.CreateDirectory(_scripts);
            Build();
        }

        Assert.AreEqual(0, Directory.GetFileSystemEntries(_game).Length);
    }

    [TestMethod]
    public void ASecondRunIsRefusedBeforeItTouchesAnything_AndTheFirstOnePutsTheFilesBack()
    {
        WriteScripts(("mine.lua", "own"));

        using (Keep(out _))
        {
            Build();

            var exception = Assert.ThrowsException<InvalidOperationException>(() => Keep(out _));

            StringAssert.Contains(exception.Message, _game);
            AssertScripts(("a.lua", "program"), ("b.lua", "program"));

            // The folder of another game is free.
            string other = Path.Combine(_game, "Other");

            new KeptScripts(other, TextWriter.Null).Dispose();
        }

        AssertScripts(("mine.lua", "own"));

        // The lock is gone with the run.
        Keep(out _).Dispose();
    }

    [TestMethod]
    public void TheSameFolderWrittenInAnotherWayIsRefusedToo()
    {
        using (Keep(out _))
        {
            string[] ways = [_game + Path.DirectorySeparatorChar, Path.Combine(_game, "Scripts", "..")];

            foreach (string way in ways)
                Assert.ThrowsException<InvalidOperationException>(() => new KeptScripts(way, TextWriter.Null), way);
        }
    }

    // A folder in the place of the file: neither can be deleted or replaced as a file, on any system.
    [TestMethod]
    public void AFileThatCannotBePutBackKeepsNoOtherAway_AndTheCopiesAreNamed()
    {
        WriteScripts(("a.lua", "own"), ("b.lua", "own"), ("z.lua", "own"));

        var messages = new StringWriter();
        var scripts = new KeptScripts(_game, messages);

        Build();
        File.Delete(Path.Combine(_scripts, "a.lua"));
        Directory.CreateDirectory(Path.Combine(_scripts, "a.lua"));
        File.WriteAllText(Path.Combine(_scripts, "other.lua"), "program");
        scripts.Dispose();

        AssertScripts(("b.lua", "own"), ("z.lua", "own"));

        string copies = CopiesNamedIn(messages);

        StringAssert.Contains(messages.ToString(), Path.Combine(_scripts, "a.lua") + ": ");
        StringAssert.Contains(messages.ToString(), $"The files as they were are in {copies}.");
        Assert.AreEqual("own", File.ReadAllText(Path.Combine(copies, "a.lua")));

        // The next run would take the files for those of the user.
        Assert.ThrowsException<InvalidOperationException>(() => Keep(out _));

        Directory.Delete(Path.GetDirectoryName(copies)!, recursive: true);
        Keep(out _).Dispose();
    }

    [TestMethod]
    public void AfterARunThatWasKilledTheNextOneNamesTheCopiesAndChangesNothing()
    {
        WriteScripts(("a.lua", "own"), ("mine.lua", "own"));

        string left = LeaveCopies();

        Build();

        string message = Assert.ThrowsException<InvalidOperationException>(() => Keep(out _)).Message;
        string copies = Path.Combine(left, "NodeCatalogs");

        StringAssert.Contains(message, "The files as they were: " + copies);
        StringAssert.Contains(message, "The folder of the game: " + _scripts);
        StringAssert.Contains(message, $"Delete the folder {left}");
        Assert.IsFalse(message.Contains("gone", StringComparison.Ordinal));
        AssertScripts(("a.lua", "program"), ("b.lua", "program"));

        // Something cleans up the folder for temporary files.
        File.Delete(Path.Combine(copies, "mine.lua"));
        StringAssert.Contains(Assert.ThrowsException<InvalidOperationException>(() => Keep(out _)).Message, "in the game folder: mine.lua");

        Directory.Delete(left, recursive: true);
        Keep(out _).Dispose();
    }

    // The game folder is untouched then, and the copies are not complete.
    [TestMethod]
    public void ARunThatWasKilledWhileItCopiedIsNoReasonToStop()
    {
        WriteScripts(("a.lua", "own"));

        string left = LeaveCopies();

        File.Delete(Path.Combine(left, "files.txt"));

        try
        {
            using (Keep(out _))
                Build();

            AssertScripts(("a.lua", "own"));
        }
        finally
        {
            Directory.Delete(left, recursive: true);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFileWhoseCopyIsGoneStaysAndIsNamed(bool isFolderGone)
    {
        WriteScripts(("b.lua", "own"), ("mine.lua", "own"));

        var messages = new StringWriter();
        var scripts = new KeptScripts(_game, messages);
        string copies = CopiesNamedIn(messages);

        if (isFolderGone)
            Directory.Delete(Path.GetDirectoryName(copies)!, recursive: true);
        else
            File.Delete(Path.Combine(copies, "mine.lua"));

        WriteScripts(("program.lua", "program"));
        scripts.Dispose();

        AssertScripts(("b.lua", "own"), ("mine.lua", "own"));
        StringAssert.Contains(messages.ToString(), Path.Combine(_scripts, "mine.lua") + ": Its copy is gone.");
        Assert.AreEqual(isFolderGone, messages.ToString().Contains(Path.Combine(_scripts, "b.lua") + ": Its copy is gone.", StringComparison.Ordinal));

        if (!isFolderGone)
            Directory.Delete(Path.GetDirectoryName(copies)!, recursive: true);
    }

    // What a run leaves that is killed after it has copied the files aside.
    private string LeaveCopies()
    {
        using (Keep(out StringWriter messages))
        {
            string root = Path.GetDirectoryName(CopiesNamedIn(messages))!;
            string left = root + "-left";

            Directory.CreateDirectory(Path.Combine(left, "NodeCatalogs"));

            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                File.Copy(file, Path.Combine(left, Path.GetRelativePath(root, file)));

            return left;
        }
    }

    // As the build does it: it deletes the files and copies its own.
    private void Build()
    {
        foreach (string file in Directory.GetFiles(_scripts))
            File.Delete(file);

        WriteScripts(("a.lua", "program"), ("b.lua", "program"));
    }

    private KeptScripts Keep(out StringWriter messages)
        => new(_game, messages = new StringWriter());

    private void WriteScripts(params (string Name, string Text)[] scripts)
    {
        Directory.CreateDirectory(_scripts);

        foreach ((string name, string text) in scripts)
            File.WriteAllText(Path.Combine(_scripts, name), text);
    }

    private void AssertScripts(params (string Name, string Text)[] scripts)
        => CollectionAssert.AreEquivalent(scripts, Directory.GetFiles(_scripts).Select(file => (Path.GetFileName(file), File.ReadAllText(file))).ToArray());

    private static string CopiesNamedIn(StringWriter messages)
        => messages.ToString().Split(" are also in ")[1].Split('\n')[0].TrimEnd('\r', '.');
}
