using System.IO;
using System.Reflection;
using TestSupport;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The second driver of the characterization goldens: each covered command of a command group runs through <c>host.RunAsync(interactiveId)</c> instead of the command table, and the level, the state of the
/// editor, the messages, the events and the configuration are compared with the same goldens as <see cref="CommandEffectsTests"/> (the undo round trips of the same cases run through the host in
/// <see cref="UndoRoundTripThroughTheHostTests"/>). No golden is written here.
/// </summary>
/// <remarks>
/// The cases are those of the commands that a registered group claims (<see cref="RegisteredGroups"/>), so a group that moves adds its commands to this driver by registering, and two smoke cases that always
/// run. The one difference of the host is the place and the number of the notices of the undo stack among the events, which <see cref="UndoNoticeNormalizer"/> reduces to the payload of the last one in both texts.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class CommandEffectsThroughTheHostTests
{
    /// <summary>
    /// Gets the commands that always run through the host, whether or not a group claims them, so that the driver and the normalizer are proved on real host output from the first seam on.
    /// </summary>
    private static readonly (string Command, string Case)[] s_smokeCases = [("RaiseQA1Click", string.Empty), ("SetWall", string.Empty)];

    /// <summary>Gets the cases of the claimed commands and the smoke cases; a case with an action of its own is no command run and is left to the direct driver.</summary>
    public static IEnumerable<object[]> Cases
        => [.. CommandCases.All
            .Where(static item => item.Action is null && (RegisteredGroups.ClaimedIds.Contains(item.Command) || s_smokeCases.Contains((item.Command, item.Name))))
            .Select(static item => new object[] { item.Command, item.Name })];

    /// <summary>Gets the display name of a case.</summary>
    public static string DisplayName(MethodInfo method, object[] data)
        => CommandEffectsTests.DisplayName(method, data);

    [TestMethod]
    [DynamicData(nameof(Cases), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCommandRunByTheHostDoesWhatTheGoldenSays(string command, string caseName)
    {
        CommandCase commandCase = CommandCases.Find(command, caseName);
        string expected = CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.CommandGoldens, commandCase.GoldenName + ".txt"));

        (string text, string[] refused) = CommandRunner.Run(commandCase with { Action = (workspace, _) => HostRuns.RunToCompletion(workspace, command) }, execution => (CommandReport.Create(execution), execution.RefusedWindows));

        Assert.AreEqual(0, refused.Length, $"The command {command} tried to open a window ({string.Join("; ", refused)}) when the host ran it.");

        // The normalizer hides the number of notices (the interactive command raised one for each push, the host raises one for the run), so the count is checked here.
        Assert.AreEqual(UndoNoticeNormalizer.CountNotices(expected) > 0 ? 1 : 0, UndoNoticeNormalizer.CountNotices(text), $"{commandCase} run by the host raises one notice of the undo stack, as one step, when the interactive command raised any.");

        string normalizedExpected = UndoNoticeNormalizer.Normalize(expected);
        string normalizedActual = UndoNoticeNormalizer.Normalize(Golden.Normalize(text));

        Assert.AreEqual(normalizedExpected, normalizedActual, $"{commandCase} run by the host differs from its golden:{Environment.NewLine}{LineDiff.Describe(normalizedExpected, normalizedActual)}");
    }

    [TestMethod]
    public void TheNormalizerMovesTheNoticeOfTheUndoStackOutOfTheEventsAndKeepsEverythingElse()
    {
        const string Direct = "outcome: completed\nevents: \n  UndoStackChangedEvent undo=True redo=False\n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\nconfiguration changes: none\n";
        const string WrongFlags = "outcome: completed\nevents: \n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\n  UndoStackChangedEvent undo=False redo=False\nconfiguration changes: none\n";
        const string Host = "outcome: completed\nevents: \n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\n  UndoStackChangedEvent undo=True redo=False\nconfiguration changes: none\n";
        const string TwoPushes = "outcome: completed\nevents: \n  UndoStackChangedEvent undo=True redo=False x2\n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\nconfiguration changes: none\n";
        const string Changed = "outcome: completed\nevents: \n  SuspendRenderingEvent\n  RoomPropertiesChangedEvent room 0\n  UndoStackChangedEvent undo=True redo=False\nconfiguration changes: none\n";
        const string NoNotice = "outcome: completed\nevents: \n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\nconfiguration changes: none\n";

        Assert.AreEqual(2, UndoNoticeNormalizer.CountNotices(TwoPushes));
        Assert.AreEqual(1, UndoNoticeNormalizer.CountNotices(Host));
        Assert.AreEqual(UndoNoticeNormalizer.Normalize(Direct), UndoNoticeNormalizer.Normalize(Host));
        Assert.AreEqual(UndoNoticeNormalizer.Normalize(Direct), UndoNoticeNormalizer.Normalize(TwoPushes), "One notice or two is the place of a push, not a difference of the effect.");
        Assert.AreNotEqual(UndoNoticeNormalizer.Normalize(Direct), UndoNoticeNormalizer.Normalize(Changed), "Another event is a difference.");
        Assert.AreNotEqual(UndoNoticeNormalizer.Normalize(Direct), UndoNoticeNormalizer.Normalize(NoNotice), "A run with no notice is a difference.");
        Assert.AreNotEqual(UndoNoticeNormalizer.Normalize(Direct), UndoNoticeNormalizer.Normalize(WrongFlags), "A notice with other flags is a difference: the Undo item would stay disabled.");
    }
}
