#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;
using WadTool.Services;

namespace WadTool.Features.Dialogs.ResizeModel;

/// <summary>Asks for the factors of a resize of a moveable or a static, counted from its original size, and shows the size that it gets, also in the 3D view of the main window.</summary>
public partial class ResizeModelWindowViewModel : DialogViewModel
{
    private readonly Wad2 _wad;
    private readonly IWadObject _wadObject;
    private readonly Action<Vector3, bool> _resize;
    private readonly ILocalizationService _text;
    private readonly Vector3 _size;
    private readonly Vector3 _originalSize;
    private readonly (Vector3 Factors, bool Movement) _opened;

    [ObservableProperty] private bool _keepProportions = true;
    [ObservableProperty] private bool _resizesMovement;
    [ObservableProperty] private string _sizeText = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private string _problem = string.Empty;

    private Vector3 _factors;

    /// <summary>Initializes a new instance of the <see cref="ResizeModelWindowViewModel"/> class.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="resize">Resizes the object to the factors of its original size, with or without its movement, and throws an <see cref="ArgumentException"/> when they do not fit it.</param>
    /// <param name="localizationService">The texts.</param>
    /// <param name="preview">Shows the object at the size of the factors, or <see langword="null"/> to show none. Whoever opens the window ends the preview.</param>
    public ResizeModelWindowViewModel(Wad2 wad, IWadObject wadObject, Action<Vector3, bool> resize, ILocalizationService localizationService, IObjectPreview? preview = null)
    {
        _wad = wad;
        _wadObject = wadObject;
        _resize = resize;
        Preview = preview;
        _text = localizationService.WithKeysFor(this);
        _size = WadModelResize.GetSize(wad, wadObject, Vector3.One);
        HasMovement = wadObject is WadMoveable { Animations.Count: > 0 };

        var note = ScaleFingerprint.GetNote(wadObject);

        _originalSize = note is null ? _size : WadModelResize.GetSize(wad, wadObject, Vector3.One, true);
        _factors = note?.Factors ?? Vector3.One;

        // The moves of Lara fit the sectors of a level, whatever her size.
        ResizesMovement = note is not null && HasMovement ? note.ResizedMovement : wadObject is not WadMoveable moveable || moveable.Id != WadMoveableId.Lara;
        _opened = (_factors, ResizesMovement);

        _ = TryShowResult();
    }

    /// <summary>Gets the preview, beside whose 3D view the window opens.</summary>
    internal IObjectPreview? Preview { get; }

    /// <summary>Gets the smallest factor.</summary>
    public static double Minimum => 0.01;

    /// <summary>Gets the largest factor.</summary>
    public static double Maximum => 128.0;

    /// <summary>Gets a value indicating whether the object has animations whose movement can follow.</summary>
    public bool HasMovement { get; }

    /// <summary>Gets or sets the factor of the width.</summary>
    public double X
    {
        get => GetFactor(0);
        set => SetFactor(0, value);
    }

    /// <summary>Gets or sets the factor of the height.</summary>
    public double Y
    {
        get => GetFactor(1);
        set => SetFactor(1, value);
    }

    /// <summary>Gets or sets the factor of the depth.</summary>
    public double Z
    {
        get => GetFactor(2);
        set => SetFactor(2, value);
    }

    // The fields show three decimals; the nearest number with them keeps a value that nobody typed over as it is.
    private double GetFactor(int axis)
        => Math.Round(_factors[axis], 3);

    private void SetFactor(int axis, double value)
    {
        if (value == GetFactor(axis))
            return;

        SetFactors(ScaleFactors.With(_factors, axis, (float)value, KeepProportions, (float)Minimum, (float)Maximum));
    }

    private void SetFactors(Vector3 factors)
    {
        _factors = factors;

        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
        OnPropertyChanged(nameof(Z));

        // The size of a large model takes time too, so it waits together with the picture while a key is held. Factors that do not fit keep the last picture.
        if (Preview is not null)
            Preview.Show(() => TryShowResult() ? WadModelResize.TryCreatePreview(_wad, _wadObject, factors) : null);
        else
            _ = TryShowResult();
    }

    private bool TryShowResult()
    {
        try
        {
            var size = WadModelResize.GetSize(_wad, _wadObject, _factors, true);

            SizeText = _text.Format(ScaleFingerprint.GetNote(_wadObject) is null ? "Size" : "SizeWithOriginal", [
                Whole(_size.X), Whole(_size.Y), Whole(_size.Z), Whole(size.X), Whole(size.Y), Whole(size.Z), Whole(_originalSize.X), Whole(_originalSize.Y), Whole(_originalSize.Z)]);
            Notes = string.Join(Environment.NewLine, WadModelResize.Describe(_wad, _wadObject, _factors, true));
            Problem = string.Empty;

            return true;
        }
        catch (ArgumentException exception)
        {
            Problem = exception.Message;

            return false;
        }

        static object Whole(float value) => (int)MathF.Round(value);
    }

    [RelayCommand]
    private void Reset() => SetFactors(Vector3.One);

    [RelayCommand]
    private void Confirm()
    {
        try
        {
            // The animations are checked only here.
            if ((_factors, ResizesMovement) != _opened)
                _resize(_factors, ResizesMovement);
        }
        catch (ArgumentException exception)
        {
            Problem = exception.Message;
            return;
        }

        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
