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
    [NotifyPropertyChangedFor(nameof(IsValueNotEmpty), nameof(LengthText))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private string _value = string.Empty;

    // The number of characters before the limit at which the length is shown.
    private const int LengthShownBefore = 20;

    public bool IsValueNotEmpty => !string.IsNullOrWhiteSpace(Value);

    private readonly IEnumerable<string> _invalidNames;
    private readonly bool _allowEmpty;
    private readonly string _initialValue;

    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    public InputBoxWindowViewModel(
        string? title = null,
        string? label = null,
        string? initialValue = null,
        IEnumerable<string>? invalidNames = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null,
        bool allowEmpty = false,
        int maxLength = 0)
    {
        // Services
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService)
            .WithKeysFor(this);

        _allowEmpty = allowEmpty;
        _initialValue = initialValue ?? string.Empty;
        MaxLength = maxLength;

        // Properties
        Title = title ?? string.Empty;
        Label = label ?? _localizationService["EnterValue"];
        Value = _initialValue;

        _invalidNames = invalidNames ?? [];
    }

    /// <summary>Gets the number of characters that the value has at most, or 0 for no limit.</summary>
    public int MaxLength { get; }

    /// <summary>Gets how much of the limit the value takes, once it comes near the limit, or an empty text.</summary>
    public string LengthText => MaxLength > 0 && Value.Length >= MaxLength - LengthShownBefore ? $"{Value.Length} / {MaxLength}" : string.Empty;

    private bool CanConfirm()
        => (_allowEmpty || IsValueNotEmpty) && (MaxLength == 0 || Value.Length <= MaxLength || Value == _initialValue);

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
