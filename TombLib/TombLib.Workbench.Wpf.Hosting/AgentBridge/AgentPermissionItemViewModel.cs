using System;
using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// One command in "Customize what Auto allows": its title, what it does, whether Auto runs it without asking by default, and the check box of the user.
/// </summary>
public sealed partial class AgentPermissionItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isAllowedInAuto;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentPermissionItemViewModel"/> class.
    /// </summary>
    /// <param name="permission">The command.</param>
    /// <param name="isAllowedInAuto">Whether the settings let Auto run it without asking now.</param>
    /// <param name="localization">The texts of the list, keyed to the options of a tool.</param>
    public AgentPermissionItemViewModel(AgentPermission permission, bool isAllowedInAuto, ILocalizationService localization)
    {
        Permission = permission;
        _isAllowedInAuto = isAllowedInAuto;

        RecommendationText = permission.IsRecommended ? localization["Recommended"] : localization["AsksByDefault"];
        ToolTipText = string.IsNullOrWhiteSpace(permission.Description)
            ? permission.CommandId
            : permission.Description + Environment.NewLine + permission.CommandId;
    }

    /// <summary>Gets the command.</summary>
    public AgentPermission Permission { get; }

    /// <summary>Gets the title of the command.</summary>
    public string Title => Permission.Title;

    /// <summary>Gets whether Auto runs the command without asking when the user made no choice, as a word.</summary>
    public string RecommendationText { get; }

    /// <summary>Gets what the command does and its id, for the tooltip.</summary>
    public string ToolTipText { get; }
}
