#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using NLog;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.NG;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombEditor.Features.Dialogs.Trigger;

public partial class TriggerWindowViewModel : DialogViewModel
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private readonly TriggerInstance _trigger;
    private readonly Level _level;

    private readonly IDialogService _dialogService;
    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    // Snapshot of the six parameter controls, pushed in by the view whenever they change.
    private TriggerType _currentTriggerType = TriggerType.Trigger;
    private TriggerTargetType _currentTargetType = TriggerTargetType.Object;
    private ITriggerParameter? _plugin;
    private ITriggerParameter? _target;
    private ITriggerParameter? _timer;
    private ITriggerParameter? _extra;

    private string? _scriptWithComments;

    [ObservableProperty] private bool _hasPlugins;
    [ObservableProperty] private bool _hasScriptText;

    [ObservableProperty] private bool _bit1;
    [ObservableProperty] private bool _bit2;
    [ObservableProperty] private bool _bit3;
    [ObservableProperty] private bool _bit4;
    [ObservableProperty] private bool _bit5;

    [ObservableProperty] private bool _oneShot;
    [ObservableProperty] private bool _oneShotEnabled = true;

    [ObservableProperty] private bool _rawMode;

    [ObservableProperty] private string _scriptText = string.Empty;
    [ObservableProperty] private bool _scriptEnabled;
    [ObservableProperty] private bool _copyAsAnimcommandEnabled;

    /// <summary>
    /// Raised when a trigger was successfully imported from a script command
    /// and the view should redisplay it in the parameter controls.
    /// </summary>
    public event Action<TriggerInstance>? TriggerImported;

    /// <summary>Gets the trigger that the dialog edits.</summary>
    public TriggerInstance Trigger => _trigger;

    /// <summary>Gets the level that the trigger belongs to.</summary>
    public Level Level => _level;

    /// <summary>Gets or sets what the parameter controls call to show an object of the level.</summary>
    public Action<ObjectInstance> SelectObject { get; init; } = _ => { };

    /// <summary>Gets or sets what the parameter controls call to select a room of the level.</summary>
    public Action<Room> SelectRoom { get; init; } = _ => { };

    public TriggerWindowViewModel(
        TriggerInstance trigger,
        Level level,
        IDialogService? dialogService = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null)
    {
        // Services
        _dialogService = ServiceLocator.ResolveService(dialogService);
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        // Properties and Fields
        _trigger = trigger;
        _level = level;

        TriggerRules rules = level.Settings.Engine.Triggers;

        HasPlugins = rules.HasPlugins;
        HasScriptText = rules.HasScriptText;
        Title = level.Settings.Engine.Objects.HasVolumes ? _localizationService["ClassicTitle"] : _localizationService["Title"];
    }

    #region State pushed in by the view

    /// <summary>
    /// Called by the view after the parameter controls were (re)initialized,
    /// so the script export can be recomputed from the current values.
    /// </summary>
    public void SetCurrentParameters(TriggerType triggerType, TriggerTargetType targetType,
        ITriggerParameter? plugin, ITriggerParameter? target, ITriggerParameter? timer, ITriggerParameter? extra)
    {
        StoreParameters(triggerType, targetType, plugin, target, timer, extra);
        UpdateScriptExport();
    }

    /// <summary>
    /// Called by the view after it recomputed the parameter ranges. Besides refreshing
    /// the script export, this derives the one-shot availability and, when the extra
    /// parameter represents button flags, unpacks it into the code bits.
    /// </summary>
    public void SetCurrentParametersAfterRangeUpdate(TriggerType triggerType, TriggerTargetType targetType,
        ITriggerParameter? plugin, ITriggerParameter? target, ITriggerParameter? timer, ITriggerParameter? extra,
        bool extraIsButtons)
    {
        StoreParameters(triggerType, targetType, plugin, target, timer, extra);

        bool isEvent = targetType is TriggerTargetType.VolumeEvent or TriggerTargetType.GlobalEvent;
        OneShotEnabled = !isEvent;

        if (extraIsButtons)
        {
            ushort selectedExtraKey = extra is TriggerParameterUshort extraParam
                ? extraParam.Key
                : (ushort)0;

            Bit1 = (selectedExtraKey & 1) != 0;
            Bit2 = (selectedExtraKey & 2) != 0;
            Bit3 = (selectedExtraKey & 4) != 0;
            Bit4 = (selectedExtraKey & 8) != 0;
            Bit5 = (selectedExtraKey & 16) != 0;
            OneShot = (selectedExtraKey & 32) != 0;
        }

        UpdateScriptExport();
    }

    /// <summary>
    /// Loads the code bits and the one-shot flag from <paramref name="trigger"/>.
    /// </summary>
    public void LoadTrigger(TriggerInstance trigger)
    {
        Bit1 = (trigger.CodeBits & (1 << 0)) != 0;
        Bit2 = (trigger.CodeBits & (1 << 1)) != 0;
        Bit3 = (trigger.CodeBits & (1 << 2)) != 0;
        Bit4 = (trigger.CodeBits & (1 << 3)) != 0;
        Bit5 = (trigger.CodeBits & (1 << 4)) != 0;
        OneShot = trigger.OneShot;
    }

    /// <summary>
    /// Allocates new script IDs for the current parameters if they are missing (the NG engines only).
    /// </summary>
    public void AllocateNewScriptIds()
    {
        if (!_level.Settings.Engine.Objects.HasScriptIds)
            return;

        if (_target is IHasScriptID target && !target.ScriptId.HasValue)
            target.AllocateNewScriptId();

        if (_timer is IHasScriptID timer && !timer.ScriptId.HasValue)
            timer.AllocateNewScriptId();

        if (_extra is IHasScriptID extra && !extra.ScriptId.HasValue)
            extra.AllocateNewScriptId();
    }

    private void StoreParameters(TriggerType triggerType, TriggerTargetType targetType,
        ITriggerParameter? plugin, ITriggerParameter? target, ITriggerParameter? timer, ITriggerParameter? extra)
    {
        _currentTriggerType = triggerType;
        _currentTargetType = targetType;
        _plugin = plugin;
        _target = target;
        _timer = timer;
        _extra = extra;
    }

    #endregion State pushed in by the view

    #region Trigger assembly

    private byte CodeBits
    {
        get
        {
            byte b = 0;

            if (Bit1)
                b |= 1 << 0;

            if (Bit2)
                b |= 1 << 1;

            if (Bit3)
                b |= 1 << 2;

            if (Bit4)
                b |= 1 << 3;

            if (Bit5)
                b |= 1 << 4;

            return b;
        }
    }

    private TriggerInstance MakeTestTrigger() => new(new RectangleInt2())
    {
        TriggerType = _currentTriggerType,
        TargetType = _currentTargetType,
        Plugin = _plugin,
        Target = _target,
        Timer = _timer,
        Extra = _extra,
        CodeBits = CodeBits,
        OneShot = OneShot
    };

    private void UpdateScriptExport()
    {
        if (!HasScriptText)
        {
            ScriptEnabled = false;
            CopyAsAnimcommandEnabled = false;
            return;
        }

        TriggerInstance trigger = MakeTestTrigger();

        try
        {
            // These two are asked first, because they are common while the fields change, and an exception on each change makes the window slow.
            if (!NgParameterInfo.IsScriptTrigger(trigger))
            {
                ShowNoScript("ScriptNotSupported");
                return;
            }

            if (!NgParameterInfo.TriggerIsValid(_level.Settings, trigger))
            {
                ShowNoScript("ScriptCheckAllFields");
                return;
            }

            ScriptText = NgParameterInfo.ExportToScriptTrigger(_level, trigger, null);
            _scriptWithComments = NgParameterInfo.ExportToScriptTrigger(_level, trigger, null, true);
            ScriptEnabled = true;
            CopyAsAnimcommandEnabled = _currentTargetType is not TriggerTargetType.ParameterNg and not TriggerTargetType.ActionNg;
        }
        catch (NgParameterInfo.ExceptionScriptIdMissing)
        {
            ShowNoScript("ScriptClickToGenerate");
        }
        catch (Exception exc)
        {
            ShowNoScript("ScriptCheckAllFields");
            _logger.Debug(exc, "\"ExportToScriptTrigger\" failed.");
        }
    }

    private void ShowNoScript(string reasonKey)
    {
        ScriptText = _localizationService[reasonKey];
        _scriptWithComments = null;
        ScriptEnabled = false;
        CopyAsAnimcommandEnabled = false;
    }

    #endregion Trigger assembly

    #region Relay Commands

    [RelayCommand]
    private void Confirm()
    {
        if (!NgParameterInfo.TriggerIsValid(_level.Settings, MakeTestTrigger()))
        {
            // Ask with OK and Cancel and a warning icon.
            var choice = UserDialogs.Show(WPFUtils.GetWindowOwner(), _localizationService["TriggerInvalidMessage"],
                _localizationService["TriggerInvalidTitle"], MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);

            if (choice != MessageBoxOutcome.OK)
                return;
        }

        _trigger.TriggerType = _currentTriggerType;
        _trigger.TargetType = _currentTargetType;
        _trigger.Plugin = _plugin;
        _trigger.Target = _target;
        _trigger.Timer = _timer;
        _trigger.Extra = _extra;
        _trigger.CodeBits = CodeBits;
        _trigger.OneShot = OneShot;

        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);

    [RelayCommand]
    private void CopyToClipboard()
    {
        if (ScriptText.Length > 0)
            ClipboardText.TrySetText(ScriptText);
    }

    [RelayCommand]
    private void CopyWithComments()
    {
        if (!string.IsNullOrEmpty(_scriptWithComments))
            ClipboardText.TrySetText(_scriptWithComments);
    }

    [RelayCommand]
    private async Task CopyAsAnimcommandAsync()
    {
        var frameVm = new InputBoxWindowViewModel(
            title: _localizationService["AnimcommandFrameTitle"],
            label: _localizationService["AnimcommandFrameLabel"],
            initialValue: "-1");

        bool confirmed = await _dialogService.ShowDialogAsync(this, frameVm);

        if (!confirmed || !int.TryParse(frameVm.Value, out int frame) || frame < -1 || frame > 254)
        {
            if (frameVm.DialogResult == true)
                _messageService.ShowError(_localizationService["AnimcommandFrameInvalidMessage"]);
            return;
        }

        string result = NgParameterInfo.ExportToScriptTrigger(_level, MakeTestTrigger(), frame);

        if (string.IsNullOrEmpty(result))
            return;

        var outVm = new InputBoxWindowViewModel(
            title: _localizationService["AnimcommandExportTitle"],
            label: _localizationService["AnimcommandExportLabel"],
            initialValue: result);

        await _dialogService.ShowDialogAsync(this, outVm);
    }

    [RelayCommand]
    private async Task SearchTriggerAsync()
    {
        var inputVm = new InputBoxWindowViewModel(
            title: _localizationService["ImportTriggerTitle"],
            label: _localizationService["ImportTriggerLabel"]);

        if (!await _dialogService.ShowDialogAsync(this, inputVm))
            return;

        var imported = NgParameterInfo.ImportFromScriptTrigger(_level, inputVm.Value);

        if (imported is null)
        {
            _messageService.ShowError(_localizationService["ImportTriggerInvalidMessage"]);
            return;
        }

        TriggerImported?.Invoke(imported);
    }

    #endregion Relay Commands
}
