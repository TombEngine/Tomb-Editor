using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The agent settings of one tool in an Options window: the master switch, auto mode and the commands an agent may reach, edited as a draft until Apply.
/// </summary>
/// <remarks>
/// <para>
/// The draft is written as the changes of the user, not as a whole: a value the user left alone keeps what the file holds when Apply writes, so a switch that another window
/// or the AI agents page changed meanwhile is not written back. The write is the user's request (<see cref="AgentBridgeUserRequest"/>), so a start of the bridge that fails
/// is shown.
/// </para>
/// <para>
/// A model of a tool whose commands this process does not know (another tool, on the AI agents page) has no permissions and edits the switch and auto mode only. A reset
/// to the defaults drops every command choice of the tool all the same, also the ones of commands that this process does not know.
/// </para>
/// </remarks>
public sealed partial class AgentToolOptionsViewModel : ObservableObject
{
    private readonly SuiteAgentSettingsStore _settings;
    private readonly AgentPermissionSet _permissions;
    private readonly AgentBridgeUserRequest? _request;
    private readonly ILocalizationService _localization;
    private readonly Func<string, bool> _copyText;

    private AgentToolSettings _baseline;
    private bool _isReset;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSetupMessage))]
    private string _setupMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges))]
    private bool _isEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges))]
    private bool _isAutoMode;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentToolOptionsViewModel"/> class with the values of the settings file.
    /// </summary>
    /// <param name="settings">The suite settings file of the agents.</param>
    /// <param name="tool">The tool.</param>
    /// <param name="permissions">The commands of the tool an agent can reach, or <see cref="AgentPermissionSet.Empty"/> for a tool this process does not run.</param>
    /// <param name="localization">
    /// An instance of the localization service for this model alone: the model keys it to <c>AgentToolOptions</c> of <c>TombLib.json</c>, which changes the instance.
    /// </param>
    /// <param name="request">Marks the write of Apply as the user's request, or <see langword="null"/>.</param>
    /// <param name="copyText">Puts the setup text on the clipboard, or <see langword="null"/> for <see cref="AgentSetupClipboard.TryCopy"/>.</param>
    public AgentToolOptionsViewModel(
        SuiteAgentSettingsStore settings,
        AgentTool tool,
        AgentPermissionSet permissions,
        ILocalizationService localization,
        AgentBridgeUserRequest? request = null,
        Func<string, bool>? copyText = null)
    {
        _settings = settings;
        _copyText = copyText ?? AgentSetupClipboard.TryCopy;
        _permissions = permissions;
        _request = request;
        _localization = localization.WithKeysFor(this);

        Tool = tool;
        _baseline = settings.Get(tool.Id);
        UnavailableText = tool.IsAvailable ? string.Empty : _localization.Format("Unavailable", tool.DisplayName);

        Show(_baseline);
    }

    /// <summary>Gets the tool.</summary>
    public AgentTool Tool { get; }

    /// <summary>Gets the name of the tool.</summary>
    public string ToolName => Tool.DisplayName;

    /// <summary>Gets a value indicating whether the switch of the tool can be turned on: a tool that does not start its bridge yet keeps its switch off.</summary>
    public bool CanEnable => Tool.IsAvailable;

    /// <summary>Gets the sentence that says why the switch cannot be turned on, or an empty text.</summary>
    public string UnavailableText { get; }

    /// <summary>Gets a value indicating whether <see cref="UnavailableText"/> has something to say.</summary>
    public bool HasUnavailableText => UnavailableText.Length > 0;

    /// <summary>Gets the text of the master switch, which names the tool.</summary>
    public string SwitchText => _localization.Format("Switch", Tool.DisplayName);

    /// <summary>Gets the text of the check box of auto mode.</summary>
    public string AutoModeText => _localization["AutoMode"];

    /// <summary>Gets the commands an agent may reach, each with the check box of the user.</summary>
    public IReadOnlyList<AgentPermissionItemViewModel> Permissions { get; private set; } = [];

    /// <summary>Gets a value indicating whether the list of commands has anything to show.</summary>
    public bool HasPermissions => Permissions.Count > 0;

    /// <summary>Gets the title of the list of commands.</summary>
    public string PermissionsHeader => _localization.Format("PermissionsHeader", Tool.DisplayName);

    /// <summary>Gets a value indicating whether <see cref="SetupMessage"/> has something to say about the last copy of the setup.</summary>
    public bool HasSetupMessage => SetupMessage.Length > 0;

    /// <summary>Gets a value indicating whether the draft differs from the settings it was read from.</summary>
    public bool HasChanges => !CreateDraft().HasSameValues(_baseline);

    /// <summary>
    /// Writes the changes of the user to the settings file, and reads the result back.
    /// </summary>
    /// <returns>Why nothing was written, as a sentence for the user, or <see langword="null"/> when the changes are written or there were none.</returns>
    public string? Apply()
    {
        AgentToolSettings baseline = _baseline;
        AgentToolSettings draft = CreateDraft();
        bool isReset = _isReset;

        if (draft.HasSameValues(baseline))
            return null;

        AgentSettingsWriteResult result;

        using (_request?.Begin())
            result = _settings.Update(Tool.Id, current => Merge(baseline, draft, current, isReset));

        if (!result.IsSaved)
            return _localization.Format("NotSaved", Tool.DisplayName, result.Reason ?? string.Empty);

        _baseline = _settings.Get(Tool.Id);
        _isReset = false;
        Show(_baseline);

        return null;
    }

    /// <summary>Drops the draft and shows what the settings file holds.</summary>
    public void Cancel()
    {
        _baseline = _settings.Get(Tool.Id);
        _isReset = false;
        Show(_baseline);
    }

    /// <summary>
    /// Puts the draft to the defaults: the switch and auto mode off, and every command at its recommendation, including the commands this model does not list. Apply writes it.
    /// </summary>
    public void ResetToDefaults()
    {
        Show(AgentToolSettings.Off);
        _isReset = true;
        OnPropertyChanged(nameof(HasChanges));
    }

    /// <summary>Puts every command of the draft to its recommendation; the switch and auto mode stay. Apply writes it.</summary>
    [RelayCommand]
    private void UseRecommended()
    {
        foreach (AgentPermissionItemViewModel item in Permissions)
            item.IsAllowed = item.Permission.IsRecommended;
    }

    /// <summary>
    /// Puts the configuration entries of every tool of the suite on the clipboard, for the configuration file of an agent. It acts at once, not on Apply.
    /// </summary>
    [RelayCommand]
    private void CopySetup()
        => SetupMessage = _copyText(AgentSetupClipboard.CreateText()) ? _localization["SetupCopied"] : _localization["SetupNotCopied"];

    partial void OnIsEnabledChanged(bool value)
    {
        if (value && !CanEnable)
            IsEnabled = false;
    }

    // Applies only what the user changed in the window onto the settings in the file, so a value that changed elsewhere meanwhile and that the user left alone is kept. A
    // reset drops every command choice in the file, so the choices the user made after it count against the recommendations.
    private AgentToolSettings Merge(AgentToolSettings baseline, AgentToolSettings draft, AgentToolSettings current, bool isReset)
    {
        AgentToolSettings merged = isReset ? current.WithRecommendedCommands() : current;
        AgentToolSettings commandsBaseline = isReset ? baseline.WithRecommendedCommands() : baseline;

        if (draft.Enabled != baseline.Enabled)
            merged = merged with { Enabled = draft.Enabled };

        if (draft.AutoMode != baseline.AutoMode)
            merged = merged with { AutoMode = draft.AutoMode };

        foreach (AgentPermission permission in _permissions.Permissions)
        {
            bool allowed = AgentPermissionSet.IsAllowed(draft, permission);

            if (allowed != AgentPermissionSet.IsAllowed(commandsBaseline, permission))
                merged = merged.WithCommand(permission, allowed);
        }

        return merged;
    }

    private AgentToolSettings CreateDraft()
    {
        AgentToolSettings start = _isReset ? _baseline.WithRecommendedCommands() : _baseline;
        AgentToolSettings draft = start with { Enabled = IsEnabled, AutoMode = IsAutoMode };

        foreach (AgentPermissionItemViewModel item in Permissions)
            draft = draft.WithCommand(item.Permission, item.IsAllowed);

        return draft;
    }

    private void Show(AgentToolSettings settings)
    {
        foreach (AgentPermissionItemViewModel item in Permissions)
            item.PropertyChanged -= HandlePermissionChanged;

        IsEnabled = settings.Enabled && CanEnable;
        IsAutoMode = settings.AutoMode;
        Permissions = [.. _permissions.Permissions.Select(permission => new AgentPermissionItemViewModel(permission, AgentPermissionSet.IsAllowed(settings, permission), _localization))];

        foreach (AgentPermissionItemViewModel item in Permissions)
            item.PropertyChanged += HandlePermissionChanged;

        OnPropertyChanged(nameof(Permissions));
        OnPropertyChanged(nameof(HasPermissions));
        OnPropertyChanged(nameof(HasChanges));
    }

    private void HandlePermissionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AgentPermissionItemViewModel.IsAllowed))
            OnPropertyChanged(nameof(HasChanges));
    }
}
