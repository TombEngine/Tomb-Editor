using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using System;
using System.Collections.Generic;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Features.ColorPicker;
using TombLib.WPF.Features.Pickers;
using TombLib.WPF.ViewModels;
using TombLib.WPF.Views;

namespace TombLib.WPF.Dialogs;

/// <summary>Maps the view model of each editor dialog to its view and to the options of its window.</summary>
/// <remarks>
/// The views are the unframed content of the dialog: the window that shows them is the one of the dialog service, which sizes itself to the view
/// unless the view states the size of its window (<see cref="DialogView.WindowWidth"/>). A dialog that the user can resize registers its options
/// with <see cref="DialogOptions.CanResize"/> and the smallest size of its window.
/// </remarks>
public sealed class DialogCatalog
{
    private readonly Dictionary<Type, DialogOptions> _options = [];

    /// <summary>Creates a catalog that holds the shared editor dialogs.</summary>
    public DialogCatalog()
    {
        _ = Add<InputBoxWindowViewModel, InputBoxWindow>()
            .Add<InputDialogViewModel, InputDialog>()
            .Add<ComboPickerDialogViewModel, ComboPickerDialog>()
            .Add<ColorPickerViewModel, ColorPickerWindow>()
            .Add<GeometryIOSettingsWindowViewModel, GeometryIOSettingsWindow>()
            .Add<MaterialEditorWindowViewModel, MaterialEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 537.0, MinHeight = 724.0 })
            .Add<AnimatedTexturesWindowViewModel, AnimatedTexturesWindow>(new DialogOptions { CanResize = true, MinWidth = 760.0, MinHeight = 560.0 });
    }

    /// <summary>Gets the locator that finds the view of a view model.</summary>
    public DialogViewLocator Locator { get; } = new();

    /// <summary>Registers the view of a view model, and the options of its window.</summary>
    /// <typeparam name="TViewModel">The view model of the dialog.</typeparam>
    /// <typeparam name="TView">The view of the dialog, which has a public constructor with no parameters.</typeparam>
    /// <param name="options">How the window of the dialog shows, or <see langword="null"/> for a window that has the size of its view.</param>
    /// <returns>This catalog, so registrations chain.</returns>
    public DialogCatalog Add<TViewModel, TView>(DialogOptions? options = null)
        where TViewModel : class, IDialogViewModel
        where TView : class, new()
    {
        _ = Locator.Register<TViewModel, TView>(framed: false);

        if (options is not null)
            _options[typeof(TViewModel)] = options;

        return this;
    }

    /// <summary>Gets the options that the dialog of a view model shows with.</summary>
    /// <param name="viewModel">The view model of the dialog.</param>
    /// <returns>The registered options, or the default options.</returns>
    public DialogOptions OptionsFor(IDialogViewModel viewModel)
        => _options.GetValueOrDefault(viewModel.GetType()) ?? DialogOptions.Default;
}
