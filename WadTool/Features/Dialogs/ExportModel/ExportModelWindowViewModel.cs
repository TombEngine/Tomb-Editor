#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.GeometryIO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.ModelFiles;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;

namespace WadTool.Features.Dialogs.ExportModel;

/// <summary>A choice of the animations that an export of a model writes.</summary>
/// <param name="Title">What the user reads.</param>
/// <param name="Animations">The animations.</param>
public sealed record AnimationsToExport(string Title, IReadOnlyList<WadAnimation> Animations)
{
    /// <inheritdoc />
    public override string ToString() => Title;
}

/// <summary>Asks for the format, the animations and the scale of an export of a whole model, and tells what the file will not have.</summary>
public partial class ExportModelWindowViewModel : DialogViewModel
{
    private readonly Wad2 _wad;
    private readonly WadMoveable _moveable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseAnimations), nameof(Notes))]
    private FileFormat _selectedFormat;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Notes))]
    private AnimationsToExport _selectedAnimations;

    [ObservableProperty] private IOGeometrySettingsPreset _selectedScale;

    /// <summary>Initializes a new instance of the <see cref="ExportModelWindowViewModel"/> class.</summary>
    /// <param name="wad">The wad of the moveable.</param>
    /// <param name="moveable">The moveable with all its animations.</param>
    /// <param name="selected">The animations that the user has selected, which the window offers first, or an empty list.</param>
    /// <param name="lastUsedScale">The name of the export preset that was used last.</param>
    /// <param name="localizationService">The texts, or <see langword="null"/> for those of the program.</param>
    public ExportModelWindowViewModel(Wad2 wad, WadMoveable moveable, IReadOnlyList<WadAnimation> selected, string? lastUsedScale, ILocalizationService? localizationService = null)
    {
        var text = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        _wad = wad;
        _moveable = moveable;

        List<AnimationsToExport> choices = [];

        if (selected.Count > 0)
            choices.Add(new(text.Format("SelectedAnimations", selected.Count), selected));

        if (moveable.Animations.Count > 0)
            choices.Add(new(text.Format("AllAnimations", moveable.Animations.Count), moveable.Animations));

        choices.Add(new(text["NoAnimations"], []));

        AnimationChoices = choices;
        _selectedAnimations = choices[0];
        _selectedFormat = Formats[0];
        _selectedScale = Scales.FirstOrDefault(preset => string.Equals(preset.Name, lastUsedScale, StringComparison.Ordinal)) ?? Scales[0];
    }

    /// <summary>Gets the formats, the recommended one first.</summary>
    public IReadOnlyList<FileFormat> Formats { get; } = MoveableFile.FileExtensions;

    /// <summary>Gets the choices of the animations.</summary>
    public IReadOnlyList<AnimationsToExport> AnimationChoices { get; }

    /// <summary>Gets the scales: the presets of the mesh export.</summary>
    public IReadOnlyList<IOGeometrySettingsPreset> Scales { get; } = IOSettingsPresets.GeometryExportSettingsPresets;

    /// <summary>Gets a value indicating whether the format holds animations.</summary>
    public bool CanChooseAnimations
        => MoveableFile.HasAnimations(Extension);

    /// <summary>Gets the extension of the file, with the dot.</summary>
    public string Extension
        => "." + SelectedFormat.Extensions[0];

    /// <summary>Gets what the file will not have, one sentence per line.</summary>
    public string Notes
        => string.Join(Environment.NewLine, WadModelFiles.Describe(_wad, _moveable, Extension, SelectedAnimations.Animations.Count > 0));

    /// <summary>Gets the animations to write.</summary>
    /// <returns>The chosen animations; none for a format that holds none.</returns>
    public IReadOnlyList<WadAnimation> GetAnimations()
        => CanChooseAnimations ? SelectedAnimations.Animations : [];

    [RelayCommand]
    private void Confirm() => RequestClose(true);

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
