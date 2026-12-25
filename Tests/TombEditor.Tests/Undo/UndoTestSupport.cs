using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Builds GPU-free editors for the undo tests. The synchronization context runs posted callbacks inline.
/// </summary>
internal static class UndoTestSupport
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
    public static PortalInstance CreateSelectedPortal(Editor editor)
    {
        var level = editor.Level;
        var room = level.Rooms[0];
        var below = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1")
        {
            Position = new VectorInt3(0, -Room.DefaultHeight / Level.FullClickHeight, 0)
        };

        level.Rooms[1] = below;

        var portal = new PortalInstance(new RectangleInt2(2, 2, 5, 5), PortalDirection.Floor, below);
        room.AddObject(level, portal);
        editor.SelectedObject = portal;

        return portal;
    }

    /// <summary>
    /// An owner for actions that take one but never show a window.
    /// </summary>
    public static IWindowOwner Owner { get; } = new FakeWindowOwner();

    private sealed class FakeWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }
}
