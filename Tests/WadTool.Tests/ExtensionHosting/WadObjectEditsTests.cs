using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Documents;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.History;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The values and sprites that an extension reads from the objects of a wad and changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadObjectEditsTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_sprites = new(WadObjectKind.SpriteSequence, WadFixture.SpriteSequenceId);
    private static readonly WadSlot s_freeSprites = new(WadObjectKind.SpriteSequence, 40);

    private readonly string _folder = Directory.CreateTempSubdirectory("wad-objects-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public void AStaticThatIsPlacedAndLit_IsAsFromTheStaticEditor()
    {
        var scale = new Vector3(2.0f, 1.5f, 2.0f);
        var position = new Vector3(0.0f, -64.0f, 32.0f);
        string byHand = string.Empty;

        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = CreateWad(TRVersion.Game.TombEngine);
            WadStatic item = host.Wads.Destination.Statics[new WadStaticId(5)];

            var editor = new StaticEditorWindowViewModel(host.OpenEditor(item.Id), host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Editors, item);
            var view = new StaticEditorWindow { DataContext = editor };
            var panel = (PanelRenderingStaticEditor)typeof(StaticEditorWindow).GetField("_panel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
            using var window = new InputWindow(view, 1000.0, 765.0);

            (panel.StaticScale, panel.StaticRotation, panel.StaticPosition) = (scale, new Vector3(0.0f, MathF.PI / 6.0f, 0.0f), position);
            editor.CalculateVisibilityBoxCommand.Execute(null);
            editor.ColBoxMaxY = 900;
            editor.ColBoxMinX = -300;
            editor.Shatter = false;
            editor.Ambient = 90;
            editor.SaveCommand.Execute(null);

            byHand = WadTextDump.Dump(host.Wads.Destination);
        }));

        using var scope = new ToolScope { Wads = { Destination = CreateWad(TRVersion.Game.TombEngine) } };
        string before = WadTextDump.Dump(scope.Wads.Destination);

        WadEditOutcome outcome = scope.CreateEdits("Placer").Apply("Place", new SetStatic(s_static)
        {
            Placement = new MeshPlacement { Scale = scale, Rotation = new Vector3(0.0f, 30.0f, 0.0f), Position = position },
            FitBoxes = true,
            CollisionBox = new WadBox(new Vector3(-300, -768, -256), new Vector3(256, 900, 256)),
            Shatters = false,
            AmbientLight = 90
        });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(byHand, WadTextDump.Dump(scope.Wads.Destination));
        Undo(scope);
        Assert.AreEqual(before, WadTextDump.Dump(scope.Wads.Destination));
    }

    [TestMethod]
    public void SpritesAreAsFromTheSpriteEditor()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string file = Path.Combine(_folder, "Sprite.png");
        var picture = new ExtensionPicture(2, 2, new byte[] { 10, 20, 30, 255, 1, 2, 3, 0, 40, 50, 60, 255, 70, 80, 90, 255 });
        WadSpriteSequence old = wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)];
        IReadOnlyList<SpriteImage> sprites = CreateWads(scope).ReadSpritesAsync(WadPlace.Destination, s_sprites).GetAwaiter().GetResult()!;
        string before = WadTextDump.Dump(wad);

        WadMeshWriter.CreateImage(picture).SaveToFile(file);

        WadSprite byHand = WadSpriteEdits.Load(file, SpriteAlignment.New);

        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply(
            "Add", new SetSprites(s_sprites, [sprites[1], new SpriteImage(picture)]), new SetSprites(s_freeSprites, [new SpriteImage(picture) { Edges = new SpriteEdges(-1, -20, 3, 4) }]));

        WadSprite added = wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites[1];

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual((byHand.Texture, byHand.Alignment), (added.Texture, added.Alignment));
        CollectionAssert.AreEqual(byHand.Texture.Image.ToByteArray(), added.Texture.Image.ToByteArray());
        Assert.AreEqual(new ColorC(0, 0, 0, 0), added.Texture.Image.GetPixel(1, 0));
        Assert.AreSame(old.Sprites[1].Texture, wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites[0].Texture);
        Assert.AreEqual((-1, 4), (wad.SpriteSequences[new WadSpriteSequenceId(40)].Sprites[0].Alignment.Start.X, wad.SpriteSequences[new WadSpriteSequenceId(40)].Sprites[0].Alignment.End.Y));
        Undo(scope);
        Assert.AreEqual(before, WadTextDump.Dump(wad));
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static Wad2 CreateWad(TRVersion.Game version)
    {
        Wad2 wad = WadFixture.Create();
        wad.GameVersion = version;

        return wad;
    }

    private static OpenWads CreateWads(ToolScope scope)
        => ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices());

    private static void Undo(ToolScope scope)
        => _ = WadHistory.Of(scope.Workspace.Destination!).History.UndoAsync().AsTask().GetAwaiter().GetResult();
}
