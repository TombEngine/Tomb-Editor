#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.ViewModels;

public partial class InputBoxWindowViewModel : DialogViewModel
{
    [ObservableProperty] private string _label;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValueNotEmpty))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private string _value = string.Empty;

    public bool IsValueNotEmpty => !string.IsNullOrWhiteSpace(Value);

    private readonly IEnumerable<string> _invalidNames;
    private readonly bool _allowEmpty;

    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    public InputBoxWindowViewModel(
        string? title = null,
        string? label = null,
        string? initialValue = null,
        IEnumerable<string>? invalidNames = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null,
        bool allowEmpty = false)
    {
        // Services
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService)
            .WithKeysFor(this);

        _allowEmpty = allowEmpty;

        // Properties
        Title = title ?? string.Empty;
        Label = label ?? _localizationService["EnterValue"];
        Value = initialValue ?? string.Empty;

        _invalidNames = invalidNames ?? [];
    }

    private bool CanConfirm()
        => _allowEmpty || IsValueNotEmpty;

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm()
    {
        foreach (string invalidName in _invalidNames)
        {
            if (Value.Equals(invalidName))
            {
                _messageService.ShowError(_localizationService["InvalidNameMessage"]);
                return;
            }
        }

        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
        => RequestClose(false);
}
