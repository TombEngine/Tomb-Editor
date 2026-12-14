using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using TestSupport;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The second driver of the characterization goldens: each covered command of a command group runs through <c>host.RunAsync(legacyId)</c> instead of the legacy table, and the level, the state of the
/// editor, the messages, the events and the configuration are compared with the same goldens as <see cref="CommandEffectsTests"/> (the undo round trips of the same cases run through the host in
/// <see cref="UndoRoundTripThroughTheHostTests"/>). No golden is written here.
/// </summary>
/// <remarks>
/// The cases are those of the commands that a registered group claims (<see cref="RegisteredGroups"/>), so a group that moves adds its commands to this driver by registering. The one difference of the host is the
/// place of the notices of the undo stack among the events, which <see cref="UndoNoticeNormalizer"/> removes from both texts.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class CommandEffectsThroughTheHostTests
{
    /// <summary>Gets the cases of the claimed commands; a case with an action of its own is no command run and is left to the legacy driver.</summary>
    public static IEnumerable<object[]> Cases
    {
        get
        {
            List<object[]> cases = [.. CommandCases.All.Where(static item => item.Action is null && RegisteredGroups.ClaimedIds.Contains(item.Command)).Select(static item => new object[] { item.Command, item.Name })];

            // A data source may not be empty; the first group that registers makes the cases real.
            return cases.Count > 0 ? cases : [[string.Empty, string.Empty]];
        }
    }

    /// <summary>Gets the display name of a case.</summary>
    public static string DisplayName(System.Reflection.MethodInfo method, object[] data)
        => CommandEffectsTests.DisplayName(method, data);

    [TestMethod]
    [DynamicData(nameof(Cases), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCommandRunByTheHostDoesWhatTheGoldenSays(string command, string caseName)
    {
        if (command.Length == 0)
            Assert.Inconclusive("No command group is registered yet.");

        CommandCase commandCase = CommandCases.Find(command, caseName);
        string expected = CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.CommandGoldens, commandCase.GoldenName + ".txt"));

        (string text, string[] refused) = CommandRunner.Run(commandCase with { Action = (editor, _) => RunThroughTheHost(editor, command) }, execution => (CommandReport.Create(execution), execution.RefusedWindows));

        Assert.AreEqual(0, refused.Length, $"The command {command} tried to open a window ({string.Join("; ", refused)}) when the host ran it.");

        string normalizedExpected = UndoNoticeNormalizer.Normalize(expected);
        string normalizedActual = UndoNoticeNormalizer.Normalize(Golden.Normalize(text));

        Assert.AreEqual(normalizedExpected, normalizedActual, $"{commandCase} run by the host differs from its golden:{Environment.NewLine}{LineDiff.Describe(normalizedExpected, normalizedActual)}");
    }

    [TestMethod]
    public void TheNormalizerMovesTheNoticeOfTheUndoStackOutOfTheEventsAndKeepsEverythingElse()
    {
        const string Legacy = "outcome: completed\nevents: \n  UndoStackChangedEvent undo=True redo=False\n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\nconfiguration changes: none\n";
        const string Host = "outcome: completed\nevents: \n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\n  UndoStackChangedEvent undo=True redo=False\nconfiguration changes: none\n";
        const string TwoPushes = "outcome: completed\nevents: \n  UndoStackChangedEvent undo=True redo=False x2\n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\nconfiguration changes: none\n";
        const string Changed = "outcome: completed\nevents: \n  SuspendRenderingEvent\n  RoomPropertiesChangedEvent room 0\n  UndoStackChangedEvent undo=True redo=False\nconfiguration changes: none\n";
        const string NoNotice = "outcome: completed\nevents: \n  SuspendRenderingEvent\n  RoomGeometryChangedEvent room 0\nconfiguration changes: none\n";

        Assert.AreEqual(UndoNoticeNormalizer.Normalize(Legacy), UndoNoticeNormalizer.Normalize(Host));
        Assert.AreEqual(UndoNoticeNormalizer.Normalize(Legacy), UndoNoticeNormalizer.Normalize(TwoPushes), "One notice or two is the place of a push, not a difference of the effect.");
        Assert.AreNotEqual(UndoNoticeNormalizer.Normalize(Legacy), UndoNoticeNormalizer.Normalize(Changed), "Another event is a difference.");
        Assert.AreNotEqual(UndoNoticeNormalizer.Normalize(Legacy), UndoNoticeNormalizer.Normalize(NoNotice), "A run with no notice is a difference.");
    }

    // The command goes through the host like a key or a menu entry (no owner window, as the runner of the goldens gives).
    private static void RunThroughTheHost(Editor editor, string command)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddTombEditor(() => editor);

        using var provider = services.BuildServiceProvider();

        CommandRunResult result = provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(command)).GetAwaiter().GetResult();

        if (result.Outcome != CommandRunOutcome.Completed)
            throw result.Exception ?? new InvalidOperationException(result.Outcome + ": " + result.Message);
    }
}
