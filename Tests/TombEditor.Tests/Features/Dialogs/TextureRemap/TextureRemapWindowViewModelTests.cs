using System.Numerics;
using TestSupport;
using TombEditor.Features.Dialogs.TextureRemap;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Features.Dialogs.TextureRemap;

/// <summary>A texture remap is one undo step of the rooms and the animated texture sets.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TextureRemapWindowViewModelTests
{
    [TestMethod]
    [DataRow(true, true, true)]
    [DataRow(false, true, true)]
    [DataRow(true, false, true)]
    [DataRow(false, false, false)]
    public void Undo_BringsTheFacesAndTheFramesBack(bool face, bool frame, bool step)
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var settings = editor.Level.Settings;
        var source = new LevelTexture(settings, "source.png");
        var destination = new LevelTexture(settings, "destination.png");
        var set = new AnimatedTextureSet { Name = "Water" };

        settings.Textures.AddRange([source, destination]);
        settings.AnimatedTextureSets.Add(set);

        if (face)
        {
            TextureArea tile = FaceTextures.Tile;

            tile.Texture = source;
            editor.SelectedRoom.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, tile);
        }

        if (frame)
            set.Frames.Add(new AnimatedTextureFrame { Texture = source, TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(0.0f, 64.0f) });

        var viewModel = editor.MakeWindow<TextureRemapWindowViewModel>();

        viewModel.SourceTexture = source;
        viewModel.DestinationTexture = destination;
        viewModel.SourceStart = Vector2.Zero;
        viewModel.SourceEnd = new Vector2(64.0f, 64.0f);
        viewModel.DestinationStart = Vector2.Zero;

        viewModel.ApplyRemapCommand.Execute(null);

        AssertTextures(destination);
        Assert.AreEqual(step, editor.UndoManager.UndoPossible);

        if (!step)
            return;

        editor.UndoManager.Undo();

        AssertTextures(source);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        AssertTextures(destination);

        void AssertTextures(LevelTexture expected)
        {
            if (face)
                Assert.AreSame(expected, editor.SelectedRoom.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);

            if (frame)
                Assert.AreSame(expected, editor.Level.Settings.AnimatedTextureSets.Single().Frames.Single().Texture);
        }
    }
}
