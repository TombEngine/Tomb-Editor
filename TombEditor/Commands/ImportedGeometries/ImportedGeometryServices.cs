#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.LevelResources;
using TombEditor.Sessions;
using TombLib;
using TombLib.GeometryIO;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.ImportedGeometries;

/// <summary>
/// The cores of the ImportedGeometries command group (see <see cref="IImportedGeometryServices"/>). The service belongs to one level session.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="lookup">Finds the rooms and the objects that the arguments name.</param>
/// <param name="objects">Places objects with the checks of the editor, for an agent.</param>
/// <param name="files">Adds the models to the settings of the level.</param>
public sealed class ImportedGeometryServices(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    ObjectLookup lookup,
    AgentObjectServices objects,
    ImportedGeometryFiles files)
    : IImportedGeometryServices
{
    // The tint of an imported geometry goes up to 2, as the tint of a static mesh does.
    private const float MaxTint = 2.0f;

    private Level Level
        => session.Level;

    /// <inheritdoc />
    public ImportedGeometryListResult List(ImportedGeometryListArguments arguments)
    {
        ImportedModelInfo[] all = Models();
        ImportedModelInfo[] kept = arguments.Filter is { Length: > 0 } filter
            ? [.. all.Where(model => model.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) || model.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))]
            : all;

        (IReadOnlyList<ImportedModelInfo> page, int remaining) = AnswerPage.Take(kept, arguments.Offset, arguments.Limit);
        string[] presets = [.. IOSettingsPresets.GeometryImportSettingsPresets.Select(static preset => preset.Name)];

        // The fingerprint covers every model, not the page, so an index of any page can be checked against it.
        return new ImportedGeometryListResult(page, presets, kept.Length, arguments.Offset, remaining, QueryFingerprint.Of(all));
    }

    /// <inheritdoc />
    public LoadImportedGeometryResult Load(LoadImportedGeometryArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        string path = CommandResources.FullPathOf(settings, arguments.Path);

        foreach ((ImportedGeometry loaded, int index) in settings.ImportedGeometries.Select(static (model, index) => (model, index)))
        {
            if (string.Equals(settings.MakeAbsolute(loaded.Info.Path), path, StringComparison.OrdinalIgnoreCase))
                throw new CommandRefusedException($"The file '{path}' is already model {index} ('{loaded.Info.Name}'); place it with importedGeometry.add.", PopupType.Info);
        }

        IOGeometrySettingsPreset preset = FindPreset(arguments.Preset);

        if (arguments.Scale is { } scale && (!float.IsFinite(scale) || scale <= 0.0f))
            throw new CommandInvalidArgumentsException($"The scale {scale} must be a finite number greater than 0.");

        if (arguments.Name is { } name && string.IsNullOrWhiteSpace(name))
            throw new CommandInvalidArgumentsException("The name of the model cannot be empty.");

        // The model keeps a path relative to the level folder, as the editor stores it (ImportedGeometryFiles.Place), so it still loads when the project folder moves.
        var info = new ImportedGeometryInfo(settings.MakeRelative(path, VariableType.LevelDirectory), preset.Settings);

        if (arguments.Scale is { } importScale)
            info.Scale = importScale;

        if (arguments.Name is { } modelName)
            info.Name = modelName;

        var geometry = new ImportedGeometry();

        settings.ImportedGeometryUpdate(geometry, info);

        if (geometry.LoadException is { } exception)
            throw new CommandRefusedException($"The model could not be loaded from '{path}': {exception.Message}", PopupType.Warning);

        CommandResources.EnsureNoChangePending(history);

        files.AddLoaded(geometry).Dispose();

        ImportedModelInfo[] models = Models();

        return new LoadImportedGeometryResult(models[settings.ImportedGeometries.IndexOf(geometry)], QueryFingerprint.Of(models));
    }

    /// <inheritdoc />
    public RemoveImportedGeometryResult Remove(RemoveImportedGeometryArguments arguments)
    {
        ImportedModelInfo[] models = Models();

        if (!string.Equals(arguments.Fingerprint, QueryFingerprint.Of(models), StringComparison.Ordinal))
            throw new CommandRefusedException("The models of the level changed; list them again with importedGeometry.list.", PopupType.Warning);

        if (arguments.Index < 0 || arguments.Index >= models.Length)
            throw new CommandInvalidArgumentsException($"The level has no model {arguments.Index}; it has {models.Length}.");

        // The settings window removes a model by applying a replacement of the settings; the objects that placed it lose their model, and the undo gives it back to them.
        LevelSettings replacement = Level.Settings.Clone();

        replacement.ImportedGeometries.RemoveAt(arguments.Index);

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

        ImportedModelInfo removed = models[arguments.Index];

        return new RemoveImportedGeometryResult(removed, removed.Objects, List(new ImportedGeometryListArguments()));
    }

    /// <inheritdoc />
    public ImportedGeometryResult Add(AddImportedGeometryArguments arguments)
    {
        Room room = lookup.ResolveRoom(arguments.Room);
        ImportedGeometry model = FindModel(arguments.Model);

        RoomSectors.EnsureInside(room, arguments.X, arguments.Z);

        if (!float.IsFinite(arguments.Height))
            throw new CommandInvalidArgumentsException("The height must be a finite number of world units.");

        var instance = new ImportedGeometryInstance
        {
            Model = model,
            Scale = CheckScale(arguments.Scale),
            RotationY = CheckAngle(arguments.RotationY)
        };

        objects.Place(room, new VectorInt2(arguments.X, arguments.Z), instance);

        if (arguments.Height != 0.0f)
        {
            // The step that placed the object removes it again on undo, wherever it stands.
            instance.Position += new Vector3(0.0f, arguments.Height, 0.0f);
            document.AnnounceObjectChange(instance, ObjectChangeType.Change);
        }

        return Describe(instance, ["model", "scale", "rotation"]);
    }

    /// <inheritdoc />
    public ImportedGeometryResult Edit(EditImportedGeometryArguments arguments)
    {
        ImportedGeometryInstance instance = lookup.Resolve(arguments.Geometry) as ImportedGeometryInstance
            ?? throw new CommandInvalidArgumentsException("The object is no imported geometry; objects.list with the kind importedGeometry gives their addresses.");

        ImportedGeometry? model = arguments.Model is { } reference ? FindModel(reference) : instance.Model;
        float scale = arguments.Scale is { } newScale ? CheckScale(newScale) : instance.Scale;
        Vector3 color = arguments.Color is { } tint ? CheckColor(tint) : instance.Color;
        ImportedGeometryLightingModel lighting = arguments.LightingModel is { } newLighting ? CheckLighting(newLighting) : instance.LightingModel;
        bool sharpEdges = arguments.SharpEdges ?? instance.SharpEdges;
        bool hidden = arguments.Hidden ?? instance.Hidden;
        bool alphaTest = arguments.AlphaTest ?? instance.UseAlphaTestInsteadOfAlphaBlend;
        var changed = new List<string>();

        if (!ReferenceEquals(model, instance.Model))
            changed.Add("model");

        if (scale != instance.Scale)
            changed.Add("scale");

        if (color != instance.Color)
            changed.Add("color");

        if (lighting != instance.LightingModel)
            changed.Add("lightingModel");

        if (sharpEdges != instance.SharpEdges)
            changed.Add("sharpEdges");

        if (hidden != instance.Hidden)
            changed.Add("hidden");

        if (alphaTest != instance.UseAlphaTestInsteadOfAlphaBlend)
            changed.Add("alphaTest");

        if (changed.Count > 0)
        {
            history.Push(new ObjectStateUndoInstance(history, instance, ObjectStateCaptures.ImportedGeometry(instance)));

            instance.Model = model;
            instance.Scale = scale;
            instance.Color = color;
            instance.LightingModel = lighting;
            instance.SharpEdges = sharpEdges;
            instance.Hidden = hidden;
            instance.UseAlphaTestInsteadOfAlphaBlend = alphaTest;

            document.AnnounceObjectChange(instance, ObjectChangeType.Change);
        }

        return Describe(instance, changed);
    }

    private ImportedModelInfo[] Models()
    {
        Level level = Level;
        int laraHeight = MovementProfile.Of(level.Settings).Headroom;
        ImportedGeometryInstance[] placed = [.. level.ExistingRooms.SelectMany(static room => room.Objects.OfType<ImportedGeometryInstance>())];

        return [.. level.Settings.ImportedGeometries.Select((model, index) => Describe(model, index, placed, laraHeight))];
    }

    private static ImportedModelInfo Describe(ImportedGeometry model, int index, IReadOnlyList<ImportedGeometryInstance> placed, int laraHeight)
        => new(
            index,
            model.Info.Name ?? string.Empty,
            model.Info.Path ?? string.Empty,
            model.Info.Scale,
            model.LoadedModel is not null && model.LoadException is null,
            model.LoadException?.Message,
            model.LoadedModel?.TotalTriangles ?? 0,
            placed.Count(instance => ReferenceEquals(instance.Model, model)),
            MeasuredSize.OfModel(model, laraHeight: laraHeight));

    private ImportedGeometryResult Describe(ImportedGeometryInstance instance, IReadOnlyList<string> changed)
    {
        ObjectAddressBook.Entry entry = new ObjectAddressBook(Level).Find(instance) ?? throw new InvalidOperationException("The imported geometry is not part of the level.");
        ObjectDetailsResult details = ObjectDetailsReader.Read(Level, new ObjectAddressBook(Level), entry);
        int index = instance.Model is null ? -1 : Level.Settings.ImportedGeometries.IndexOf(instance.Model);

        return new ImportedGeometryResult(
            entry.Summary,
            entry.Fingerprint,
            index >= 0 ? index : null,
            instance.Scale,
            new ColorValue(instance.Color.X, instance.Color.Y, instance.Color.Z),
            details.ImportedGeometry ?? throw new InvalidOperationException("The object has no imported geometry details."),
            changed);
    }

    private ImportedGeometry FindModel(ImportedModelReference reference)
    {
        List<ImportedGeometry> models = Level.Settings.ImportedGeometries;

        if (reference.Index is { } index)
        {
            if (index < 0 || index >= models.Count)
                throw new CommandInvalidArgumentsException($"The level has no model {index}; it has {models.Count}, and importedGeometry.list lists them.");

            if (reference.Name is { } expected && models[index].Info.Name != expected)
                throw new CommandInvalidArgumentsException($"Model {index} is named '{models[index].Info.Name}', not '{expected}'.");

            return models[index];
        }

        if (reference.Name is { } name)
        {
            List<ImportedGeometry> found = [.. models.Where(model => model.Info.Name == name)];

            return found.Count switch
            {
                1 => found[0],
                0 => throw new CommandInvalidArgumentsException($"The level has no model named '{name}'; importedGeometry.list lists them."),
                _ => throw new CommandInvalidArgumentsException($"{found.Count} models are named '{name}'; name the model by its index.")
            };
        }

        throw new CommandInvalidArgumentsException("Name the model by its index or its name.");
    }

    private static IOGeometrySettingsPreset FindPreset(string? name)
    {
        List<IOGeometrySettingsPreset> presets = IOSettingsPresets.GeometryImportSettingsPresets;

        if (name is null)
            return presets[0];

        return presets.FirstOrDefault(preset => preset.Name == name)
            ?? throw new CommandInvalidArgumentsException($"No import preset is named '{name}'; the presets are {string.Join(", ", presets.Select(static preset => $"'{preset.Name}'"))}.");
    }

    private static float CheckScale(float scale)
        => float.IsFinite(scale) && scale > 0.0f ? scale : throw new CommandInvalidArgumentsException($"The scale {scale} must be a finite number greater than 0.");

    private static float CheckAngle(float degrees)
        => float.IsFinite(degrees) ? degrees : throw new CommandInvalidArgumentsException("The rotation must be a finite number of degrees.");

    private static Vector3 CheckColor(ColorValue color)
    {
        foreach (float component in new[] { color.R, color.G, color.B })
        {
            if (!float.IsFinite(component) || component < 0.0f || component > MaxTint)
                throw new CommandInvalidArgumentsException($"The tint component {component} is out of range; give from 0 to {MaxTint}.");
        }

        return new Vector3(color.R, color.G, color.B);
    }

    private static ImportedGeometryLightingModel CheckLighting(ImportedGeometryLightingModel lighting)
        => Enum.IsDefined(lighting) ? lighting : throw new CommandInvalidArgumentsException($"The lighting model {lighting} is not known.");
}
