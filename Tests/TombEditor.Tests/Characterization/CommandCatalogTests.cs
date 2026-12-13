using System.IO;
namespace TombEditor.Tests.Characterization;

/// <summary>Locks in the names, types, default hotkeys and menu entries of the commands, which the next command system has to keep.</summary>
[TestClass]
[DoNotParallelize]
public class CommandCatalogTests
{
    [TestMethod]
    public void TheCatalogOfTheCommandsIsWhatTheGoldenSays()
    {
        string catalog = null!;
        Exception? failure = null;

        // The hotkey sets check for conflicts and may show a dialog, so they run on a thread under the window guard.
        var thread = new Thread(() =>
        {
            using var guard = new WindowCreationGuard();

            try
            {
                catalog = CommandCatalog.Create();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            if (guard.Refused.Count > 0)
                failure = new InvalidOperationException("The catalog tried to open a window: " + string.Join("; ", guard.Refused), failure);
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
            throw new InvalidOperationException("The catalog could not be created.", failure);

        GoldenFiles.Verify(Path.Combine(GoldenFiles.Goldens, "CommandCatalog.txt"), catalog, "The catalog of the commands");
    }
}
