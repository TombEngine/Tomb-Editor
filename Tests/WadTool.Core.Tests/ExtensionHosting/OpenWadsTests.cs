using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using WadTool.Documents;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// What the extensions learn about the open wads.
/// </summary>
[TestClass]
public sealed class OpenWadsTests
{
    [TestMethod]
    public async Task AWadIsReadAsItIsNow()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        using OpenWads wads = Create(services, dispatcher: null);
        Wad2 wad = CreateWad();
        WadSession session = workspace.Open(WadArea.Destination, wad);

        OpenWad before = (await wads.ReadAsync(WadPlace.Destination))!;

        wad.FileName = "Objects.wad2";
        wad.Statics.Clear();
        WadDocumentState.Of(session).NotifyChanged();

        OpenWad after = (await wads.ReadAsync(WadPlace.Destination))!;

        Assert.IsNull(before.FileName);
        Assert.AreEqual("TR4", before.Engine, "A wad for an engine that builds on TR4 has the slots of TR4.");
        Assert.IsFalse(before.HasUnsavedChanges);
        CollectionAssert.AreEqual(
            new[]
            {
                new WadObject { Slot = new WadSlot(WadObjectKind.Moveable, 0), Name = TrCatalog.GetMoveableName(TRVersion.Game.TR4, 0), MeshCount = 2, PolygonCount = 3, Lighting = WadLighting.Normals, AnimationCount = 1 },
                new WadObject { Slot = new WadSlot(WadObjectKind.Static, 5), Name = TrCatalog.GetStaticName(TRVersion.Game.TR4, 5), MeshCount = 1, Lighting = WadLighting.Normals },
                new WadObject { Slot = new WadSlot(WadObjectKind.SpriteSequence, 463), Name = TrCatalog.GetSpriteSequenceName(TRVersion.Game.TR4, 463), SpriteCount = 1 }
            },
            before.Objects.ToArray());
        Assert.AreEqual("Objects.wad2", after.FileName);
        Assert.IsTrue(after.HasUnsavedChanges);
        Assert.AreEqual(2, after.Objects.Count);
        Assert.IsNull(await wads.ReadAsync(WadPlace.Source));
        Assert.AreEqual((true, false, "Objects.wad2"), (wads.IsOpen(WadPlace.Destination), wads.IsOpen(WadPlace.Source), wads.GetFileName(WadPlace.Destination)));
        Assert.ThrowsException<ArgumentException>(() => wads.IsOpen(new WadPlace("shelf")));
        Assert.AreEqual(after.Revision, wads.GetRevision(WadPlace.Destination));
        Assert.IsTrue(after.Revision > before.Revision, "Who read the wad before the change can tell.");
    }

    [TestMethod]
    public async Task AnObjectTellsHowItAndItsMovementWereResized()
    {
        using ServiceProvider services = CoreServices.Create();
        using OpenWads wads = Create(services, dispatcher: null);
        Wad2 wad = CreateWad();
        services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, wad);

        Assert.AreEqual((Vector3.One, Vector3.One), await ReadAsync());

        wad.Moveables.Values[0].ScaleNote = new WadScaleNote { Factors = new Vector3(2), MovementFactors = new Vector3(1, 1, 3) };

        Assert.AreEqual((new Vector3(2), new Vector3(1, 1, 3)), await ReadAsync());

        async Task<(Vector3 Scale, Vector3 Movement)> ReadAsync()
        {
            WadObject moveable = (await wads.ReadAsync(WadPlace.Destination))!.Objects.First(static wadObject => wadObject.Slot == new WadSlot(WadObjectKind.Moveable, 0));

            return (moveable.Scale, moveable.MovementScale);
        }
    }

    [TestMethod]
    public async Task WhatALoadLostIsTold()
    {
        using ServiceProvider services = CoreServices.Create();
        using OpenWads wads = Create(services, dispatcher: null);
        Wad2 wad = CreateWad();
        services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, wad);

        Assert.AreEqual(0, (await wads.ReadAsync(WadPlace.Destination))!.LoadProblems.Count);

        wad.HasUnknownData = true;
        wad.HasDamagedData = true;
        wad.LoadNotes.Add(new WadLoadNote(WadLoadNoteKind.CommandsLeftOut, "Commands") { Id = new WadStaticId(5), Animation = 3 });
        wad.LoadNotes.Add(new WadLoadNote(WadLoadNoteKind.MissingPicture, "Picture") { File = "Wall.png" });

        OpenWad read = (await wads.ReadAsync(WadPlace.Destination))!;

        Assert.IsTrue(read.HasLostData);
        CollectionAssert.AreEqual(new[] { "NewerVersion", "Damaged", "CommandsLeftOut", "MissingPicture" }, read.LoadProblems.Select(static problem => problem.Kind).ToArray());
        Assert.AreEqual(new WadLoadProblem("CommandsLeftOut", "Commands") { Slot = new WadSlot(WadObjectKind.Static, 5), Animation = 3 }, read.LoadProblems[2]);
        Assert.AreEqual(new WadLoadProblem("MissingPicture", "Picture") { File = "Wall.png" }, read.LoadProblems[3]);
    }

    [TestMethod]
    public async Task AModelIsReadAsItIsNow()
    {
        using ServiceProvider services = CoreServices.Create();
        using OpenWads wads = Create(services, dispatcher: null);
        Wad2 wad = CreateWad();
        services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, wad);

        Task<WadModel?> read = wads.ReadModelAsync(WadPlace.Destination, new WadSlot(WadObjectKind.Moveable, 0));
        wad.Moveables.Values[0].Bones.Clear();
        WadModel model = (await read)!;

        Assert.AreEqual((TrCatalog.GetMoveableName(TRVersion.Game.TR4, 0), 2, 3), (model.Name, model.Parts.Count, model.Parts.Sum(static part => part.Mesh.Faces.Count)));
        Assert.IsNull(await wads.ReadModelAsync(WadPlace.Destination, new WadSlot(WadObjectKind.Moveable, 1)));
        Assert.IsNull(await wads.ReadModelAsync(WadPlace.Source, new WadSlot(WadObjectKind.Moveable, 0)));
    }

    [TestMethod]
    public async Task TheValuesOfAnObjectAreCopies()
    {
        using ServiceProvider services = CoreServices.Create();
        using OpenWads wads = Create(services, dispatcher: null);
        Wad2 wad = CreateWad();
        services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, wad);

        var moveable = new WadSlot(WadObjectKind.Moveable, 0);
        Task<IReadOnlyList<SkeletonBone>?> bones = wads.ReadSkeletonAsync(WadPlace.Destination, moveable);
        Task<IReadOnlyList<MoveableAnimation>?> animations = wads.ReadAnimationsAsync(WadPlace.Destination, moveable);
        Task<StaticValues?> values = wads.ReadStaticAsync(WadPlace.Destination, new WadSlot(WadObjectKind.Static, 5));
        Task<IReadOnlyList<SpriteImage>?> sprites = wads.ReadSpritesAsync(WadPlace.Destination, new WadSlot(WadObjectKind.SpriteSequence, 463));

        wad.Moveables.Values[0].Bones.Clear();
        wad.Moveables.Values[0].Animations.Clear();
        wad.Statics.Clear();
        wad.SpriteSequences.Clear();

        CollectionAssert.AreEqual(new int?[] { 0, 1 }, (await bones)!.Select(static bone => bone.Origin).ToArray());
        Assert.AreEqual(1, (await animations)!.Count);
        Assert.IsNotNull(await values);
        Assert.AreEqual(1, (await sprites)!.Count);
        Assert.AreEqual(0, (await wads.ReadSkeletonAsync(WadPlace.Destination, moveable))!.Count);
        Assert.IsNull(await wads.ReadStaticAsync(WadPlace.Destination, new WadSlot(WadObjectKind.Static, 5)));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => wads.ReadAnimationsAsync(new WadPlace("shelf"), moveable));
    }

    [TestMethod]
    public void ANoticeComesWhenTheWorkIsDone_AndTellsEachThingOnce()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        var dispatcher = new QueueingDispatcher();
        using OpenWads wads = Create(services, dispatcher);
        List<string> heard = Listen(wads);

        workspace.Open(WadArea.Source, new Wad2());
        WadSession session = workspace.Open(WadArea.Destination, new Wad2());
        WadDocumentState.Of(session).MarkSaved();
        Assert.AreEqual(0, heard.Count);
        dispatcher.RunPosted();
        AssertHeard("Opened source, Opened destination");

        WadDocumentState.Of(session).NotifyChanged();
        WadDocumentState.Of(session).NotifyChanged();
        dispatcher.RunPosted();
        AssertHeard("Changed destination");

        WadDocumentState.Of(session).MarkSaved();
        dispatcher.RunPosted();
        AssertHeard("");

        WadDocumentState.Of(session).NotifySaved();
        workspace.Close(WadArea.Source);
        dispatcher.RunPosted();
        AssertHeard("Closed source, Saved destination");

        void AssertHeard(string expected)
        {
            Assert.AreEqual(expected, string.Join(", ", heard));
            heard.Clear();
        }
    }

    [TestMethod]
    public void AHandlerThatFailsOrChangesTheWad_KeepsNoNoticeFromTheOthers()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        var dispatcher = new QueueingDispatcher();
        using OpenWads wads = Create(services, dispatcher);

        wads.Opened += static _ => throw new InvalidOperationException("No disk.");
        wads.Opened += _ =>
        {
            WadDocumentState.Of(workspace.Destination!).NotifyChanged();

            return Task.CompletedTask;
        };
        List<string> heard = Listen(wads);

        workspace.Open(WadArea.Destination, new Wad2());
        dispatcher.RunPosted();
        Assert.AreEqual("Opened destination", string.Join(", ", heard));

        dispatcher.RunPosted();
        Assert.AreEqual("Opened destination, Changed destination", string.Join(", ", heard));
    }

    [TestMethod]
    public async Task TheProblemsOfTheObjects_AreTold()
    {
        CatalogSetup.EnsureLoaded();

        using ServiceProvider services = CoreServices.Create();
        using OpenWads wads = Create(services, dispatcher: null);

        Assert.IsNull(await wads.FindProblemsAsync(WadPlace.Destination));

        Wad2 wad = CreateWad();
        WadAnimation animation = wad.Moveables[WadMoveableId.Lara].Animations[0];

        animation.KeyFrames.Add(new WadKeyFrame());
        animation.NextAnimation = 9;
        animation.StateChanges.Add(new WadStateChange { StateId = 1 });
        animation.StateChanges.Add(new WadStateChange { StateId = 2, Dispatches = { new WadAnimDispatch(0, 0, 0, 0), new WadAnimDispatch(0, 0, 4, 0) } });
        services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, wad);

        IReadOnlyList<ObjectProblem> problems = (await wads.FindProblemsAsync(WadPlace.Destination))!;
        ObjectProblem change = problems.Single(static problem => problem.Kind == "StateChangeNextAnimationMissing");
        ObjectProblem frames = problems.Single(static problem => problem.Kind == "KeyFrameBoneCount");
        IReadOnlyList<MoveableAnimation> animations = (await wads.ReadAnimationsAsync(WadPlace.Destination, change.Slot))!;

        Assert.AreEqual((new WadSlot(WadObjectKind.Moveable, 0), true, 0), (change.Slot, change.IsError, change.Animation));
        Assert.AreEqual(4, animations[0].StateChanges[change.StateChange!.Value].NextAnimation, "The number is the one of the list that is read.");
        CollectionAssert.AreEqual(new[] { 0 }, frames.KeyFrames.ToArray());
        Assert.IsTrue(problems.Any(static problem => problem.Kind == "NextAnimationMissing"));
        Assert.AreEqual(0, (await wads.FindProblemsAsync(WadPlace.Destination, [new WadSlot(WadObjectKind.SpriteSequence, 463), new WadSlot(WadObjectKind.Static, 99)]))!.Count);
    }

    private static OpenWads Create(IServiceProvider services, IUiDispatcher? dispatcher)
        => new(services.GetRequiredService<IWadWorkspace>(), services.GetRequiredService<IMessenger>(), new ExtensionNotices(new NoMessages(), dispatcher), dispatcher);

    private static Wad2 CreateWad()
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TRNG };
        var moveable = new WadMoveable(WadMoveableId.Lara);
        var mesh = new WadMesh { VertexPositions = [System.Numerics.Vector3.Zero] };
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(463));

        mesh.Polys.AddRange([new WadPolygon(), new WadPolygon(), new WadPolygon()]);
        moveable.Bones.Add(new WadBone { Name = "Hips", Mesh = mesh });
        moveable.Bones.Add(new WadBone { Name = "Leg", Mesh = new WadMesh() });
        moveable.Animations.Add(new WadAnimation());
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.CreateNew(2, 2)) });

        wad.Moveables.Add(moveable.Id, moveable);
        wad.Statics.Add(new WadStaticId(5), new WadStatic(new WadStaticId(5)));
        wad.SpriteSequences.Add(sequence.Id, sequence);

        return wad;
    }

    private static List<string> Listen(OpenWads wads)
    {
        List<string> heard = [];

        wads.Opened += notice => Hear("Opened", notice);
        wads.Closed += notice => Hear("Closed", notice);
        wads.Changed += notice => Hear("Changed", notice);
        wads.Saved += notice => Hear("Saved", notice);

        return heard;

        Task Hear(string what, WadNotice notice)
        {
            heard.Add($"{what} {notice.Place.Id}");
            Assert.AreEqual(wads.GetRevision(notice.Place), notice.Revision);

            return Task.CompletedTask;
        }
    }

    private sealed class NoMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
