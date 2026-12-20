using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// One command in the list of what an agent may reach: its title, what it does, whether it is recommended, and the check box of the user.
/// </summary>
public sealed partial class AgentPermissionItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isAllowed;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentPermissionItemViewModel"/> class.
    /// </summary>
    /// <param name="permission">The command.</param>
    /// <param name="isAllowed">Whether the settings allow it now.</param>
    /// <param name="localization">The texts of the list, keyed to the list.</param>
    public AgentPermissionItemViewModel(AgentPermission permission, bool isAllowed, ILocalizationService localization)
    {
        Permission = permission;
        _isAllowed = isAllowed;

        KindText = permission.Kind is CommandKind.Query ? localization["KindQuery"] : localization["KindAction"];
        RecommendationText = permission.IsRecommended ? localization["Recommended"] : localization["OffByDefault"];
        ToolTipText = string.IsNullOrWhiteSpace(permission.Description)
            ? permission.CommandId
            : permission.Description + Environment.NewLine + permission.CommandId;
    }

    /// <summary>Gets the command.</summary>
    public AgentPermission Permission { get; }

    /// <summary>Gets the title of the command.</summary>
    public string Title => Permission.Title;

    /// <summary>Gets whether the command reads or changes, as a word.</summary>
    public string KindText { get; }

    /// <summary>Gets whether the command is on without a choice of the user, as a word.</summary>
    public string RecommendationText { get; }

    /// <summary>Gets what the command does and its id, for the tooltip.</summary>
    public string ToolTipText { get; }
}
