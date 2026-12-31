using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>The row of an option with a list of check boxes. It has no entries before <see cref="LoadEntries"/>, and keeps its value all the same.</summary>
/// <param name="option">The option.</param>
public sealed partial class CheckListOptionRow(CheckListOption option) : ExtensionOptionRow(option)
{
    /// <summary>The number of entries from which on the list has a search box.</summary>
    internal const int SearchableCount = 15;

    // The choices that the check boxes began with. The ones of entries that are not in the list stay in the value.
    private CheckListValue _given = option.Default;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearch))]
    private IReadOnlyList<CheckListEntryRow> _entries = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNothingShown))]
    private IReadOnlyList<CheckListEntryRow> _shownEntries = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem), nameof(IsNothingShown))]
    private string _problem = string.Empty;

    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>Gets a value indicating whether the list is long enough to search in it.</summary>
    public bool HasSearch => Entries.Count >= SearchableCount;

    /// <summary>Gets a value indicating whether the extension failed to give its entries, with the reason in <see cref="Problem"/>.</summary>
    public bool HasProblem => Problem.Length > 0;

    /// <summary>Gets a value indicating whether there is nothing to check: the list is empty, or the search finds nothing.</summary>
    public bool IsNothingShown => ShownEntries.Count == 0 && !HasProblem;

    /// <inheritdoc />
    public override object Value
    {
        get
        {
            Dictionary<string, bool> changed = _given.Changed.ToDictionary();

            foreach (CheckListEntryRow row in Entries)
            {
                if (row.IsChecked == row.Entry.IsChecked)
                    changed.Remove(row.Entry.Name);
                else
                    changed[row.Entry.Name] = row.IsChecked;
            }

            return new CheckListValue(changed);
        }

        set
        {
            _given = (CheckListValue)value;

            foreach (CheckListEntryRow row in Entries)
                row.IsChecked = _given.IsChecked(row.Entry);
        }
    }

    /// <summary>
    /// Asks the extension for the entries. What the user has checked stays.
    /// </summary>
    public void LoadEntries()
    {
        object value = Value;
        bool isChanged = IsChanged;

        // The code of an extension can throw anything, and the other options have to be shown all the same.
        try
        {
            Entries = [.. option.GetEntries().DistinctBy(static entry => entry.Name).Select(static entry => new CheckListEntryRow(entry))];
            Problem = string.Empty;
        }
        catch (Exception exception)
        {
            Entries = [];
            Problem = exception.Message;
        }

        Value = value;
        ShowMatches();

        if (!isChanged)
            KeepAsStored();
    }

    partial void OnSearchTextChanged(string value)
        => ShowMatches();

    private void ShowMatches()
    {
        string text = HasSearch ? SearchText.Trim() : string.Empty;

        ShownEntries = text.Length == 0 ? Entries : [.. Entries.Where(row => row.Entry.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase))];
    }

    /// <summary>Checks the entries that are shown, so a search picks the ones to check.</summary>
    [RelayCommand]
    private void SelectAll()
        => CheckShown(true);

    /// <summary>Unchecks the entries that are shown.</summary>
    [RelayCommand]
    private void SelectNone()
        => CheckShown(false);

    private void CheckShown(bool isChecked)
    {
        foreach (CheckListEntryRow row in ShownEntries)
            row.IsChecked = isChecked;
    }
}

/// <summary>One check box of a <see cref="CheckListOptionRow"/>.</summary>
/// <param name="entry">The entry.</param>
public sealed partial class CheckListEntryRow(CheckListEntry entry) : ObservableObject
{
    [ObservableProperty]
    private bool _isChecked = entry.IsChecked;

    /// <summary>Gets the entry.</summary>
    public CheckListEntry Entry => entry;
}
