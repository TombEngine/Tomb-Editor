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
using TombEditor.ExtensionHosting;
using TombEditor.Features.DockableViews;
using TombEditor.LevelProblems;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;
using TombLib.WPF;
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
/// again when the level is checked again or a filter changes. Several problems of one kind that a check of an extension finds in a room are told apart by their words and their first place. A problem whose message is ignored in the level or in its room (<see cref="IgnoredFindingEdits"/>) is left out and not counted, unless
/// <see cref="ShowIgnored"/> is on.
/// </remarks>
internal sealed partial class LevelProblemsViewModel : ObservableObject
{
    /// <summary>The number of rows that one check has at most while no check is chosen.</summary>
    public const int MaxRowsPerCheck = 25;

    private readonly ViewMessages _messages;
    private readonly ICurrent<ILevelProblemList> _problems;
    private readonly ICurrent<LevelProblemNavigation> _navigation;
    private readonly ICurrent<IgnoredFindingEdits> _edits;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _localization;

    private readonly HashSet<ExpansionKey> _expanded = [];

    // Only while its checks run. The level can be closed without another one that tells of it.
    private ILevelProblemList? _checkedNow;

    private IReadOnlyList<LevelFinding>? _findings;
    private IgnoredFinding?[] _ignored = [];
    private List<LevelProblemRow> _problemRows = [];
    private IReadOnlyList<LevelProblemRow> _selectedRows = [];
    private bool _isRebuilding;

    // A new collection for each list, which changes only where a row is expanded or collapsed. It is an observable one because WPF keeps every other kind for a while after it was replaced, and with it the level that was closed.
    [ObservableProperty] private ObservableCollection<LevelProblemRow> _rows = [];
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(GoToCommand), nameof(ExpandOrDescendCommand), nameof(CollapseOrAscendCommand))] private LevelProblemRow? _selectedRow;
    [ObservableProperty] private IReadOnlyList<LevelCheckChoice> _checks = [];
    [ObservableProperty] private LevelCheckChoice? _selectedCheck;
    [ObservableProperty] private bool _showErrors = true;
    [ObservableProperty] private bool _showWarnings = true;
    [ObservableProperty] private bool _showInformation = true;
    [ObservableProperty] private bool _showIgnored;
    [ObservableProperty] private int _errorCount;
    [ObservableProperty] private int _warningCount;
    [ObservableProperty] private int _informationCount;
    [ObservableProperty] private int _ignoredCount;
    [ObservableProperty] private string _showIgnoredText = string.Empty;
    [ObservableProperty] private bool _isChecking;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private string _ageNote = string.Empty;
    [ObservableProperty] private string _limitNote = string.Empty;
    [ObservableProperty] private string _emptyText = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="LevelProblemsViewModel"/> class, which shows the problems of the open level until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="problems">The problems of the open level.</param>
    /// <param name="navigation">Goes to the place of a problem.</param>
    /// <param name="edits">Ignores the messages of problems.</param>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="localization">The texts of the program.</param>
    /// <param name="actions">Runs the check command.</param>
    public LevelProblemsViewModel(
        ViewMessages messages,
        ICurrent<ILevelProblemList> problems,
        ICurrent<LevelProblemNavigation> navigation,
        ICurrent<IgnoredFindingEdits> edits,
        INotificationService notifications,
        ILocalizationService localization,
        IPanelActions actions)
    {
        _messages = messages;
        _problems = problems;
        _navigation = navigation;
        _edits = edits;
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

        IgnoredFinding?[] ignored = [.. (problems.Findings ?? []).Select(problems.FindIgnored)];

        // The first change after a check only makes the list outdated: the rows and the selected one stay.
        if (!ReferenceEquals(_findings, problems.Findings))
        {
            _findings = problems.Findings;
            _ignored = ignored;
            ShowFindings();
        }
        else if (!_ignored.SequenceEqual(ignored))
        {
            _ignored = ignored;
            ShowFindingsAndKeepSelection();
        }

        AgeNote = GetAgeNote(problems);
        _checkedNow = problems.Running is null ? null : problems;
        UpdateStatus();
    }

    // Why the list is not that of a check of the level as it is now.
    private string GetAgeNote(ILevelProblemList problems)
    {
        string? stopped = problems.LastEnd switch
        {
            LevelCheckEnd.Changed => _localization["~TombEditor.LevelProblems.StoppedByChange"],
            LevelCheckEnd.Stopped => _localization["~TombEditor.LevelProblems.StoppedByUser"],
            _ => null
        };

        if (stopped is not null)
            return problems.Findings is null ? stopped : stopped + " " + _localization["~TombEditor.LevelProblems.OldList"];

        return problems.IsOutdated ? _localization["~TombEditor.LevelProblems.Outdated"] : string.Empty;
    }

    /// <summary>Shows how far the checks are that run now. The view asks for it from time to time, because nothing else tells of it.</summary>
    public void UpdateStatus()
    {
        LevelCheckState? running = _checkedNow?.Running;

        if (running is not null)
        {
            string time = running.Elapsed.ToString(running.Elapsed.TotalHours < 1 ? @"m\:ss" : @"h\:mm\:ss", CultureInfo.InvariantCulture);
            string name = running.Check.Name.ToString(_localization);

            StatusText = running.Progress is null
                ? _localization.Format("~TombEditor.LevelProblems.Running", running.Number, running.Count, name, time)
                : _localization.Format("~TombEditor.LevelProblems.RunningWithProgress", running.Number, running.Count, name, running.Progress, time);
        }
        else
        {
            _checkedNow = null;
        }

        IsChecking = running is not null;
    }

    /// <summary>Stops the checks that run now.</summary>
    [RelayCommand]
    private void StopCheck()
        => _checkedNow?.Stop();

    // The next problem takes the place of a selected one that is left out, so that the user can go on through the list.
    private void ShowFindingsAndKeepSelection()
    {
        LevelProblemRow? selected = SelectedRow?.Parent ?? SelectedRow;
        LevelFinding? finding = selected?.Finding;
        int index = selected is null ? -1 : Rows.Where(static row => !row.IsPlace).ToList().IndexOf(selected);

        ShowFindings();

        LevelProblemRow[] problems = [.. Rows.Where(static row => !row.IsPlace)];

        if (index >= 0 && problems.Length > 0)
            Reach(problems.FirstOrDefault(row => ReferenceEquals(row.Finding, finding)) ?? problems[Math.Min(index, problems.Length - 1)]);
    }

    private IEnumerable<(LevelFinding Finding, IgnoredFinding? Ignored)> GetListed()
        => (_findings ?? []).Zip(_ignored).Where(found => ShowIgnored || found.Second is null);

    private void ShowFindings()
    {
        IReadOnlyList<LevelFinding> findings = _findings ?? [];

        if (_expanded.Count > 0)
            KeepExpanded(findings);

        IgnoredCount = _ignored.Count(static ignored => ignored is not null);
        ShowIgnoredText = _localization.Format("~TombEditor.LevelProblems.ShowIgnored", IgnoredCount);
        ErrorCount = Count(LevelFindingSeverity.Error);
        WarningCount = Count(LevelFindingSeverity.Warning);
        InformationCount = Count(LevelFindingSeverity.Information);

        string? chosen = SelectedCheck?.Id;

        _isRebuilding = true;
        Checks = GetChoices();
        SelectedCheck = Checks.FirstOrDefault(check => check.Id == chosen) ?? Checks[0];
        _isRebuilding = false;

        ShowRows();

        int Count(LevelFindingSeverity severity)
            => findings.Zip(_ignored).Count(found => found.First.Severity == severity && found.Second is null);
    }

    private List<LevelCheckChoice> GetChoices()
    {
        List<LevelCheckChoice> choices = [new(null, _localization["~TombEditor.LevelProblems.AllChecks"], null)];

        foreach ((string id, int count) in GetListed().CountBy(static found => found.Finding.Check))
        {
            LevelCheckEntry? check = FindCheck(id);
            string name = check?.Name.ToString(_localization) ?? id;

            choices.Add(new LevelCheckChoice(id, _localization.Format("~TombEditor.LevelProblems.CheckChoice", name, count), check?.Description?.ToString(_localization)));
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

        foreach (var found in GetListed().Where(found => IsShown(found.Finding)).GroupBy(static found => found.Finding.Check))
        {
            string name = FindCheck(found.Key)?.Name.ToString(_localization) ?? found.Key;
            int count = found.Count();

            if (chosen is null && count > MaxRowsPerCheck)
                limited.Add(_localization.Format("~TombEditor.LevelProblems.CheckChoice", name, count));

            // The ignored ones come last, so that they take no place from the others.
            rows.AddRange(found.OrderBy(static problem => problem.Ignored is not null).Take(chosen is null ? MaxRowsPerCheck : count).Select(problem => CreateRow(problem.Finding, problem.Ignored, name)));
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
            _ when !ShowIgnored && _ignored.All(static ignored => ignored is not null) => _localization["~TombEditor.LevelProblems.AllIgnored"],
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
            string room = place.Room is { } other && other != row.Finding.Room ? other.ToString() : string.Empty;

            return new LevelProblemRow(row, place, room, text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..]);
        })];
    }

    private void KeepExpanded(IReadOnlyList<LevelFinding> findings)
    {
        // A problem that is the only one of its kind stays expanded with other words and another first place, as after one of its places was corrected.
        IEnumerable<LevelFinding> single = findings
            .Where(static finding => AddedLevelChecks.IsAdded(finding.Check))
            .GroupBy(static finding => (finding.Check, finding.Id, finding.Room))
            .Where(static kind => kind.Count() == 1)
            .Select(static kind => kind.First());

        _expanded.UnionWith([.. single.Where(finding => _expanded.Any(key => key.IsOfKind(finding))).Select(ExpansionKey.Of)]);

        // A room that is gone is let go of as well.
        _expanded.IntersectWith(findings.Select(ExpansionKey.Of));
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

    private LevelCheckEntry? FindCheck(string id)
        => _problems.Value.Checks.FirstOrDefault(check => check.Id == id);

    private LevelProblemRow CreateRow(LevelFinding finding, IgnoredFinding? ignored, string checkName)
    {
        string scope = ignored is null ? string.Empty : _localization[ignored.InRoom ? "~TombEditor.LevelProblems.IgnoredInRoom" : "~TombEditor.LevelProblems.IgnoredInLevel"];
        string ignoredText = ignored is not { Note.Length: > 0 } ? scope : _localization.Format("~TombEditor.LevelProblems.IgnoredBecause", scope, ignored.Note);

        return new LevelProblemRow(
            finding,
            _localization["~TombEditor.LevelProblems.Severity." + finding.Severity],
            finding.Message.ToString(_localization),
            finding.Suggestion?.ToString(_localization),
            finding.Room?.ToString() ?? string.Empty,
            checkName,
            ignored,
            ignoredText);
    }

    partial void OnSelectedCheckChanged(LevelCheckChoice? value) => ShowRows();

    partial void OnShowErrorsChanged(bool value) => ShowRows();

    partial void OnShowWarningsChanged(bool value) => ShowRows();

    partial void OnShowInformationChanged(bool value) => ShowRows();

    // The numbers of the checks change with it.
    partial void OnShowIgnoredChanged(bool value) => ShowFindingsAndKeepSelection();

    partial void OnSelectedRowChanged(LevelProblemRow? value) => UpdateIgnoreCommands();

    /// <summary>Takes over which rows are selected besides <see cref="SelectedRow"/>, for the commands that take several.</summary>
    /// <param name="rows">All selected rows.</param>
    public void Select(IReadOnlyList<LevelProblemRow> rows)
    {
        _selectedRows = rows;
        UpdateIgnoreCommands();
    }

    private void UpdateIgnoreCommands()
    {
        IgnoreInLevelCommand.NotifyCanExecuteChanged();
        IgnoreInRoomCommand.NotifyCanExecuteChanged();
        EditNoteCommand.NotifyCanExecuteChanged();
        StopIgnoringCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsIgnoredSelected));
        OnPropertyChanged(nameof(IsOtherSelected));
    }

    /// <summary>Gets whether one of the selected problems is ignored.</summary>
    public bool IsIgnoredSelected => GetSelectedRows().Any(static row => row.IsIgnored);

    /// <summary>Gets whether one of the selected problems is not ignored.</summary>
    public bool IsOtherSelected => GetSelectedRows().Any(static row => !row.IsIgnored);

    // The rows of the selected problems. A place stands for its problem.
    private IEnumerable<LevelProblemRow> GetSelectedRows()
    {
        IReadOnlyList<LevelProblemRow> rows = SelectedRow is null ? [] : _selectedRows.Contains(SelectedRow) ? _selectedRows : [SelectedRow];

        return rows.Select(static row => row.Parent ?? row).Where(static row => row.Finding is not null).Distinct();
    }

    private LevelFinding[] GetSelectedFindings()
        => [.. GetSelectedRows().Select(static row => row.Finding!)];

    private bool CanIgnoreInLevel()
        => GetSelectedFindings().Any(finding => _edits.Value.CanIgnore(finding, inRoom: false));

    /// <summary>Ignores the messages of the selected problems in the whole level, after the user wrote why.</summary>
    [RelayCommand(CanExecute = nameof(CanIgnoreInLevel))]
    private void IgnoreInLevel()
        => Ignore(inRoom: false, "~TombEditor.LevelProblems.IgnoreInLevelTitle");

    private bool CanIgnoreInRoom()
        => GetSelectedFindings().Any(finding => _edits.Value.CanIgnore(finding, inRoom: true));

    /// <summary>Ignores the message of each selected problem in its room, after the user wrote why.</summary>
    [RelayCommand(CanExecute = nameof(CanIgnoreInRoom))]
    private void IgnoreInRoom()
        => Ignore(inRoom: true, "~TombEditor.LevelProblems.IgnoreInRoomTitle");

    private void Ignore(bool inRoom, string titleKey)
    {
        LevelFinding[] findings = GetSelectedFindings();
        string shownNote = inRoom ? _edits.Value.FindNoteInRooms(findings) : string.Empty;

        if (AskForNote(titleKey, shownNote) is { } note)
            _edits.Value.Ignore(findings, inRoom, note, shownNote);
    }

    // The selected problems can be ignored for different reasons. One text in the box would hide that and replace them all.
    private bool CanEditNote()
        => GetSelectedRows().Where(static row => row.IsIgnored).Select(static row => row.Note).Distinct().Count() == 1;

    /// <summary>Lets the user write another note for the selected ignored problems, which have the same one.</summary>
    [RelayCommand(CanExecute = nameof(CanEditNote))]
    private void EditNote()
    {
        LevelProblemRow[] rows = [.. GetSelectedRows().Where(static row => row.IsIgnored)];
        LevelFinding[] findings = [.. rows.Select(static row => row.Finding!)];

        if (AskForNote("~TombEditor.LevelProblems.EditNoteTitle", rows[0].Note) is { } note)
            _edits.Value.SetNote(findings, note);
    }

    private bool CanStopIgnoring()
        => IsIgnoredSelected;

    /// <summary>Lists the selected ignored problems again.</summary>
    [RelayCommand(CanExecute = nameof(CanStopIgnoring))]
    private void StopIgnoring()
        => _edits.Value.StopIgnoring(GetSelectedRows().Where(static row => row.IsIgnored).Select(static row => row.Finding!));

    private string? AskForNote(string titleKey, string note)
        => InputBox.Show(WPFUtils.GetWindowOwner(), _localization[titleKey], _localization["~TombEditor.LevelProblems.NoteLabel"], note, allowEmpty: true, IgnoredFindings.MaxNoteLength);

    private bool HasSelectedRow()
        => SelectedRow is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedRow))]
    private void GoTo()
    {
        // A problem of the whole level has no place.
        if (SelectedRow is not { Finding: { Room: not null } finding } row)
            return;

        if (!_navigation.Value.GoTo(finding, row.Place))
            _notifications.Notify(_localization.Format("~TombEditor.LevelProblems.RoomIsGone", row.Room.Length > 0 ? row.Room : row.Parent?.Room ?? string.Empty), PopupType.Warning);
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
            => new(finding.Check, finding.Id, finding.Room, AddedLevelChecks.IsAdded(finding.Check) ? DescribeAdded(finding) : SubjectOf(finding.Object));

        public bool IsOfKind(LevelFinding finding)
            => Check == finding.Check && Text == finding.Id && ReferenceEquals(Room, finding.Room);

        // A check of an extension can find several problems of one kind in a room, which only their words and their places tell apart.
        private static object DescribeAdded(LevelFinding finding)
            => (finding.Message.ToString(), finding.Object ?? (object?)finding.Sector);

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
