#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.DockableViews;
using TombEditor.LevelProblems;
using TombEditor.Notifications;
using TombEditor.Sessions;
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
/// the list has only the first rows of each (<see cref="MaxRowsPerCheck"/>), and <see cref="LimitNote"/> says so.
/// </summary>
internal sealed partial class LevelProblemsViewModel : ObservableObject
{
    /// <summary>The number of rows that one check has at most while no check is chosen.</summary>
    public const int MaxRowsPerCheck = 25;

    private readonly ViewMessages _messages;
    private readonly ICurrent<ILevelProblemList> _problems;
    private readonly ICurrent<LevelProblemNavigation> _navigation;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _localization;

    private IReadOnlyList<LevelFinding>? _findings;
    private bool _isRebuilding;

    // A new collection for each list, never changed. It is an observable one because WPF keeps every other kind for a while after it was replaced, and with it the level that was closed.
    [ObservableProperty] private ObservableCollection<LevelProblemRow> _rows = [];
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(GoToCommand))] private LevelProblemRow? _selectedRow;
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

    /// <summary>Gets the command that checks the level.</summary>
    public ICommand CheckLevelCommand { get; }

    /// <summary>Ends the panel.</summary>
    public void Cleanup()
        => _messages.Stop(this);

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

        foreach (LevelProblemRow old in Rows)
            old.Forget();

        // The groups gather the severities that one check gives.
        Rows = new ObservableCollection<LevelProblemRow>(rows.OrderBy(static row => row.Severity));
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

        if (!_navigation.Value.GoTo(finding))
            _notifications.Notify(_localization.Format("~TombEditor.LevelProblems.RoomIsGone", row.Room), PopupType.Warning);
    }
}
