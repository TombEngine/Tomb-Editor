#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Sounds;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>
/// Gives the command host the commands for what belongs to a wad as a whole, by id and without a dialog: its conversion to the newer engine, its animated texture sets, and the reference
/// level with the sounds that the animations play.
/// </summary>
/// <remarks>
/// The rules of <see cref="WadContentCommandContributor"/> hold here too. The conversion replaces the destination and ends its history, as opening a wad does, and the reference level is
/// remembered in the settings of the user; neither is an undo step.
/// </remarks>
/// <param name="workspace">The open wads, which the answers describe.</param>
/// <param name="files">Converts the destination wad.</param>
/// <param name="content">Finds the open wads and their objects.</param>
/// <param name="meshes">Changes the animated texture sets.</param>
/// <param name="referenceWad">The reference wad of the newer engine.</param>
/// <param name="referenceLevel">The reference level.</param>
/// <param name="text">The texts of the titles, categories and descriptions.</param>
public sealed class WadLibraryCommandContributor(
    IWadWorkspace workspace,
    WadFileService files,
    WadContentService content,
    WadMeshService meshes,
    TombEngineReferenceWad referenceWad,
    IReferenceLevelService referenceLevel,
    ILocalizationService text) : ICommandContributor
{
    // A set has up to 256 frames, so a page holds few of them.
    private const int MaxSets = 20;

    /// <inheritdoc />
    public string Contributor => "wadtool.library";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        yield return Create<ConvertWadArguments, ConvertWadResult>(WadToolCommandIds.WadConvertToTombEngine, CommandKind.Action, "WadConvertToTombEngine", "CategoryWad", Convert);

        // The animated textures.
        yield return Create<ListAnimatedSetsArguments, AnimatedSetPage>(WadToolCommandIds.AnimatedSetsList, CommandKind.Query, "AnimatedSetsList", "CategoryMesh", ListSets);
        yield return Create<AddAnimatedSetArguments, AnimatedSetEditResult>(WadToolCommandIds.AnimatedSetsAdd, CommandKind.Action, "AnimatedSetsAdd", "CategoryMesh", AddSet);
        yield return Create<EditAnimatedSetArguments, AnimatedSetEditResult>(WadToolCommandIds.AnimatedSetsEdit, CommandKind.Action, "AnimatedSetsEdit", "CategoryMesh", EditSet);
        yield return Create<RemoveAnimatedSetsArguments, AnimatedSetEditResult>(WadToolCommandIds.AnimatedSetsRemove, CommandKind.Action, "AnimatedSetsRemove", "CategoryMesh", RemoveSets);

        // The reference level.
        yield return Create<ReferenceSoundsArguments, ReferenceSoundList>(WadToolCommandIds.ReferenceSounds, CommandKind.Query, "ReferenceSounds", "CategoryReference", ListSounds);
        yield return Create<OpenReferenceArguments, ReferenceLevelSummary>(WadToolCommandIds.ReferenceOpen, CommandKind.Action, "ReferenceOpen", "CategoryReference", OpenReference);
    }

    private ConvertWadResult Convert(ConvertWadArguments arguments)
    {
        var (older, objects) = files.ConvertToTombEngine(referenceWad.Path, arguments.DiscardUnsavedChanges);

        // The last object that goes to a slot stays in it.
        var overwritten = objects.Where(static item => item.To is not null).GroupBy(static item => item.To).SelectMany(static same => same.SkipLast(1));
        List<string> warnings = [];

        if (older.AnimatedTextureSets.Count > 0)
            warnings.Add("The " + older.AnimatedTextureSets.Count + " animated texture sets of the older wad were not taken over: add them again with animatedSets.add.");

        if (!string.IsNullOrEmpty(older.UserNotes))
            warnings.Add("The notes of the older wad were not taken over.");

        return new ConvertWadResult(
            WadAnswers.Summarize(workspace, WadArea.Destination),
            [.. objects.Where(static item => item.To is null).Select(item => Summarize(older, item.From))],
            [.. overwritten.Select(item => Summarize(older, item.From))],
            warnings);
    }

    private static WadObjectSummary Summarize(Wad2 wad, IWadObjectId id)
        => new(WadObjectIdArgument.From(id), id.ToString(wad.GameVersion));

    private AnimatedSetPage ListSets(ListAnimatedSetsArguments arguments)
    {
        AnswerPage.Check(arguments.Offset, arguments.Limit, MaxSets);

        var area = WadAnswers.ParseArea(arguments.Area);
        var wad = content.RequireWad(area);
        var page = DescribeSets(wad, arguments.Offset, arguments.Limit);

        return new AnimatedSetPage(
            WadAnswers.NameOf(area),
            WadAnimatedTextureEdits.Fingerprint(wad),
            page,
            wad.AnimatedTextureSets.Count,
            arguments.Offset,
            Math.Max(0, wad.AnimatedTextureSets.Count - arguments.Offset - page.Count));
    }

    private AnimatedSetEditResult AddSet(AddAnimatedSetArguments arguments)
    {
        int index = -1;

        bool changed = meshes.EditAnimatedSets("StepAddAnimatedSet", arguments.Fingerprint, (wad, sets) =>
        {
            var change = new AnimatedSetChange(
                arguments.Name,
                arguments.Type,
                arguments.Fps,
                arguments.UvRotate,
                arguments.TenUvRotateDirection,
                arguments.TenUvRotateSpeed,
                ToFrames(wad, WadAnswers.Required(arguments.Frames, "frames")));

            index = sets.Count;
            sets.Add(WadAnimatedTextureEdits.With(new AnimatedTextureSet(), change, wad.GameVersion));
        });

        return DescribeEdit(changed, index);
    }

    private AnimatedSetEditResult EditSet(EditAnimatedSetArguments arguments)
    {
        bool changed = meshes.EditAnimatedSets("StepEditAnimatedSet", arguments.Fingerprint, (wad, sets) =>
        {
            var set = WadAnimatedTextureEdits.RequireSet(sets, arguments.Index);
            var change = new AnimatedSetChange(
                arguments.Name,
                arguments.Type,
                arguments.Fps,
                arguments.UvRotate,
                arguments.TenUvRotateDirection,
                arguments.TenUvRotateSpeed,
                arguments.Frames is null ? null : ToFrames(wad, arguments.Frames));

            sets[arguments.Index] = WadAnimatedTextureEdits.With(set, change, wad.GameVersion);
        });

        return DescribeEdit(changed, arguments.Index);
    }

    private AnimatedSetEditResult RemoveSets(RemoveAnimatedSetsArguments arguments)
    {
        int[] indices = [.. WadAnswers.Required(arguments.Indices, "indices").Distinct().OrderDescending()];

        if (indices.Length == 0)
            throw new ArgumentException("Name at least one animated texture set to remove.");

        bool changed = meshes.EditAnimatedSets("StepRemoveAnimatedSets", arguments.Fingerprint, (wad, sets) =>
        {
            // The largest index is the first, so the indices of the others stay right.
            foreach (int index in indices)
            {
                _ = WadAnimatedTextureEdits.RequireSet(sets, index);
                sets.RemoveAt(index);
            }
        });

        return DescribeEdit(changed, null);
    }

    private ReferenceSoundList ListSounds(ReferenceSoundsArguments arguments)
    {
        AnswerPage.Check(arguments.Offset, arguments.Limit);

        var settings = referenceLevel.Level?.Settings;
        var sounds = settings is null ? [] : LevelSounds.Of(settings, arguments.Name);
        var (page, remaining) = AnswerPage.Take(sounds, arguments.Offset, arguments.Limit);

        return new ReferenceSoundList(
            DescribeReference(),
            settings is null ? [] : [.. settings.SoundCatalogs.Where(static catalog => catalog.LoadException is not null).Select(static catalog => catalog.Path + ": " + catalog.LoadException.Message)],
            [.. page.Select(static sound => new ReferenceSound(sound.Id, sound.Name, sound.Info is not null, sound.Selected))],
            sounds.Count,
            arguments.Offset,
            remaining);
    }

    private ReferenceLevelSummary OpenReference(OpenReferenceArguments arguments)
    {
        string path = AgentFilePaths.RequireExistingFile(arguments.Path, "level project", ".prj2");

        try
        {
            _ = referenceLevel.Load(path);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The level project could not be read: " + exception.Message, exception);
        }

        return DescribeReference();
    }

    private ReferenceLevelSummary DescribeReference()
        => new(referenceLevel.Level is not null, referenceLevel.Level?.Settings.LevelFilePath);

    // A frame takes its texture from a mesh of the destination wad, because a save writes only the textures that the meshes use and drops the other frames.
    private IReadOnlyList<AnimatedTextureFrame> ToFrames(Wad2 wad, IReadOnlyList<AnimatedFrameValue> frames)
    {
        AnimatedTextureLimits.RequireFrameCount(frames.Count);

        return [.. frames.Select(frame => ToFrame(wad, WadAnswers.Required(frame, "frames")))];
    }

    private AnimatedTextureFrame ToFrame(Wad2 wad, AnimatedFrameValue frame)
    {
        if (frame.Object is null || frame.Texture is null)
            throw new ArgumentException("A frame names its texture by an object whose meshes use it and the index of the texture in textures.list for that object.");

        var pixels = WadAnswers.ToPixels(WadAnswers.Required(frame.Rectangle, "rectangle"));

        return WadAnimatedTextureEdits.ToFrame(
            meshes.ResolveTexture(wad, new TextureChoice(WadArea.Destination, frame.Object.ToId(), frame.Texture, null, null, pixels)),
            frame.Repeat);
    }

    private AnimatedSetEditResult DescribeEdit(bool changed, int? index)
    {
        var wad = content.RequireWad(WadArea.Destination);

        return new AnimatedSetEditResult(
            changed,
            index is { } edited ? DescribeSets(wad, edited, 1)[0] : null,
            wad.AnimatedTextureSets.Count,
            WadAnimatedTextureEdits.Fingerprint(wad));
    }

    private static IReadOnlyList<AnimatedSetValues> DescribeSets(Wad2 wad, int offset, int count)
    {
        var faces = WadAnimatedTextureEdits.CountFacesByArea(wad);
        var textures = FindTextures(wad);

        return [.. wad.AnimatedTextureSets.Select(static (set, index) => (set, index)).Skip(offset).Take(count).Select(item => new AnimatedSetValues(
            item.index,
            item.set.Name,
            item.set.AnimationType,
            item.set.Fps,
            item.set.UvRotate,
            item.set.TenUvRotateDirection,
            item.set.TenUvRotateSpeed,
            [.. item.set.Frames.Select(frame => DescribeFrame(frame, textures))],
            WadAnimatedTextureEdits.CountFaces(faces, item.set)))];
    }

    private static AnimatedFrameValue DescribeFrame(AnimatedTextureFrame frame, IReadOnlyDictionary<Texture, (IWadObjectId Object, int Index)> textures)
    {
        var area = frame.Area;
        (IWadObjectId Object, int Index)? use = frame.Texture is { } texture && textures.TryGetValue(texture, out var found) ? found : null;

        return new AnimatedFrameValue(
            new PixelRectangle(area.X0, area.Y0, area.Width, area.Height),
            use is null ? null : WadObjectIdArgument.From(use.Value.Object),
            use?.Index,
            frame.Repeat);
    }

    // The first object that uses each texture, with the index that textures.list gives the texture there.
    private static IReadOnlyDictionary<Texture, (IWadObjectId Object, int Index)> FindTextures(Wad2 wad)
    {
        var textures = new Dictionary<Texture, (IWadObjectId, int)>();

        foreach (var wadObject in wad.Moveables.Values.Cast<IWadObject>().Concat(wad.Statics.Values))
        {
            foreach (var (texture, index) in WadObjectEdits.GetTextures(wadObject).Select(static (entry, index) => (entry.Texture, index)))
                _ = textures.TryAdd(texture, (wadObject.Id, index));
        }

        return textures;
    }

    private CommandDescriptor Create<TArguments, TResult>(string id, CommandKind kind, string titleKey, string categoryKey, Func<TArguments, TResult> run)
        => WadAnswers.CreateCommand(text, id, kind, titleKey, categoryKey, run);
}
