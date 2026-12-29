using System.Numerics;
using TestSupport;
using TombEditor.Features.Dialogs.TextureRemap;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Features.Dialogs.TextureRemap;

/// <summary>A texture remap is one undo step of the rooms and the animated texture sets.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TextureRemapWindowViewModelTests
{
    // The faces keep the area without the texture, so that a rebuild does not give them the default texture. Undo and redo bring back that state too, also after another change.
    [TestMethod]
    public void UndoAndRedo_AreExactAfterTheTexturesWereTakenAway()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var texture = new LevelTexture(workspace.Level.Settings, "source.png");
        workspace.Level.Settings.Textures.Add(texture);

        TextureArea tile = FaceTextures.Tile with { Texture = texture };
        Sector sector = workspace.Room.Sectors[2, 2];
        sector.SetFaceTexture(SectorFace.Floor, tile);

        var viewModel = workspace.MakeWindow<TextureRemapWindowViewModel>();
        viewModel.SourceTexture = texture;
        viewModel.DestinationTexture = texture;
        viewModel.SourceStart = Vector2.Zero;
        viewModel.SourceEnd = new Vector2(64.0f, 64.0f);
        viewModel.DestinationStart = Vector2.Zero;
        viewModel.UntextureCompletely = true;
        viewModel.ApplyRemapCommand.Execute(null);

        TextureArea emptied = sector.GetFaceTexture(SectorFace.Floor);
        Assert.IsNull(emptied.Texture);

        workspace.Undo.Undo();
        Assert.AreEqual(tile, sector.GetFaceTexture(SectorFace.Floor));

        workspace.Undo.Redo();
        Assert.AreEqual(emptied, sector.GetFaceTexture(SectorFace.Floor), "redo");

        workspace.Undo.PushGeometryChanged(workspace.Room);
        sector.SetFaceTexture(SectorFace.Floor, tile);
        workspace.Undo.Undo();
        Assert.AreEqual(emptied, sector.GetFaceTexture(SectorFace.Floor), "undo of a texture that was painted after it");
    }

    [TestMethod]
    [DataRow(true, true, true)]
    [DataRow(false, true, true)]
    [DataRow(true, false, true)]
    [DataRow(false, false, false)]
    public void Undo_BringsTheFacesAndTheFramesBack(bool face, bool frame, bool step)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var settings = workspace.Level.Settings;
        var source = new LevelTexture(settings, "source.png");
        var destination = new LevelTexture(settings, "destination.png");
        var set = new AnimatedTextureSet { Name = "Water" };

        settings.Textures.AddRange([source, destination]);
        settings.AnimatedTextureSets.Add(set);

        if (face)
        {
            TextureArea tile = FaceTextures.Tile;

            tile.Texture = source;
            workspace.Room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, tile);
        }

        if (frame)
            set.Frames.Add(new AnimatedTextureFrame { Texture = source, TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(0.0f, 64.0f) });

        var viewModel = workspace.MakeWindow<TextureRemapWindowViewModel>();

        viewModel.SourceTexture = source;
        viewModel.DestinationTexture = destination;
        viewModel.SourceStart = Vector2.Zero;
        viewModel.SourceEnd = new Vector2(64.0f, 64.0f);
        viewModel.DestinationStart = Vector2.Zero;

        viewModel.ApplyRemapCommand.Execute(null);

        AssertTextures(destination);
        Assert.AreEqual(step, workspace.Undo.UndoPossible);

        if (!step)
            return;

        workspace.Undo.Undo();

        AssertTextures(source);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        AssertTextures(destination);

        void AssertTextures(LevelTexture expected)
        {
            if (face)
                Assert.AreSame(expected, workspace.Room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);

            if (frame)
                Assert.AreSame(expected, workspace.Level.Settings.AnimatedTextureSets.Single().Frames.Single().Texture);
        }
    }
}
