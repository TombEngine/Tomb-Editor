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

namespace WadTool.Features.Dialogs.ResizeModel;

/// <summary>Asks for the factors of a resize of a moveable or a static, and shows the size that it gets.</summary>
public partial class ResizeModelWindowViewModel : DialogViewModel
{
    private readonly Wad2 _wad;
    private readonly IWadObject _wadObject;
    private readonly Action<Vector3, bool> _resize;
    private readonly ILocalizationService _text;
    private readonly Vector3 _size;

    [ObservableProperty] private bool _keepProportions = true;
    [ObservableProperty] private bool _resizesMovement;
    [ObservableProperty] private string _sizeText = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private string _problem = string.Empty;

    private Vector3 _factors = Vector3.One;

    /// <summary>Initializes a new instance of the <see cref="ResizeModelWindowViewModel"/> class.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="resize">Resizes the object by the factors, with or without its movement, and throws an <see cref="ArgumentException"/> when they do not fit it.</param>
    /// <param name="localizationService">The texts.</param>
    public ResizeModelWindowViewModel(Wad2 wad, IWadObject wadObject, Action<Vector3, bool> resize, ILocalizationService localizationService)
    {
        _wad = wad;
        _wadObject = wadObject;
        _resize = resize;
        _text = localizationService.WithKeysFor(this);
        _size = WadModelResize.GetSize(wad, wadObject, Vector3.One);
        HasMovement = wadObject is WadMoveable { Animations.Count: > 0 };

        // The moves of Lara fit the sectors of a level, whatever her size.
        ResizesMovement = wadObject is not WadMoveable moveable || moveable.Id != WadMoveableId.Lara;

        ShowResult();
    }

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

        _factors = ScaleFactors.With(_factors, axis, (float)value, KeepProportions, (float)Minimum, (float)Maximum);

        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
        OnPropertyChanged(nameof(Z));
        ShowResult();
    }

    private void ShowResult()
    {
        try
        {
            var size = WadModelResize.GetSize(_wad, _wadObject, _factors);

            SizeText = _text.Format("Size", Whole(_size.X), Whole(_size.Y), Whole(_size.Z), Whole(size.X), Whole(size.Y), Whole(size.Z));
            Notes = string.Join(Environment.NewLine, WadModelResize.Describe(_wad, _wadObject, _factors));
            Problem = string.Empty;
        }
        catch (ArgumentException exception)
        {
            Problem = exception.Message;
        }

        static int Whole(float value) => (int)MathF.Round(value);
    }

    [RelayCommand]
    private void Confirm()
    {
        try
        {
            // The animations are checked only here.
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
