using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Undo;

// Makes the editors of the tests that still use one.
internal static partial class UndoTestSupport
{
    public static Editor CreateEditor(TRVersion.Game version = TRVersion.Game.TombEngine)
        => CreateEditor(new ImmediateSynchronizationContext(), version);

    /// <summary>
    /// Builds an editor with a synchronization context of the test, for example one that keeps posted callbacks until the test thread
    /// runs them.
    /// </summary>
    public static Editor CreateEditor(SynchronizationContext context, TRVersion.Game version = TRVersion.Game.TombEngine)
        => new(context, TestSettings.Create(), Level.CreateSimpleLevel(version));

    /// <summary>
    /// Builds an editor with settings of the test, for example ones that keep more undo steps than the default.
    /// </summary>
    public static Editor CreateEditor(ISettings settings, TRVersion.Game version = TRVersion.Game.TombEngine)
        => new(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel(version));

    /// <summary>
    /// Builds an editor and gives the host of its level, for a class that takes the level from there.
    /// </summary>
    public static Editor CreateEditor(out ILevelSessionHost sessions)
    {
        Editor editor = CreateEditor(out ServiceProvider services);

        sessions = services.GetRequiredService<ILevelSessionHost>();
        return editor;
    }

    /// <summary>
    /// Builds an editor and gives its services, for a test that attaches a view or a window to them. The services end with the test.
    /// </summary>
    public static Editor CreateEditor(out ServiceProvider services)
    {
        ISettings settings = TestSettings.Create();

        services = new ServiceCollection().AddSingleton(settings).AddTombEditorState().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        return new Editor(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel(TRVersion.Game.TombEngine), EditorServices.From(services));
    }

    /// <summary>
    /// Adds a room under the first room of the level, joins them with a floor portal and selects the portal.
    /// </summary>
}
