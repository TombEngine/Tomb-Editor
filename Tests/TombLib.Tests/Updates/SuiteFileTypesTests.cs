using Nickelony.Toolkit.FileAssociation;
using TombLib.Updates;

namespace TombLib.Test.Updates;

/// <summary>
/// The page of the file types asks which program opens each type and gives it to a copy of the suite. The shell is a stand-in here, so no test touches the registry of the machine.
/// </summary>
[TestClass]
public class SuiteFileTypesTests
{
    private string _copy = null!;
    private string _otherCopy = null!;

    [TestInitialize]
    public void CreateCopies()
    {
        string root = Path.Combine(Path.GetTempPath(), "SuiteFileTypesTests-" + Guid.NewGuid().ToString("N"));

        _copy = Directory.CreateDirectory(Path.Combine(root, "this")).FullName;
        _otherCopy = Directory.CreateDirectory(Path.Combine(root, "other")).FullName;

        foreach (string folder in new[] { _copy, _otherCopy })
        {
            foreach (var app in SuiteApp.All)
                File.WriteAllText(Path.Combine(folder, app.ExecutableName), string.Empty);
        }
    }

    [TestCleanup]
    public void DeleteCopies()
        => Directory.Delete(Path.GetDirectoryName(_copy)!, recursive: true);

    [TestMethod]
    public void AFileType_IsThisCopyOnlyWhenTheProgramThatOpensItIsTheOneInTheFolder()
    {
        var shell = new FakeShell();

        shell.Programs[".prj2"] = Path.Combine(_copy, "TombEditor.exe").ToUpperInvariant();
        shell.Programs[".wad2"] = Path.Combine(_otherCopy, "WadTool.exe");

        var statuses = SuiteFileTypes.GetStatuses(_copy, shell).ToDictionary(status => status.Extension);

        Assert.IsTrue(statuses[".prj2"].IsThisCopy);
        Assert.IsFalse(statuses[".wad2"].IsThisCopy);
        Assert.AreEqual(Path.Combine(_otherCopy, "WadTool.exe"), statuses[".wad2"].OpenedBy);
        Assert.IsFalse(statuses[".trproj"].IsThisCopy);
        Assert.IsNull(statuses[".trproj"].OpenedBy);
    }

    [TestMethod]
    public void AFileType_IsNotThisCopyWhenTheShellNamesTheProgramWithoutAFolder()
    {
        var shell = new FakeShell();

        shell.Programs[".prj2"] = "TombEditor.exe";

        Assert.IsFalse(SuiteFileTypes.GetStatuses(_copy, shell).Single(status => status.Extension == ".prj2").IsThisCopy);
    }

    [TestMethod]
    public void AFileType_IsAvailableOnlyWhenTheFolderHoldsItsProgram()
    {
        File.Delete(Path.Combine(_copy, "WadTool.exe"));

        var statuses = SuiteFileTypes.GetStatuses(_copy, new FakeShell()).ToDictionary(status => status.Extension);

        Assert.IsTrue(statuses[".prj2"].IsAvailable);
        Assert.IsFalse(statuses[".wad2"].IsAvailable);
    }

    [TestMethod]
    public void AShellThatCannotBeRead_IsAFileTypeThatNothingOpens()
    {
        var shell = new FakeShell { ReadFailure = new IOException("The key is locked.") };

        var statuses = SuiteFileTypes.GetStatuses(_copy, shell);

        Assert.AreEqual(SuiteShellIntegration.FileTypes.Count, statuses.Count);
        Assert.IsTrue(statuses.All(status => status.OpenedBy is null && !status.IsThisCopy));
    }

    [TestMethod]
    public void RegisteringACopy_ReplacesTheChoiceOfTheUserForTheTickedTypesOnly()
    {
        var shell = new FakeShell();

        shell.Programs[".prj2"] = Path.Combine(_otherCopy, "TombEditor.exe");
        shell.Programs[".wad2"] = Path.Combine(_otherCopy, "WadTool.exe");
        shell.UserChoices.Add(".prj2");

        var outcomes = SuiteFileTypes.Register(_copy, [".PRJ2"], shell);

        Assert.AreEqual(1, outcomes.Count);
        Assert.AreEqual(SuiteFileTypeResult.Registered, outcomes[0].Result);
        Assert.AreEqual(Path.Combine(_copy, "TombEditor.exe"), shell.Programs[".prj2"]);
        Assert.AreEqual(Path.Combine(_otherCopy, "WadTool.exe"), shell.Programs[".wad2"], "A type that was not asked for stays with its program.");
        Assert.IsTrue(shell.Requests.Single().ReplaceUserChoice);
        Assert.IsTrue(shell.Requests.Single().IconPath!.EndsWith(Path.Combine("Resources", "te_file.ico"), StringComparison.Ordinal));
    }

    [TestMethod]
    public void RegisteringACopyThatOpensTheTypeAlready_SaysSo()
    {
        var shell = new FakeShell();

        _ = SuiteFileTypes.Register(_copy, [".wad2"], shell);

        Assert.AreEqual(SuiteFileTypeResult.AlreadyRegistered, SuiteFileTypes.Register(_copy, [".wad2"], shell).Single().Result);
    }

    [TestMethod]
    public void RegisteringAFolderWithoutTheProgram_WritesNothing()
    {
        File.Delete(Path.Combine(_copy, "TombIDE.exe"));

        var shell = new FakeShell();

        var outcome = SuiteFileTypes.Register(_copy, [".trproj", ".prj2"], shell);

        Assert.AreEqual(SuiteFileTypeResult.Registered, outcome.Single(item => item.Extension == ".prj2").Result);
        Assert.AreEqual(SuiteFileTypeResult.ProgramMissing, outcome.Single(item => item.Extension == ".trproj").Result);
        Assert.IsFalse(shell.Programs.ContainsKey(".trproj"));
    }

    [TestMethod]
    public void ARefusalOfTheShell_IsAnOutcomeAndTheOtherTypesStillGetTheirTurn()
    {
        var shell = new FakeShell { Refused = { ".prj2" }, Crashing = { ".wad2" } };

        var outcomes = SuiteFileTypes.Register(_copy, [".prj2", ".wad2", ".trproj"], shell);

        Assert.AreEqual(SuiteFileTypeResult.Failed, outcomes[0].Result);
        Assert.AreEqual("refused", outcomes[0].Detail);
        Assert.AreEqual(SuiteFileTypeResult.Failed, outcomes[1].Result);
        Assert.AreEqual("The key is locked.", outcomes[1].Detail);
        Assert.AreEqual(SuiteFileTypeResult.Registered, outcomes[2].Result);
        Assert.IsFalse(outcomes[0].IsInEffect);
        Assert.IsTrue(outcomes[2].IsInEffect);
    }

    // A shell in memory: the program of each extension and the extensions that the user picked a program for.
    private sealed class FakeShell : IFileAssociations
    {
        public Dictionary<string, string> Programs { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> UserChoices { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Refused { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Crashing { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<FileAssociationRequest> Requests { get; } = [];

        public Exception? ReadFailure { get; init; }

        public string? GetAssociatedExecutablePath(string extension)
            => ReadFailure is null ? Programs.GetValueOrDefault(extension) : throw ReadFailure;

        public FileAssociationResult Set(FileAssociationRequest request)
        {
            Requests.Add(request);

            if (Crashing.Contains(request.Extension))
                throw new IOException("The key is locked.");

            if (Refused.Contains(request.Extension))
                return new FileAssociationResult(FileAssociationOutcome.Failed, "refused");

            if (UserChoices.Contains(request.Extension) && !request.ReplaceUserChoice)
                return new FileAssociationResult(FileAssociationOutcome.OverriddenByUserChoice, "the user picked another program");

            bool unchanged = Programs.TryGetValue(request.Extension, out string? current)
                && string.Equals(current, request.ExecutablePath, StringComparison.OrdinalIgnoreCase)
                && !UserChoices.Contains(request.Extension);

            Programs[request.Extension] = request.ExecutablePath;
            _ = UserChoices.Remove(request.Extension);

            return new FileAssociationResult(unchanged ? FileAssociationOutcome.Unchanged : FileAssociationOutcome.Applied, string.Empty);
        }
    }
}
