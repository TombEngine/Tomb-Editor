#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.DockableViews;
using TombEditor.LevelProblems;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.LevelProblems;

/// <summary>A choice of the filter by check: one check with its problems, or all of them.</summary>
/// <param name="Id">The id of the check, or <see langword="null"/> for all checks.</param>
/// <param name="Label">The name of the check with the number of its problems.</param>
/// <param name="Description">What the check looks for, or <see langword="null"/>.</param>
internal sealed record LevelCheckChoice(string? Id, string Label, string? Description);

/// <summary>
/// The panel of the level problems: what the last run of the checks found (<see cref="ILevelProblemList"/>), filtered by severity and by check. One check can find hundreds of places, so while no check is chosen
/// the list has only the first rows of each (<see cref="MaxRowsPerCheck"/>), and <see cref="LimitNote"/> says so. The row of a problem with several places can be expanded to a row for each of them.
/// </summary>
/// <remarks>
/// The list orders its rows itself, and not the grid, so that the rows of the places stay below the row of their problem. What was expanded is remembered by the check, the kind of the problem and the room, and is expanded
/// again when the level is checked again or a filter changes.
/// </remarks>
internal sealed partial class LevelProblemsViewModel : ObservableObject
{
    /// <summary>The number of rows that one check has at most while no check is chosen.</summary>
    public const int MaxRowsPerCheck = 25;

    private readonly ViewMessages _messages;
    private readonly ICurrent<ILevelProblemList> _problems;
    private readonly ICurrent<LevelProblemNavigation> _navigation;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _localization;

    private readonly HashSet<ExpansionKey> _expanded = [];

    private IReadOnlyList<LevelFinding>? _findings;
    private List<LevelProblemRow> _problemRows = [];
    private bool _isRebuilding;

    // A new collection for each list, which changes only where a row is expanded or collapsed. It is an observable one because WPF keeps every other kind for a while after it was replaced, and with it the level that was closed.
    [ObservableProperty] private ObservableCollection<LevelProblemRow> _rows = [];
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(GoToCommand), nameof(ExpandOrDescendCommand), nameof(CollapseOrAscendCommand))] private LevelProblemRow? _selectedRow;
    [ObservableProperty] private IReadOnlyList<LevelCheckChoice> _checks = [];
    [ObservableProperty] private LevelCheckChoice? _selectedCheck;
    [ObservableProperty] private bool _showErrors = true;
    [ObservableProperty] private bool _showWarnings = true;
    [ObservableProperty] private bool _showInformation = true;
    [ObservableProperty] private int _errorCount;
    [ObservableProperty] private int _warningCount;
    [ObservableProperty] private int _informationCount;
    [ObservableProperty] private bool _isOutdated;
    [ObservableProperty] private string _limitNote = string.Empty;
    [ObservableProperty] private string _emptyText = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="LevelProblemsViewModel"/> class, which shows the problems of the open level until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="problems">The problems of the open level.</param>
    /// <param name="navigation">Goes to the place of a problem.</param>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="localization">The texts of the program.</param>
    /// <param name="actions">Runs the check command.</param>
    public LevelProblemsViewModel(
        ViewMessages messages,
        ICurrent<ILevelProblemList> problems,
        ICurrent<LevelProblemNavigation> navigation,
        INotificationService notifications,
        ILocalizationService localization,
        IPanelActions actions)
    {
        _messages = messages;
        _problems = problems;
        _navigation = navigation;
        _notifications = notifications;
        _localization = localization;
        CheckLevelCommand = actions.GetCommand("CheckLevel");

        messages.For(this)
            .On<LevelOpenedMessage>(static (panel, _) => panel.Update())
            .On<LevelProblemsChangedMessage>(static (panel, _) => panel.Update());

        ShowFindings();
    }

    /// <summary>Raised when the keyboard went to another row, or when the row that had it is about to go: the view brings the selected row into sight and gives it the keyboard focus if the list has it.</summary>
    public event Action? SelectedRowReached;

    /// <summary>Gets the property of <see cref="LevelProblemRow"/> by which the problems are ordered, or <see langword="null"/> for their own order: the worst first, then as the checks found them.</summary>
    public string? SortProperty { get; private set; }

    /// <summary>Gets whether the order of <see cref="SortProperty"/> is reversed.</summary>
    public bool IsSortedDescending { get; private set; }

    /// <summary>Gets the command that checks the level.</summary>
    public ICommand CheckLevelCommand { get; }

    /// <summary>Ends the panel.</summary>
    public void Cleanup()
        => _messages.Stop(this);

    /// <summary>Orders the problems by a property, or the other way round when they are in this order already.</summary>
    /// <param name="property">The name of a property of <see cref="LevelProblemRow"/>.</param>
    public void SortBy(string property)
    {
        IsSortedDescending = SortProperty == property && !IsSortedDescending;
        SortProperty = property;

        LevelProblemRow? selected = SelectedRow;
        ArrangeRows();
        SelectedRow = selected;
    }

    private void Update()
    {
        ILevelProblemList problems = _problems.Value;

        // The first change after a check only makes the list outdated: the rows and the selected one stay.
        if (!ReferenceEquals(_findings, problems.Findings))
        {
            _findings = problems.Findings;
            ShowFindings();
        }

        IsOutdated = problems.IsOutdated;
    }

    private void ShowFindings()
    {
        IReadOnlyList<LevelFinding> findings = _findings ?? [];

        // A room that is gone is let go of as well.
        _expanded.IntersectWith(findings.Select(ExpansionKey.Of));

        ErrorCount = Count(LevelFindingSeverity.Error);
        WarningCount = Count(LevelFindingSeverity.Warning);
        InformationCount = Count(LevelFindingSeverity.Information);

        string? chosen = SelectedCheck?.Id;

        _isRebuilding = true;
        Checks = GetChoices(findings);
        SelectedCheck = Checks.FirstOrDefault(check => check.Id == chosen) ?? Checks[0];
        _isRebuilding = false;

        ShowRows();

        int Count(LevelFindingSeverity severity)
            => findings.Count(finding => finding.Severity == severity);
    }

    private List<LevelCheckChoice> GetChoices(IReadOnlyList<LevelFinding> findings)
    {
        List<LevelCheckChoice> choices = [new(null, _localization["~TombEditor.LevelProblems.AllChecks"], null)];

        foreach ((string id, int count) in findings.CountBy(static finding => finding.Check))
        {
            ILevelCheck? check = FindCheck(id);
            string name = check?.Name.ToString(_localization) ?? id;

            choices.Add(new LevelCheckChoice(id, _localization.Format("~TombEditor.LevelProblems.CheckChoice", name, count), check?.Description.ToString(_localization)));
        }

        return choices;
    }

    private void ShowRows()
    {
        if (_isRebuilding)
            return;

        List<LevelProblemRow> rows = [];
        List<string> limited = [];
        string? chosen = SelectedCheck?.Id;

        foreach (IGrouping<string, LevelFinding> found in (_findings ?? []).Where(IsShown).GroupBy(static finding => finding.Check))
        {
            string name = FindCheck(found.Key)?.Name.ToString(_localization) ?? found.Key;
            int count = found.Count();

            if (chosen is null && count > MaxRowsPerCheck)
                limited.Add(_localization.Format("~TombEditor.LevelProblems.CheckChoice", name, count));

            rows.AddRange(found.Take(chosen is null ? MaxRowsPerCheck : count).Select(finding => CreateRow(finding, name)));
        }

        foreach (LevelProblemRow old in _problemRows)
            old.Forget();

        // The groups gather the severities that one check gives.
        _problemRows = [.. rows.OrderBy(static row => row.Severity)];

        foreach (LevelProblemRow row in _problemRows.Where(row => row.HasPlaces && _expanded.Contains(ExpansionKey.Of(row.Finding!))))
        {
            row.Places = CreatePlaces(row);
            row.IsExpanded = true;
        }

        ArrangeRows();
        SelectedRow = null;
        LimitNote = limited.Count == 0 ? string.Empty : _localization.Format("~TombEditor.LevelProblems.LimitNote", MaxRowsPerCheck, string.Join(", ", limited));

        EmptyText = Rows.Count > 0 ? string.Empty : _findings switch
        {
            null => _localization["~TombEditor.LevelProblems.NotChecked"],
            [] => _localization["~TombEditor.LevelProblems.NoProblems"],
            _ => _localization["~TombEditor.LevelProblems.AllFiltered"]
        };

        bool IsShown(LevelFinding finding)
        {
            return (chosen is null || finding.Check == chosen) && finding.Severity switch
            {
                LevelFindingSeverity.Error => ShowErrors,
                LevelFindingSeverity.Warning => ShowWarnings,
                _ => ShowInformation
            };
        }
    }

    private void ArrangeRows()
    {
        Func<LevelProblemRow, IComparable>? key = SortProperty switch
        {
            nameof(LevelProblemRow.Severity) => static row => row.Severity,
            nameof(LevelProblemRow.Message) => static row => row.Message,
            nameof(LevelProblemRow.Room) => static row => row.Room,
            nameof(LevelProblemRow.SectorOrder) => static row => row.SectorOrder,
            nameof(LevelProblemRow.CheckName) => static row => row.CheckName,
            _ => null
        };

        IEnumerable<LevelProblemRow> ordered = key is null ? _problemRows : IsSortedDescending ? _problemRows.OrderByDescending(key) : _problemRows.OrderBy(key);

        Rows = new ObservableCollection<LevelProblemRow>(ordered.SelectMany(static row => row.Places.Prepend(row)));
    }

    private LevelProblemRow[] CreatePlaces(LevelProblemRow row)
    {
        return [.. row.Finding!.Places.Select(place =>
        {
            string text = place.Text.ToString(_localization);

            return new LevelProblemRow(row, place, text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..]);
        })];
    }

    private void SetExpanded(LevelProblemRow row, bool isExpanded)
    {
        int index = Rows.IndexOf(row);

        if (row.IsExpanded == isExpanded || row.Finding is not { } finding || index < 0)
            return;

        // The rows come and go one by one, so the list keeps its scroll position and the keyboard focus.
        if (isExpanded)
        {
            _expanded.Add(ExpansionKey.Of(finding));
            row.Places = CreatePlaces(row);

            foreach (LevelProblemRow place in row.Places)
                Rows.Insert(++index, place);
        }
        else
        {
            _expanded.Remove(ExpansionKey.Of(finding));

            if (SelectedRow?.Parent == row)
                Reach(row);

            for (int last = index + row.Places.Count; last > index; last--)
            {
                Rows[last].Forget();
                Rows.RemoveAt(last);
            }

            row.Places = [];
        }

        row.IsExpanded = isExpanded;
    }

    private void Reach(LevelProblemRow row)
    {
        SelectedRow = row;
        SelectedRowReached?.Invoke();
    }

    private ILevelCheck? FindCheck(string id)
        => _problems.Value.Checks.FirstOrDefault(check => check.Id == id);

    private LevelProblemRow CreateRow(LevelFinding finding, string checkName)
        => new(finding, _localization["~TombEditor.LevelProblems.Severity." + finding.Severity], finding.Message.ToString(_localization), finding.Suggestion?.ToString(_localization), finding.Room?.ToString() ?? string.Empty, checkName);

    partial void OnSelectedCheckChanged(LevelCheckChoice? value) => ShowRows();

    partial void OnShowErrorsChanged(bool value) => ShowRows();

    partial void OnShowWarningsChanged(bool value) => ShowRows();

    partial void OnShowInformationChanged(bool value) => ShowRows();

    private bool HasSelectedRow()
        => SelectedRow is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedRow))]
    private void GoTo()
    {
        // A problem of the whole level has no place.
        if (SelectedRow is not { Finding: { Room: not null } finding } row)
            return;

        if (!_navigation.Value.GoTo(finding, row.Place))
            _notifications.Notify(_localization.Format("~TombEditor.LevelProblems.RoomIsGone", (row.Parent ?? row).Room), PopupType.Warning);
    }

    /// <summary>Expands a row that is collapsed, and collapses one that is expanded.</summary>
    [RelayCommand]
    private void ToggleExpansion(LevelProblemRow? row)
    {
        if (row is { HasPlaces: true })
            SetExpanded(row, !row.IsExpanded);
    }

    private bool CanExpandOrDescend()
        => SelectedRow is { HasPlaces: true };

    /// <summary>The right arrow key: expands the selected row, or goes to its first place when it is expanded.</summary>
    [RelayCommand(CanExecute = nameof(CanExpandOrDescend))]
    private void ExpandOrDescend()
    {
        if (SelectedRow is not { HasPlaces: true } row)
            return;

        if (!row.IsExpanded)
            SetExpanded(row, true);
        else if (row.Places.Count > 0)
            Reach(row.Places[0]);
    }

    private bool CanCollapseOrAscend()
        => SelectedRow is { IsPlace: true } or { HasPlaces: true };

    /// <summary>The left arrow key: collapses the selected row, or goes from a place to the row of its problem.</summary>
    [RelayCommand(CanExecute = nameof(CanCollapseOrAscend))]
    private void CollapseOrAscend()
    {
        if (SelectedRow?.Parent is { } parent)
            Reach(parent);
        else if (SelectedRow is { IsExpanded: true } row)
            SetExpanded(row, false);
    }

    /// <summary>What stays the same about a problem when the level is checked again.</summary>
    private readonly record struct ExpansionKey(string Check, string? Text, Room? Room, object? Subject)
    {
        public static ExpansionKey Of(LevelFinding finding)
            => new(finding.Check, finding.Message.Format?.Key, finding.Room, SubjectOf(finding.Object));

        // A room can have the same problem with several kinds of objects and with several portals. An object itself is no key: it is only the first one of its kind, which can be deleted.
        private static object? SubjectOf(ObjectInstance? instance) => instance switch
        {
            PortalInstance portal => portal,
            ItemInstance item => item.ItemType,
            SpriteInstance sprite => (sprite.Sequence, sprite.Frame),
            _ => null
        };
    }
}
