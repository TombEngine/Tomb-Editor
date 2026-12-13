using TestSupport;

namespace TombEditor.Tests.Characterization;

/// <summary>Locks in the names, types, default hotkeys, menu entries and toolbar buttons of the commands, which the next command system has to keep.</summary>
[TestClass]
[DoNotParallelize]
public class CommandCatalogTests
{
    [TestMethod]
    public void TheCatalogOfTheCommandsIsWhatTheGoldenSays()
    {
        // The hotkey sets check for conflicts and may show a dialog, so they run on a thread under the window guard.
        string catalog = StaWorker.Run("The catalog of the commands", () =>
        {
            using var guard = new WindowCreationGuard();

            string text = CommandCatalog.Create();

            if (guard.Refused.Count > 0)
                throw new InvalidOperationException("The catalog tried to open a window: " + string.Join("; ", guard.Refused));

            return text;
        });

        Golden.Verify(CharacterizationPaths.Goldens, "CommandCatalog", catalog);
    }
}
