#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>
/// Gives the command host the commands that work on wads, objects, meshes, textures and animations by id, without a dialog: what an agent needs to build a wad from the files of the user.
/// </summary>
/// <remarks>
/// <para>
/// Every command here is an Action or a Query: it never opens a window or a message, never reads what the user has selected, and names every object by kind and slot (and an animation or a
/// texture by its index, with the fingerprint of the list that gave the index). A change answers with the state after it, so the caller needs no second read.
/// </para>
/// <para>
/// A change of the destination wad is one step of its undo history, named by the title of the command (see <see cref="WadToolUndoContributor"/>). Opening or creating a destination replaces
/// the wad of the user and ends its history, as New and Open of the window do; those commands refuse while the destination has unsaved changes, unless the caller says to drop them. The
/// commands that write files (<c>wad.save</c>, <c>mesh.export</c> and <c>texture.export</c>) refuse to replace a file unless the caller says so.
/// </para>
/// <para>
/// No command has a key: they need arguments. The menus run the commands of <see cref="WadToolCommandContributor"/>, which ask the user.
/// </para>
/// </remarks>
public sealed class WadContentCommandContributor : ICommandContributor
{
    private readonly IWadWorkspace _workspace;
    private readonly WadFileService _files;
    private readonly WadContentService _content;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly ILocalizationService _text;

    /// <summary>Initializes a new instance of the <see cref="WadContentCommandContributor"/> class.</summary>
    /// <param name="workspace">The open wads, which the answers describe.</param>
    /// <param name="files">Creates, opens and saves the wads.</param>
    /// <param name="content">Changes the objects of the destination wad and exports their meshes and textures.</param>
    /// <param name="referenceLevel">The reference level, whose sound catalogs the sounds of the animations are looked up in.</param>
    /// <param name="text">The texts of the titles, categories and descriptions.</param>
    public WadContentCommandContributor(IWadWorkspace workspace, WadFileService files, WadContentService content, IReferenceLevelService referenceLevel, ILocalizationService text)
    {
        _workspace = workspace;
        _files = files;
        _content = content;
        _referenceLevel = referenceLevel;
        _text = text;
    }

    /// <inheritdoc />
    public string Contributor => "wadtool.content";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        // The reads.
        yield return Query<ObjectArguments, ObjectDetails>(WadToolCommandIds.ObjectGet, "ObjectGet", "CategoryWad", GetObject);
        yield return Query<ObjectArguments, TextureList>(WadToolCommandIds.TexturesList, "TexturesList", "CategoryMesh", ListTextures);
        yield return Query<ObjectArguments, AnimationList>(WadToolCommandIds.AnimationsList, "AnimationsList", "CategoryAnimation", ListAnimations);
        yield return Query<AnimationSourceArgument, AnimationDetails>(WadToolCommandIds.AnimationGet, "AnimationGet", "CategoryAnimation", GetAnimation);
        yield return Query<ObjectArguments, SpriteList>(WadToolCommandIds.SpritesList, "SpritesList", "CategoryObject", ListSprites);
        yield return Query<ValidateWadArguments, WadValidationResult>(WadToolCommandIds.WadValidate, "WadValidate", "CategoryWad", ValidateWad);

        // The wads.
        yield return Action<NewWadArguments, WadFileResult>(WadToolCommandIds.WadNew, "WadNew", "CategoryFile", NewWad);
        yield return Action<OpenWadFileArguments, WadFileResult>(WadToolCommandIds.WadOpen, "WadOpen", "CategoryFile", OpenWad);
        yield return Action<SaveWadArguments, WadFileResult>(WadToolCommandIds.WadSave, "WadSave", "CategoryFile", SaveWad);

        // The objects.
        yield return Action<CreateObjectArguments, ObjectDetails>(WadToolCommandIds.ObjectCreate, "ObjectCreate", "CategoryObject", CreateObject);
        yield return Action<CopyObjectsArguments, CopyObjectsResult>(WadToolCommandIds.ObjectCopy, "ObjectCopy", "CategoryObject", CopyObjects);
        yield return Action<SetLuaPropertiesArguments, ObjectDetails>(WadToolCommandIds.ObjectSetLuaProperties, "ObjectSetLuaProperties", "CategoryObject", SetLuaProperties);
        yield return Action<ImportStaticArguments, ObjectDetails>(WadToolCommandIds.StaticImport, "StaticImport", "CategoryObject", ImportStatic);
        yield return Action<SetStaticPropertiesArguments, ObjectDetails>(WadToolCommandIds.StaticSetProperties, "StaticSetProperties", "CategoryObject", SetStaticProperties);

        // The meshes and the textures.
        yield return Action<ImportMeshArguments, ObjectDetails>(WadToolCommandIds.MeshImport, "MeshImport", "CategoryMesh", ImportMesh);
        yield return Action<ExportMeshArguments, FileWriteResult>(WadToolCommandIds.MeshExport, "MeshExport", "CategoryMesh", ExportMesh);
        yield return Action<ReplaceTextureArguments, TextureList>(WadToolCommandIds.TextureReplace, "TextureReplace", "CategoryMesh", ReplaceTexture);
        yield return Action<ExportTextureArguments, FileWriteResult>(WadToolCommandIds.TextureExport, "TextureExport", "CategoryMesh", ExportTexture);

        // The sprites.
        yield return Action<AddSpritesArguments, SpriteList>(WadToolCommandIds.SpriteAdd, "SpriteAdd", "CategoryObject", AddSprites);
        yield return Action<ReplaceSpriteArguments, SpriteList>(WadToolCommandIds.SpriteReplace, "SpriteReplace", "CategoryObject", ReplaceSprite);
        yield return Action<RemoveSpritesArguments, SpriteList>(WadToolCommandIds.SpriteRemove, "SpriteRemove", "CategoryObject", RemoveSprites);
        yield return Action<AlignSpritesArguments, SpriteList>(WadToolCommandIds.SpriteAlign, "SpriteAlign", "CategoryObject", AlignSprites);

        // The animations.
        yield return Action<AddAnimationArguments, AnimationEditResult>(WadToolCommandIds.AnimationAdd, "AnimationAdd", "CategoryAnimation", AddAnimation);
        yield return Action<DeleteAnimationArguments, DeleteAnimationResult>(WadToolCommandIds.AnimationDelete, "AnimationDelete", "CategoryAnimation", DeleteAnimation);
        yield return Action<SetAnimationPropertiesArguments, AnimationEditResult>(
            WadToolCommandIds.AnimationSetProperties,
            "AnimationSetProperties",
            "CategoryAnimation",
            SetAnimationProperties);
        yield return Action<SetStateChangesArguments, AnimationDetails>(WadToolCommandIds.AnimationSetStateChanges, "AnimationSetStateChanges", "CategoryAnimation", SetStateChanges);
        yield return Action<SetAnimCommandsArguments, AnimationDetails>(WadToolCommandIds.AnimationSetCommands, "AnimationSetCommands", "CategoryAnimation", SetAnimCommands);

        // The animations from files.
        yield return Query<ListAnimationFileArguments, AnimationFileList>(WadToolCommandIds.AnimationFileList, "AnimationFileList", "CategoryAnimation", ListAnimationFile);
        yield return Action<ImportAnimationArguments, ImportAnimationResult>(WadToolCommandIds.AnimationImport, "AnimationImport", "CategoryAnimation", ImportAnimation);
    }

    private ObjectDetails GetObject(ObjectArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);

        return WadAnswers.Describe(_content.RequireWad(area), area, _content.RequireObject(area, WadAnswers.ToId(arguments.Id)));
    }

    private TextureList ListTextures(ObjectArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);

        return WadAnswers.DescribeTextures(area, _content.RequireObject(area, WadAnswers.ToId(arguments.Id)));
    }

    private AnimationList ListAnimations(ObjectArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);

        return WadAnswers.DescribeAnimations(_content.RequireWad(area), area, _content.RequireMoveable(area, WadAnswers.ToId(arguments.Id)));
    }

    private AnimationDetails GetAnimation(AnimationSourceArgument arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);

        return DescribeAnimationDetails(area, WadAnswers.ToId(arguments.Id), arguments.Index);
    }

    private SpriteList ListSprites(ObjectArguments arguments)
        => DescribeSprites(WadAnswers.ParseArea(arguments.Area), WadAnswers.ToId(arguments.Id));

    private WadValidationResult ValidateWad(ValidateWadArguments arguments)
    {
        if (arguments.Offset < 0)
            throw new ArgumentException("The offset must not be negative, not " + arguments.Offset + ".");

        if (arguments.Limit is < 1 or > WadValidationAnswers.MaxLimit)
            throw new ArgumentException("The limit is from 1 to " + WadValidationAnswers.MaxLimit + ", not " + arguments.Limit + ".");

        var area = WadAnswers.ParseArea(arguments.Area);
        var wad = _content.RequireWad(area);
        IWadObjectId[]? ids = arguments.Ids is null ? null : [.. arguments.Ids.Select(id => _content.RequireObject(area, WadAnswers.ToId(id, "ids")).Id).Distinct()];
        var problems = WadValidator.Validate(wad, ids);
        int objects = ids?.Length ?? wad.Moveables.Count + wad.Statics.Count + wad.SpriteSequences.Count;
        int shown = Math.Min(arguments.Limit, Math.Max(0, problems.Count - arguments.Offset));

        return new WadValidationResult(
            WadAnswers.NameOf(area),
            wad.GameVersion.ToString(),
            objects,
            problems.Count(static problem => problem.Severity == WadProblemSeverity.Error),
            problems.Count(static problem => problem.Severity == WadProblemSeverity.Warning),
            problems.Count,
            arguments.Offset,
            Math.Max(0, problems.Count - arguments.Offset - shown),
            WadValidationAnswers.Fingerprint(problems),
            [.. problems.Skip(arguments.Offset).Take(arguments.Limit).Select(problem => DescribeProblem(wad, problem))]);
    }

    private static WadProblemInfo DescribeProblem(Wad2 wad, WadProblem problem)
        => new(
            problem.Severity,
            problem.Kind,
            WadObjectIdArgument.From(problem.Object),
            problem.Object.ToString(wad.GameVersion),
            problem.Message,
            problem.Animation,
            problem.StateChange,
            problem.Command,
            problem.Bone,
            problem.Sprite,
            problem.KeyFrames,
            problem.Faces);

    private SpriteList AddSprites(AddSpritesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        var alignment = SpriteAlignment.From(arguments.Horizontal, arguments.Vertical, arguments.Scale, SpriteAlignment.New);

        _content.AddSprites(id, [.. WadAnswers.Required(arguments.Paths, "paths")], alignment, arguments.Fingerprint);

        return DescribeSprites(WadArea.Destination, id);
    }

    private SpriteList ReplaceSprite(ReplaceSpriteArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        var alignment = SpriteAlignment.From(arguments.Horizontal, arguments.Vertical, arguments.Scale, SpriteAlignment.New);

        _content.ReplaceSprite(id, arguments.Index, arguments.Path, alignment, arguments.Fingerprint);

        return DescribeSprites(WadArea.Destination, id);
    }

    private SpriteList RemoveSprites(RemoveSpritesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        _ = _content.RemoveSprites(id, [.. WadAnswers.Required(arguments.Indices, "indices")], arguments.Fingerprint);

        return DescribeSprites(WadArea.Destination, id);
    }

    private SpriteList AlignSprites(AlignSpritesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        // The choices that the sprite editor starts with stand for a side that is not given; the scale has no such choice, since the editor and a new sprite differ.
        var alignment = SpriteAlignment.From(arguments.Horizontal, arguments.Vertical, arguments.Scale, SpriteAlignment.New);

        _ = _content.AlignSprites(id, [.. WadAnswers.Required(arguments.Indices, "indices")], alignment, arguments.Fingerprint);

        return DescribeSprites(WadArea.Destination, id);
    }

    private WadFileResult NewWad(NewWadArguments arguments)
    {
        var version = CommandNames.Parse(WadAnswers.Required(arguments.GameVersion, "gameVersion"), TRVersion.NativeVersions, static value => value.ToString(), "game version");

        _files.CreateNew(version, arguments.DiscardUnsavedChanges);

        return new WadFileResult(Summarize(WadArea.Destination), []);
    }

    private WadFileResult OpenWad(OpenWadFileArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);
        var warnings = _files.Open(arguments.Path, area, arguments.DiscardUnsavedChanges);

        return new WadFileResult(Summarize(area), warnings);
    }

    private WadFileResult SaveWad(SaveWadArguments arguments)
    {
        _ = _files.Save(arguments.Path, arguments.Overwrite, arguments.ReplaceChangedFile);

        return new WadFileResult(Summarize(WadArea.Destination), []);
    }

    private ObjectDetails CreateObject(CreateObjectArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        _content.CreateObject(id);

        return DescribeDestination(id);
    }

    private CopyObjectsResult CopyObjects(CopyObjectsArguments arguments)
    {
        var from = WadAnswers.ParseArea(string.IsNullOrWhiteSpace(arguments.From) ? WadAnswers.Source : arguments.From);
        var requests = WadAnswers.Required(arguments.Objects, "objects")
            .Select(static item => new CopyRequest(WadAnswers.ToId(WadAnswers.Required(item, "objects").Id), item.To?.ToId()))
            .ToList();

        var plan = _content.Copy(from, requests, arguments.Replace, arguments.UseReferenceLara, out bool consolidated);
        var destination = _content.RequireWad(WadArea.Destination);

        return new CopyObjectsResult(
            [.. plan.Items.Select(item => new CopiedObject(WadObjectIdArgument.From(item.From), Summarize(destination, item.To)))],
            [.. plan.Replaced.Select(id => Summarize(destination, id))],
            consolidated,
            CopyWarnings(plan, arguments.UseReferenceLara));
    }

    private static IReadOnlyList<string> CopyWarnings(CopyPlan plan, bool useReferenceLara)
    {
        // The window warns about the same Lara when the reference wad has none to replace her with.
        if (plan.ReferenceWad is not { } referenceWad || useReferenceLara || !plan.Items.Any(static item => item.From.Equals(WadMoveableId.Lara)))
            return [];

        string reason = referenceWad.Moveables.ContainsKey(WadMoveableId.Lara)
            ? "Run the copy again with useReferenceLara to take the Lara of the reference wad instead."
            : "The reference wad of TombEngine has no Lara to replace her with.";

        return ["Lara of the older game was copied with her own meshes and animations; TombEngine cannot use her without changes. " + reason];
    }

    private ObjectDetails SetLuaProperties(SetLuaPropertiesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var values = WadAnswers.Required(arguments.Values, "values")
            .Select(static value => WadAnswers.Required(value, "values"))
            .Select(static value => new KeyValuePair<string, string?>(WadAnswers.Required(value.Name, "name"), value.Value))
            .ToList();

        _ = _content.SetLuaProperties(id, values, arguments.ClearOthers);

        return DescribeDestination(id);
    }

    private ObjectDetails ImportStatic(ImportStaticArguments arguments)
        => DescribeDestination(_content.ImportStatic(arguments.Path, arguments.Slot, arguments.Preset, arguments.Scale)) with { MirroredAxes = _content.GetMirroredAxes(arguments.Preset) };

    private ObjectDetails SetStaticProperties(SetStaticPropertiesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var changes = new StaticChanges(
            WadAnswers.ToBox(arguments.VisibilityBox),
            WadAnswers.ToBox(arguments.CollisionBox),
            arguments.FitVisibilityBoxToMesh,
            arguments.FitCollisionBoxToMesh,
            arguments.AmbientLight,
            arguments.Shatter,
            arguments.ShatterSoundId);

        _ = _content.SetStaticProperties(id, changes);

        return DescribeDestination(id);
    }

    private ObjectDetails ImportMesh(ImportMeshArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        string? warning = _content.ImportMesh(id, arguments.Bone, arguments.Path, arguments.Preset, arguments.FitBoxes, arguments.Scale);
        ObjectDetails details = DescribeDestination(id) with { MirroredAxes = _content.GetMirroredAxes(arguments.Preset) };

        return warning is null ? details : details with { Warning = details.Warning is null ? warning : details.Warning + " " + warning };
    }

    private FileWriteResult ExportMesh(ExportMeshArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);

        return new FileWriteResult(_content.ExportMesh(area, WadAnswers.ToId(arguments.Id), arguments.Bone, arguments.Path, arguments.Preset, arguments.Overwrite));
    }

    private TextureList ReplaceTexture(ReplaceTextureArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        _ = _content.ReplaceTexture(id, arguments.Index, arguments.Fingerprint, arguments.Path, arguments.External);

        return WadAnswers.DescribeTextures(WadArea.Destination, _content.RequireObject(WadArea.Destination, id));
    }

    private FileWriteResult ExportTexture(ExportTextureArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);

        return new FileWriteResult(_content.ExportTexture(area, WadAnswers.ToId(arguments.Id), arguments.Index, arguments.Fingerprint, arguments.Path, arguments.Overwrite));
    }

    private AnimationEditResult AddAnimation(AddAnimationArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        (WadArea, IWadObjectId, int)? copyFrom = arguments.CopyFrom is { } source
            ? (WadAnswers.ParseArea(source.Area), WadAnswers.ToId(source.Id, "copyFrom.id"), source.Index)
            : null;

        int index = _content.AddAnimation(id, arguments.Name, copyFrom, arguments.Fingerprint);

        return DescribeAnimationEdit(id, index);
    }

    private DeleteAnimationResult DeleteAnimation(DeleteAnimationArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var orphaned = _content.DeleteAnimation(id, arguments.Index, arguments.Fingerprint);
        var moveable = _content.RequireMoveable(WadArea.Destination, id);

        return new DeleteAnimationResult(WadAnimationEdits.Fingerprint(moveable), moveable.Animations.Count, orphaned);
    }

    private AnimationEditResult SetAnimationProperties(SetAnimationPropertiesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var changes = new AnimationChanges(
            arguments.Name,
            arguments.FrameRate,
            arguments.EndFrame,
            arguments.StateId,
            arguments.NextAnimation,
            arguments.NextFrame,
            arguments.StartVelocity,
            arguments.EndVelocity,
            arguments.StartLateralVelocity,
            arguments.EndLateralVelocity,
            arguments.BlendFrameCount);

        _ = _content.SetAnimationProperties(id, arguments.Index, arguments.Fingerprint, changes);

        return DescribeAnimationEdit(id, arguments.Index);
    }

    private AnimationDetails SetStateChanges(SetStateChangesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        _ = _content.SetStateChanges(id, arguments.Index, arguments.Fingerprint, WadAnimationDetails.ToRows(arguments.StateChanges));

        return DescribeAnimationDetails(WadArea.Destination, id, arguments.Index);
    }

    private AnimationDetails SetAnimCommands(SetAnimCommandsArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        _ = _content.SetAnimCommands(id, arguments.Index, arguments.Fingerprint, WadAnimationDetails.ToCommands(arguments.Commands));

        return DescribeAnimationDetails(WadArea.Destination, id, arguments.Index);
    }

    private AnimationFileList ListAnimationFile(ListAnimationFileArguments arguments)
    {
        var contents = _content.ReadAnimationFile(arguments.Path, arguments.Preset);

        return new AnimationFileList(
            Path.GetFullPath(arguments.Path),
            CommandNames.CamelName(contents.Format),
            contents.Animations.Any(static entry => entry.HasProperties),
            [.. contents.Animations.Select(DescribeFileAnimation)],
            contents.Warnings);
    }

    private ImportAnimationResult ImportAnimation(ImportAnimationArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var request = new AnimationImportRequest(arguments.Path, arguments.FileAnimationIndex, arguments.FileAnimationName, arguments.Replace, arguments.Name, arguments.Preset, arguments.FramesOnly);
        var outcome = _content.ImportAnimation(id, request, arguments.Fingerprint);
        var edit = DescribeAnimationEdit(id, outcome.Index);

        return new ImportAnimationResult(
            edit.Animation,
            edit.Fingerprint,
            edit.Count,
            arguments.Replace is not null,
            CommandNames.CamelName(outcome.Format),
            outcome.Source.HasProperties && !arguments.FramesOnly,
            DescribeFileAnimation(outcome.Source),
            outcome.Warnings);
    }

    private static FileAnimationSummary DescribeFileAnimation(AnimationFileEntry entry)
        => new(entry.Index, entry.Name, entry.Animation.KeyFrames.Count, entry.BoneCount);

    private AnimationEditResult DescribeAnimationEdit(IWadObjectId id, int index)
    {
        var wad = _content.RequireWad(WadArea.Destination);
        var moveable = _content.RequireMoveable(WadArea.Destination, id);

        return new AnimationEditResult(WadAnswers.DescribeAnimation(wad, moveable, index), WadAnimationEdits.Fingerprint(moveable), moveable.Animations.Count);
    }

    private AnimationDetails DescribeAnimationDetails(WadArea area, IWadObjectId id, int index)
        => WadAnimationDetails.Describe(_content.RequireWad(area), area, _content.RequireMoveable(area, id), index, _referenceLevel.Level);

    private SpriteList DescribeSprites(WadArea area, IWadObjectId id)
    {
        var sequence = _content.RequireSpriteSequence(area, id);

        return new SpriteList(WadAnswers.NameOf(area), WadObjectIdArgument.From(id), WadSpriteEdits.Fingerprint(sequence), WadAnswers.DescribeSprites(sequence));
    }

    private ObjectDetails DescribeDestination(IWadObjectId id)
        => WadAnswers.Describe(_content.RequireWad(WadArea.Destination), WadArea.Destination, _content.RequireObject(WadArea.Destination, id));

    private WadSummary Summarize(WadArea area)
        => WadAnswers.Summarize(_workspace, area);

    private static WadObjectSummary Summarize(Wad2 wad, IWadObjectId id)
        => new(WadObjectIdArgument.From(id), id.ToString(wad.GameVersion));

    private CommandDescriptor Query<TArguments, TResult>(string id, string titleKey, string categoryKey, Func<TArguments, TResult> run)
        => WadAnswers.CreateCommand(_text, _workspace, id, CommandKind.Query, titleKey, categoryKey, run);

    private CommandDescriptor Action<TArguments, TResult>(string id, string titleKey, string categoryKey, Func<TArguments, TResult> run)
        => WadAnswers.CreateCommand(_text, _workspace, id, CommandKind.Action, titleKey, categoryKey, run);
}
