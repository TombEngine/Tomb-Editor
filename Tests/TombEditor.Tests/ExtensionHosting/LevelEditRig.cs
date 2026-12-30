using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Tests.Characterization.EngineAnswers;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An open level with two rooms and one object of several kinds, and what an extension gets to change it.
/// </summary>
internal sealed class LevelEditRig : IDisposable
{
    public const uint WolfSlot = 35;
    public const uint BearSlot = 36;
    public const uint TreeSlot = 3;
    public const uint BushSlot = 4;

    private readonly ServiceProvider _services;
    private (Level Level, LevelComparison Content)? _lastRead;

    public LevelEditRig(TRVersion.Game version = TRVersion.Game.TR4)
    {
        Level level = Level.CreateSimpleLevel(version);

        foreach (uint slot in new[] { WolfSlot, BearSlot })
            level.Settings.AddMoveable(slot, WadMeshLightingType.VertexColors);

        foreach (uint slot in new[] { TreeSlot, BushSlot })
            level.Settings.AddStatic(slot, WadMeshLightingType.VertexColors);

        Hall = level.Rooms[0];
        Attic = level.Rooms[1] = new Room(level, 8, 10, Vector3.One, "Attic") { Position = new VectorInt3(20, 512, 7) };

        Place(level, Wolf, 1024);
        Place(level, Tree, 2048);
        Place(level, Lamp, 3072);
        Place(level, Camera, 4096);
        Place(level, Memo, 5120);
        Place(level, Sound, 6144);
        Hall.AddObject(level, new TriggerInstance(new RectangleInt2(1, 1, 2, 2)) { TargetType = TriggerTargetType.Object, Target = Wolf });

        (_services, Workspace) = Open(level);
    }

    /// <summary>Opens a level of the test, which has two rooms.</summary>
    public LevelEditRig(Level level)
    {
        (Hall, Attic) = (level.Rooms[0], level.Rooms[1]);
        (_services, Workspace) = Open(level);
    }

    private (ServiceProvider Services, Workspace Workspace) Open(Level level)
    {
        ServiceProvider services = new ServiceCollection().AddSingleton(TestSettings.Quiet()).AddSingleton<IUserActivity>(User).AddSingleton<IMessageService>(Messages)
            .AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish())).AddLocatedDialogServices().AddTombEditorState().BuildServiceProvider();
        var workspace = new Workspace(services, level);

        workspace.Document.MarkSaved();

        return (services, workspace);
    }

    public Workspace Workspace { get; }

    public Level Level => Workspace.Level;

    public Room Hall { get; }

    public Room Attic { get; }

    public MoveableInstance Wolf { get; } = new() { WadObjectId = new WadMoveableId(WolfSlot), LuaName = "wolf" };

    public StaticInstance Tree { get; } = new() { WadObjectId = new WadStaticId(TreeSlot), LuaName = "tree" };

    public LightInstance Lamp { get; } = new(LightType.Spot);

    public CameraInstance Camera { get; } = new();

    public MemoInstance Memo { get; } = new();

    public SoundSourceInstance Sound { get; } = new();

    public BusyUser User { get; } = new();

    public AskedUser Messages { get; } = new();

    /// <summary>Gets or sets whether each <see cref="Save"/> checks that the editor names to an extension all that changed since the one before, by work of any kind.</summary>
    public bool ChecksChanges { get; set; }

    public ILevelEdits Edits => _services.GetForExtension<ILevelEdits>();

    public IOpenLevel Extension => _services.GetRequiredService<IOpenLevel>();

    public ServiceProvider Services => _services;

    public ObjectId IdOf(ObjectInstance instance)
        => _services.GetRequiredService<LevelIds>().GetId(instance);

    public RoomId IdOf(Room room)
        => _services.GetRequiredService<LevelIds>().GetId(room);

    /// <summary>Applies an edit, which ends at once on the thread of the test.</summary>
    public LevelEditOutcome Apply(params LevelChange[] changes)
        => Apply(new LevelEdit("Tidy up", changes));

    /// <summary>Applies an edit, which ends at once on the thread of the test. A trial of it before says the same and changes nothing.</summary>
    public LevelEditOutcome Apply(LevelEdit edit)
    {
        string before = Save();
        var undoBefore = Workspace.Undo.Bridge.NewestUndoStep;
        LevelEditOutcome trial = Edits.CheckAsync(edit).Result;

        Assert.AreEqual(before, Save(), "A trial changed the level.");
        Assert.AreSame(undoBefore, Workspace.Undo.Bridge.NewestUndoStep);
        Assert.AreEqual(Extension.Revision, trial.Revision);

        LevelComparison content = LevelComparison.Read(this);
        Task<LevelEditOutcome> task = Edits.ApplyAsync(edit);

        Assert.IsTrue(task.IsCompletedSuccessfully);
        content.AssertNamed(this);

        // An edit that fails while it is made has passed its checks.
        if (task.Result.Refusal != RefusalKind.Failed)
            Assert.AreEqual((task.Result.Kind, task.Result.Refusal, task.Result.Reason, task.Result.RefusedChange), (trial.Kind, trial.Refusal, trial.Reason, trial.RefusedChange), "The trial.");

        return task.Result;
    }

    /// <summary>Gets what a save of the level would write.</summary>
    public string Save()
    {
        if (ChecksChanges)
        {
            if (_lastRead is { } last && last.Level == Level)
                last.Content.AssertNamed(this);

            _lastRead = (Level, LevelComparison.Read(this));
        }

        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, Level);

        return Convert.ToHexString(stream.ToArray());
    }

    public void Dispose()
    {
        Workspace.Dispose();
        _services.Dispose();
    }

    private void Place(Level level, PositionBasedObjectInstance instance, float x)
    {
        instance.Position = new Vector3(x, 256, 2560);
        Hall.AddObject(level, instance);
    }

    /// <summary>A user whose work the test names.</summary>
    internal sealed class BusyUser : IUserActivity
    {
        public bool IsWindowOpen { get; set; }

        public bool IsDragging { get; set; }

        public bool IsDraggingWithLeftButton { get; set; }
    }

    /// <summary>
    /// Says yes to every question, unless a test has another answer.
    /// </summary>
    internal sealed class AskedUser : IMessageService
    {
        public List<string> Questions { get; } = [];

        public Func<bool> Answer { get; set; } = static () => true;

        public void ShowInformation(string message, string caption = "Information")
            => Assert.Fail(message);

        public void ShowError(string message, string caption = "Error")
            => Assert.Fail(message);

        public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false)
        {
            Questions.Add(message);

            return Answer();
        }

        public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue, T? cancelValue = null, T? defaultValue = null, bool isRisky = false)
            where T : struct
            => ShowConfirmation(message, caption) ? yesValue : noValue;
    }
}
