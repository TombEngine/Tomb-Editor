using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The pictures of a wad that an extension reads, and the files that it gives them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadPictureEditsTests
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wad-pictures-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task APictureBecomesAFileOfItsOwn_AndGoesBackIntoTheWad()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        WadPicture[] pictures = await ReadAsync(scope);
        string file = Path.Combine(_folder, "Water.png");
        string before = WadTextDump.Dump(wad);
        byte[] saved = WadBytes.Save(wad);

        Assert.AreEqual(wad.MeshTexturesUnique.Count, pictures.Length);
        Assert.IsTrue(pictures.All(static picture => picture.File is null));

        // The checker is on faces and in an animated texture.
        ExtensionPicture picture = pictures.Single(static picture => picture.Picture is { Width: 32, Height: 32 }).Picture;

        await CreateModels(scope).ExportPictureAsync(picture, file);

        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("Own file", new SetPictureFile(picture, file));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(before, WadTextDump.Dump(wad), "The wad shows the same.");
        CollectionAssert.AreEqual(new[] { (picture, (string?)file) }, (await ReadAsync(scope)).Where(static picture => picture.File is not null).Select(static picture => (picture.Picture, picture.File)).ToArray());
        CollectionAssert.AreNotEqual(saved, WadBytes.Save(wad));
        UndoRedo.AssertExact(scope, before, saved);

        Assert.AreEqual(OutcomeKind.Unchanged, scope.CreateEdits("Painter").Apply("Own file", new SetPictureFile(picture, file)).Kind);

        outcome = scope.CreateEdits("Painter").Apply("Into the wad", new SetPictureFile(picture, null));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        CollectionAssert.AreEqual(saved, WadBytes.Save(wad), "Nothing is left of the file.");
        Assert.AreEqual(OutcomeKind.Unchanged, scope.CreateEdits("Painter").Apply("Into the wad", new SetPictureFile(picture, null)).Kind);
    }

    [TestMethod]
    public async Task TheWadShowsWhatTheFileHas_AsAfterTheNextLoad()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        ExtensionPicture picture = (await ReadAsync(scope)).Single(static picture => picture.Picture is { Width: 32, Height: 32 }).Picture;
        string file = Path.Combine(_folder, "New.png");
        string wadFile = Path.Combine(_folder, "Wad.wad2");
        string before = WadTextDump.Dump(wad);

        WadFixture.GradientTexture(64, 32, seed: 5).Image.SaveToFile(file);

        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("New picture", new SetPictureFile(picture, file));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

        WadPicture[] pictures = await ReadAsync(scope);

        Assert.IsFalse(pictures.Any(item => item.Picture.Equals(picture)));
        Assert.AreEqual((64, 32), pictures.Where(item => item.File == file).Select(static item => (item.Picture.Width, item.Picture.Height)).Single());

        Wad2Writer.SaveToFile(wad, wadFile);

        Wad2 loaded = Wad2Loader.LoadFromFile(wadFile, withSounds: true);

        Assert.AreEqual(WadTextDump.Dump(loaded), WadTextDump.Dump(wad));
        CollectionAssert.AreEquivalent(pictures.Select(static item => item.File).ToArray(), WadObjectReader.Read(loaded.MeshTexturesUnique).Select(static item => item.File).ToArray());
        UndoRedo.AssertExact(scope, before);
    }

    [TestMethod]
    [DataRow(1, 4000, DisplayName = "One picture on thousands of faces")]
    [DataRow(300, 65, DisplayName = "Hundreds of pictures")]
    public async Task ManyFacesOrPictures_GetOtherFilesQuickly(int pictureCount, int faceCount)
    {
        using ToolScope scope = Open();
        WadMesh mesh = scope.Wads.Destination.Statics.Values.First().Mesh;
        WadPolygon face = mesh.Polys[0];

        (face.Texture.TexCoord0, face.Texture.TexCoord1, face.Texture.TexCoord2, face.Texture.TexCoord3) = (new(0.0f, 0.0f), new(16.0f, 0.0f), new(16.0f, 16.0f), new(0.0f, 16.0f));

        for (int i = 0; i < pictureCount; i++)
        {
            face.Texture.Texture = CreatePicture(i);
            mesh.Polys.AddRange(Enumerable.Repeat(face, faceCount));
            CreatePicture(1000 + i).Image.SaveToFile(GetFile(i));
        }

        SetPictureFile[] changes = [.. (await ReadAsync(scope)).Where(static picture => picture.Picture.Width == 48).Select((picture, i) => new SetPictureFile(picture.Picture, GetFile(i)))];
        var time = Stopwatch.StartNew();

        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("New content", changes);

        Assert.AreEqual(pictureCount, changes.Length);
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.IsTrue(time.Elapsed < TimeSpan.FromSeconds(5), time.Elapsed.ToString());

        string GetFile(int number)
            => Path.Combine(_folder, number + ".png");

        static WadTexture CreatePicture(int number)
        {
            ImageC image = ImageC.CreateNew(48, 48);

            image.SetPixel(20, 20, new ColorC((byte)number, (byte)(number / 256), 9, 255));

            return new WadTexture(image);
        }
    }

    [TestMethod]
    [DataRow(true, 0)]
    [DataRow(true, 2)]
    [DataRow(false, 0)]
    public async Task AFileThatIsTooSmallForOneOfSeveralCopiesOfAPicture_IsRefused(bool isOnAFace, int large)
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        WadMesh mesh = wad.Statics.Values.First().Mesh;
        string file = Path.Combine(_folder, "small.png");

        WadFixture.GradientTexture(64, 64, seed: 5).Image.SaveToFile(file);

        // Equal pictures that are not the same object, as after several imports.
        for (int i = 0; i < 3; i++)
        {
            WadPolygon face = mesh.Polys[0];
            float end = isOnAFace && i == large ? 100.0f : 16.0f;

            face.Texture.Texture = WadFixture.GradientTexture(256, 256, seed: 77);
            (face.Texture.TexCoord0, face.Texture.TexCoord1, face.Texture.TexCoord2, face.Texture.TexCoord3) = (new(0.0f, 0.0f), new(end, 0.0f), new(end, end), new(0.0f, end));
            mesh.Polys.Add(face);
        }

        if (!isOnAFace)
        {
            var frame = new AnimatedTextureFrame { Texture = WadFixture.GradientTexture(256, 256, seed: 77), TexCoord1 = new(100.0f, 0.0f), TexCoord2 = new(100.0f, 100.0f), TexCoord3 = new(0.0f, 100.0f) };

            wad.AnimatedTextureSets.Add(new AnimatedTextureSet { Frames = [frame] });
        }

        ExtensionPicture picture = (await ReadAsync(scope)).Single(static picture => picture.Picture.Width == 256).Picture;

        Assert.AreEqual(OutcomeKind.Refused, scope.CreateEdits("Painter").Apply("Small", new SetPictureFile(picture, file)).Kind);
    }

    [TestMethod]
    [DataRow("b.png", "a.png", false, DisplayName = "They get the files of each other")]
    [DataRow("b.png", "a.png", true, DisplayName = "They get the files of each other, the second first")]
    [DataRow("b.png", "c.png", false, DisplayName = "One gets the file of the other, which gets a new one")]
    [DataRow("b.png", "c.png", true, DisplayName = "One gets a new file, and the other gets its old one")]
    public async Task TwoPicturesInOneEdit_GetTheirOwnFiles_InAnyOrder(string newFirst, string newSecond, bool isTurned)
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;

        foreach ((string file, int seed) in new[] { ("a.png", 5), ("b.png", 9), ("c.png", 13) })
            WadFixture.GradientTexture(64, 64, seed).Image.SaveToFile(Path.Combine(_folder, file));

        WadPicture[] pictures = await ReadAsync(scope);
        ExtensionPicture small = pictures.First(static picture => picture.Picture is { Width: 32, Height: 32 }).Picture;
        ExtensionPicture large = pictures.First(static picture => picture.Picture is { Width: 64, Height: 64 }).Picture;

        AssertDone(scope.CreateEdits("Painter").Apply("Files", new SetPictureFile(small, Path.Combine(_folder, "a.png")), new SetPictureFile(large, Path.Combine(_folder, "b.png"))));

        (string? File, int Count)[] faces = CountFaces(wad);
        string before = WadTextDump.Dump(wad);
        byte[] saved = WadBytes.Save(wad);

        pictures = await ReadAsync(scope);

        WadChange[] changes =
        [
            new SetPictureFile(pictures.Single(static picture => Path.GetFileName(picture.File) == "a.png").Picture, Path.Combine(_folder, newFirst)),
            new SetPictureFile(pictures.Single(static picture => Path.GetFileName(picture.File) == "b.png").Picture, Path.Combine(_folder, newSecond))
        ];

        AssertDone(scope.CreateEdits("Painter").Apply("Other files", isTurned ? [.. changes.Reverse()] : changes));

        // Each face shows what its picture got, and the other pictures stay.
        CollectionAssert.AreEquivalent(faces.Select(face => face with { File = face.File switch { "a.png" => newFirst, "b.png" => newSecond, var other => other } }).ToArray(), CountFaces(wad));
        Assert.AreEqual(pictures.Length, (await ReadAsync(scope)).Length);
        UndoRedo.AssertExact(scope, before, saved);

        static void AssertDone(WadEditOutcome outcome)
            => Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

        static (string? File, int Count)[] CountFaces(Wad2 wad)
            => [.. wad.MeshesUnique.SelectMany(static mesh => mesh.Polys).GroupBy(static polygon => Path.GetFileName((polygon.Texture.Texture as WadTexture)?.FilePath)).Select(static group => (group.Key, group.Count()))];
    }

    [TestMethod]
    public async Task WhatTheWadCannotShow_IsRefusedAndNothingIsDone()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        ExtensionPicture picture = (await ReadAsync(scope)).Single(static picture => picture.Picture is { Width: 64, Height: 64 }).Picture;
        byte[] saved = WadBytes.Save(wad);
        string small = Path.Combine(_folder, "Small.png");
        string large = Path.Combine(_folder, "Large.png");
        string broken = Path.Combine(_folder, "Broken.png");

        WadFixture.StripeTexture(8, 8).Image.SaveToFile(small);
        WadFixture.StripeTexture(2049, 8).Image.SaveToFile(large);
        File.WriteAllText(broken, "nothing");

        AssertRefused("The picture file " + broken + " could not be read.", new SetPictureFile(picture, broken));
        AssertRefused("The picture file " + Path.Combine(_folder, "No.png") + " could not be read.", new SetPictureFile(picture, Path.Combine(_folder, "No.png")));
        AssertRefused("The picture " + small + " is too large, or smaller than what the faces show of the present one.", new SetPictureFile(picture, small));
        AssertRefused("The picture " + large + " is too large, or smaller than what the faces show of the present one.", new SetPictureFile(picture, large));
        AssertRefused("The meshes and the animated textures of the wad do not show this picture.", new SetPictureFile(new ExtensionPicture(1, 1, [1, 2, 3, 4]), null));
        AssertRefused("The edit gives a picture two files.", new SetPictureFile(picture, null), new SetPictureFile(picture, null));
        AssertRefused("The picture file Small.png could not be read.", new SetPictureFile(picture, "Small.png"));

        await Assert.ThrowsExceptionAsync<ArgumentException>(() => CreateModels(scope).ExportPictureAsync(picture, Path.Combine(_folder, "Picture.jpg")));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => CreateModels(scope).ExportPictureAsync(picture, Path.Combine(_folder, "None", "Picture.png")));

        void AssertRefused(string reason, params WadChange[] changes)
        {
            WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("Refused", changes);

            Assert.AreEqual((OutcomeKind.Refused, reason), (outcome.Kind, outcome.Reason));
            CollectionAssert.AreEqual(saved, WadBytes.Save(wad));
        }
    }

    [TestMethod]
    public void TheNameOfAPageIsNoFile()
    {
        WadTexture texture = WadFixture.CheckerTexture(8, 8);
        ImageC image = texture.Image;

        Assert.IsNull(texture.FilePath);

        image.FileName = "old.wad_Page_0";
        Assert.IsNull(new WadTexture(image).FilePath);

        image.FileName = Path.Combine(_folder, "Page.png");
        Assert.AreEqual(image.FileName, new WadTexture(image).FilePath);
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static async Task<WadPicture[]> ReadAsync(ToolScope scope)
        => [.. (await ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices()).ReadPicturesAsync(WadPlace.Destination))!];

    private static WadModels CreateModels(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadModels>(scope.Services);
}
