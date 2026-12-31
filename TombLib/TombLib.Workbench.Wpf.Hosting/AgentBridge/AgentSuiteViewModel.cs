using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The Agents page: every tool of the suite with the same control as in its own options (the switch, the mode and Advanced), and the one Copy agent setup that writes
/// the entries of all tools at once.
/// </summary>
/// <remarks>
/// Each tool is a draft of its own (<see cref="AgentToolOptionsViewModel"/>), written by Apply as the changes of the user, so a tool that runs while the page is open follows
/// the switch and the mode through the shared settings file. What Auto allows of a tool that another program serves is customized in the options of that program, because
/// only it knows the commands.
/// </remarks>
public sealed class AgentSuiteViewModel : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentSuiteViewModel"/> class.
    /// </summary>
    /// <param name="settings">The suite settings file of the agents.</param>
    /// <param name="homeTool">The tool that shows the page.</param>
    /// <param name="permissions">The tools that the program serves, the home tool among them, each with its commands; the other tools show their switches and modes only.</param>
    /// <param name="createLocalization">Makes an instance of the localization service for each model, which keys it to its own texts.</param>
    /// <param name="request">Marks the writes of Apply as the user's request, or <see langword="null"/>.</param>
    /// <param name="copyText">Puts the setup text on the clipboard, or <see langword="null"/> for <see cref="ClipboardText.TrySetText"/>.</param>
    public AgentSuiteViewModel(
        SuiteAgentSettingsStore settings,
        AgentTool homeTool,
        IReadOnlyList<AgentToolPermissions> permissions,
        Func<ILocalizationService> createLocalization,
        AgentBridgeUserRequest? request = null,
        Func<string, bool>? copyText = null)
    {
        Tools = [.. AgentTools.All.Select(tool => new AgentToolOptionsViewModel(
            settings,
            tool,
            permissions.FirstOrDefault(served => string.Equals(served.Tool.Id, tool.Id, StringComparison.Ordinal))?.Permissions ?? AgentPermissionSet.Empty,
            createLocalization(),
            request,
            copyText))];

        HomeTool = Tools.First(tool => string.Equals(tool.Tool.Id, homeTool.Id, StringComparison.Ordinal));

        foreach (AgentToolOptionsViewModel tool in Tools)
            tool.PropertyChanged += HandleToolChanged;
    }

    /// <summary>Gets every tool of the suite, in the order of the page.</summary>
    public IReadOnlyList<AgentToolOptionsViewModel> Tools { get; }

    /// <summary>Gets the tool that shows the page, whose model copies the setup of the suite.</summary>
    public AgentToolOptionsViewModel HomeTool { get; }

    /// <summary>Gets a value indicating whether a tool holds changes that Apply would write.</summary>
    public bool HasChanges => Tools.Any(static tool => tool.HasChanges);

    /// <summary>
    /// Writes the changes of every tool.
    /// </summary>
    /// <returns>Why something was not written, as sentences for the user, or <see langword="null"/> when everything is written.</returns>
    public string? Apply()
    {
        string[] failures = [.. Tools.Select(static tool => tool.Apply()).OfType<string>()];

        return failures.Length == 0 ? null : string.Join(Environment.NewLine, failures);
    }

    /// <summary>Drops the drafts of every tool.</summary>
    public void Cancel()
    {
        foreach (AgentToolOptionsViewModel tool in Tools)
            tool.Cancel();
    }

    /// <summary>
    /// Puts every tool to the defaults in the drafts: the switches off, the modes Auto, and the choices about Auto of every tool dropped, those of the other tools too. Apply
    /// writes them.
    /// </summary>
    public void ResetToDefaults()
    {
        foreach (AgentToolOptionsViewModel tool in Tools)
            tool.ResetToDefaults();
    }

    private void HandleToolChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AgentToolOptionsViewModel.HasChanges))
            OnPropertyChanged(nameof(HasChanges));
    }
}
