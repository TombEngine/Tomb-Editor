using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Commands;
using System;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Icons;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The item of an extension in the status bar, as the bar and the menu of the ones without room show it. It stays the same object while the extension changes it.
/// </summary>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="icons">Loads the symbols.</param>
/// <param name="host">Knows the state of the commands.</param>
/// <param name="getCommand">Gets the command that a click runs, by its id.</param>
/// <param name="text">The language of the user.</param>
public sealed partial class ExtensionStatusItemViewModel(
    ExtensionCommands commands, ExtensionIcons icons, CommandHost host, Func<string, ICommand> getCommand, ILocalizationService text) : ObservableObject
{
    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private StatusItemState _state;

    [ObservableProperty]
    private ImageSource? _icon;

    [ObservableProperty]
    private bool _hasCommand;

    [ObservableProperty]
    private string _accessibleName = string.Empty;

    private ExtensionStatusItem? _item;
    private string? _commandId;

    /// <summary>Gets whether a click would run the command now. One without a command has nothing that could be in the way.</summary>
    public bool IsAvailable
    {
        get
        {
            if (_commandId is null)
                return true;

            // An extension does not have to say when the state of a command changes, so it is read when somebody wants to know.
            host.RaiseCommandStateChanged(_commandId);

            return getCommand(_commandId).CanExecute(null);
        }
    }

    /// <summary>
    /// Shows what the extension says now.
    /// </summary>
    /// <param name="item">The item.</param>
    public void Show(ExtensionStatusItem item)
    {
        if (_item == item)
            return;

        _item = item;
        _commandId = commands.All.FirstOrDefault(entry => entry.Extension == item.Extension && entry.Command == item.Item.Command)?.Id;

        // The bar has one line.
        Text = item.Item.Text.ReplaceLineEndings(" ").Trim();
        State = item.Item.State;
        HasCommand = _commandId is not null;

        // The color alone would not tell everybody that something is wrong.
        Icon = State switch
        {
            StatusItemState.Warning => IconSources.LoadLive("General/severity-warning"),
            StatusItemState.Error => IconSources.LoadLive("General/severity-error"),
            _ => item.Item.Icon is { } file ? icons.Find(item.Extension, file) : null
        };

        AccessibleName = text.Format(State switch
        {
            StatusItemState.Warning => "~TombLib.Extensions.StatusItemWarning",
            StatusItemState.Error => "~TombLib.Extensions.StatusItemError",
            _ => "~TombLib.Extensions.StatusItem"
        }, item.Extension.Manifest.Name, Text);
    }

    /// <summary>
    /// Gets the lines of the tooltip: the extension, the whole text, what the extension adds, and why a click would do nothing now.
    /// </summary>
    /// <returns>The text.</returns>
    public string DescribeToolTip()
    {
        string? reason = _commandId is not null && !IsAvailable && host.Catalog.TryGetDescriptor(_commandId, out CommandDescriptor? descriptor) ? descriptor.GetUnavailableReason() : null;

        return string.Join(Environment.NewLine, new[] { _item?.Extension.Manifest.Name, Text, _item?.Item.ToolTip, reason }.Where(static line => !string.IsNullOrWhiteSpace(line)));
    }

    /// <summary>
    /// Runs the command of the item.
    /// </summary>
    /// <returns><see langword="false"/> when the command cannot run now, which <see cref="DescribeToolTip"/> explains.</returns>
    public bool Run()
    {
        if (!IsAvailable)
            return false;

        if (_commandId is not null)
            getCommand(_commandId).Execute(null);

        return true;
    }
}
