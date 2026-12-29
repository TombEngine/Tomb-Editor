#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using TombLib.Updates;
using TombLib.Utils;

namespace TombLib.WPF.Dialogs.Licenses;

/// <summary>The table with the components of other authors that one program uses.</summary>
public sealed partial class ShippedComponentsViewModel : ObservableObject
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly ShippedComponentList? _list;
    private readonly Action<ShippedComponentItemViewModel, string> _showText;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadLicenseCommand), nameof(OpenWebsiteCommand))]
    private ShippedComponentItemViewModel? _selectedItem;

    /// <summary>Initializes a new instance of the <see cref="ShippedComponentsViewModel"/> class.</summary>
    /// <param name="app">The program whose components are listed.</param>
    /// <param name="folder">The folder with the list and the texts.</param>
    /// <param name="showText">Shows the full text of the license of a row.</param>
    public ShippedComponentsViewModel(SuiteApp app, string folder, Action<ShippedComponentItemViewModel, string> showText)
    {
        _showText = showText;

        try
        {
            _list = ShippedComponentList.Load(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            s_logger.Warn(exception, "The list of the licenses could not be read.");
        }

        string notStated = AppLocalization.Instance["TombLib.Licenses.NotStated"];

        Items = [.. (_list?.GetComponentsOf(app) ?? []).Select(component => new ShippedComponentItemViewModel(component, notStated))];
        SelectedItem = Items.FirstOrDefault();
    }

    /// <summary>Gets the rows.</summary>
    public IReadOnlyList<ShippedComponentItemViewModel> Items { get; }

    /// <summary>Gets a value indicating whether the list could not be read.</summary>
    public bool IsUnreadable => _list is null;

    private bool CanReadLicense() => SelectedItem is { Component.Texts.Count: > 0 };

    /// <summary>Shows the full text of the license of the selected row.</summary>
    [RelayCommand(CanExecute = nameof(CanReadLicense))]
    private void ReadLicense()
    {
        if (_list is null || SelectedItem is not { } item)
            return;

        string text;

        try
        {
            text = _list.ReadText(item.Component);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The license of '{0}' could not be read.", item.Component.Name);
            text = AppLocalization.Instance["TombLib.Licenses.Unreadable"];
        }

        _showText(item, text);
    }

    private bool CanOpenWebsite() => SelectedItem is { Component.Link: not null };

    /// <summary>Opens the website of the selected row in the browser.</summary>
    [RelayCommand(CanExecute = nameof(CanOpenWebsite))]
    private void OpenWebsite()
    {
        if (SelectedItem?.Component.Link is not { } link)
            return;

        try
        {
            ShellLauncher.Open(link);
        }
        catch (Exception exception) when (exception is Win32Exception or IOException)
        {
            s_logger.Warn(exception, "The link '{0}' could not be opened.", link);
        }
    }
}
