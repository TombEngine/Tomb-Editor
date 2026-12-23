#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.Portal;

public sealed record PortalEffectItem(PortalEffectType Effect, string DisplayName);

/// <summary>
/// The portal window of Tomb Engine levels: the effect of a portal and what its mirror reflects. OK with a change is one undo step, the step that the Toggle opacity
/// commands and <c>objects.edit</c> make; OK without a change and Cancel make none.
/// </summary>
public partial class PortalWindowViewModel : DialogViewModel
{
    private readonly PortalInstance _instance;
    private readonly EditorUndoManager _undo;
    private readonly ILocalizationService _localizationService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsClassicMirror))]
    private PortalEffectItem _selectedEffect;

    [ObservableProperty] private bool _reflectMoveables;
    [ObservableProperty] private bool _reflectStatics;
    [ObservableProperty] private bool _reflectSprites;
    [ObservableProperty] private bool _reflectLights;

    public IReadOnlyList<PortalEffectItem> Effects { get; }

    public bool IsClassicMirror => SelectedEffect.Effect == PortalEffectType.ClassicMirror;

    public PortalWindowViewModel(PortalInstance instance, EditorUndoManager undo, ILocalizationService? localizationService = null)
    {
        _instance = instance;
        _undo = undo;
        _localizationService = ServiceLocator.ResolveService(localizationService)
            .WithKeysFor(this);

        Effects = Enum.GetValues<PortalEffectType>()
            .Select(e => new PortalEffectItem(e, _localizationService[$"Effect{e}"]))
            .ToList();

        _selectedEffect = Effects.FirstOrDefault(e => e.Effect == instance.Effect) ?? Effects[0];
        _reflectMoveables = instance.Properties.ReflectMoveables;
        _reflectStatics = instance.Properties.ReflectStatics;
        _reflectSprites = instance.Properties.ReflectSprites;
        _reflectLights = instance.Properties.ReflectLights;
    }

    private bool HasChanges()
    {
        PortalProperties properties = _instance.Properties;

        return SelectedEffect.Effect != _instance.Effect
               || ReflectMoveables != properties.ReflectMoveables
               || ReflectStatics != properties.ReflectStatics
               || ReflectSprites != properties.ReflectSprites
               || ReflectLights != properties.ReflectLights;
    }

    [RelayCommand]
    private void Confirm()
    {
        if (HasChanges())
        {
            using (_undo.BeginNamedStep(Title))
                _undo.PushPortalPropertiesChanged(_instance);
        }

        _instance.Effect = SelectedEffect.Effect;
        _instance.Properties.ReflectMoveables = ReflectMoveables;
        _instance.Properties.ReflectStatics = ReflectStatics;
        _instance.Properties.ReflectSprites = ReflectSprites;
        _instance.Properties.ReflectLights = ReflectLights;
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
