using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.NativeIcons;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The size of one image of the icon of the launcher as the page shows it (design U01): the image at real size, or the empty cell of a size that the icon lacks.
/// </summary>
/// <param name="Size">The edge of the image in pixels.</param>
/// <param name="Pixels">The pixels, or <see langword="null"/> for a size that the icon lacks or an image that cannot be read.</param>
/// <param name="IsOptional">Whether the size is the optional 24 pixels, which the icon need not have.</param>
public sealed record IconImageViewModel(int Size, RasterImage? Pixels, bool IsOptional)
{
	/// <summary>Gets the text under the image: <c>256</c>.</summary>
	public string Label => Size.ToString(System.Globalization.CultureInfo.InvariantCulture);

	/// <summary>Gets a value indicating whether the icon lacks the size.</summary>
	public bool IsMissing => Pixels is null;
}

/// <summary>
/// The tile that imitates the Large icons view of Explorer (owner decision 2026-11-29): the 256 px image scaled down to the size that Explorer draws, labelled as scaled so that it does not read as a
/// real image of the icon. It sits after the 256 px image, so the previews run from the largest to the smallest.
/// </summary>
/// <param name="Pixels">The 256 px image.</param>
/// <param name="Size">The edge of the tile in pixels.</param>
/// <param name="Label">The text under the tile (<c>Scaled from 256 to 96 px</c>).</param>
/// <param name="Tooltip">What the tile imitates.</param>
public sealed record IconTileViewModel(RasterImage Pixels, int Size, string Label, string Tooltip);

/// <summary>
/// The Launcher icon section of the Game page (design U01, U05b): the images inside the icon of the launcher at real size, on a dark and a light surface, the check of the sizes that Windows
/// reads (256, 48, 32 and 16 px; 24 px is optional) with the fix that adds the small ones, Change Icon... and Reset to Default. The user's .ico file is checked before the launcher is
/// touched, and never changed. A change is written at once and offers Undo in the status bar.
/// </summary>
public sealed class LauncherIconSectionViewModel : GameSectionViewModel
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly GameServices _services;
	private readonly GameBusyState _busy;
	private readonly Localizer _text;
	private LauncherIconState _state = LauncherIconState.None;
	private LauncherIconCandidate? _pending;
	private IReadOnlyList<IconImageViewModel> _images = [];
	private NoticeViewModel? _notice;
	private NoticeViewModel? _error;
	private IReadOnlyList<GameProblem> _problems = [];
	private bool _isLoaded;
	private bool? _isLightSurface;

	/// <summary>
	/// Creates the section.
	/// </summary>
	/// <param name="session">The project that the section is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="busy">Whether the page writes something.</param>
	public LauncherIconSectionViewModel(ProjectSessionViewModel session, GameServices services, GameBusyState busy)
		: base(GameSectionIds.Icon, services.Text, "TombIDE.Shell.Game.Icon.")
	{
		_session = session;
		_services = services;
		_busy = busy;
		_text = services.Text;

		ChangeCommand = new AsyncRelayCommand(ChangeAsync, CanChange);
		ResetCommand = new AsyncRelayCommand(ResetAsync, () => CanChange() && !_state.IsDefault);

		busy.Changed += (_, _) =>
		{
			ChangeCommand.NotifyCanExecuteChanged();
			ResetCommand.NotifyCanExecuteChanged();
		};
	}

	/// <summary>Gets a value indicating whether the project has a launcher; the legacy structure has none.</summary>
	public bool HasLauncher => _state.Status != LauncherIconStatus.NoLauncher;

	/// <summary>Gets the line that says why the launcher has no icon to show, or an empty text.</summary>
	public string NoLauncherText => HasLauncher || !_isLoaded ? string.Empty : _text["TombIDE.Shell.Game.Legacy"];

	/// <summary>Gets the images of the icon: 256, 48, 32 and 16 px, and 24 px when the icon has it.</summary>
	public IReadOnlyList<IconImageViewModel> Images => _images;

	/// <summary>Gets or sets a value indicating whether the surface that the icon is shown on is the light one. It is not saved: the section starts on the theme of the application.</summary>
	public bool IsLightSurface
	{
		get => _isLightSurface ?? false;
		set
		{
			if (_isLightSurface == value)
				return;

			_isLightSurface = value;

			OnPropertyChanged();
			OnPropertyChanged(nameof(IsDarkSurface));
		}
	}

	/// <summary>Gets or sets a value indicating whether the surface that the icon is shown on is the dark one; the other half of <see cref="IsLightSurface"/>.</summary>
	public bool IsDarkSurface
	{
		get => !IsLightSurface;
		set => IsLightSurface = !value;
	}

	/// <summary>Gets what the surface shows, from the largest to the smallest: the 256 px image, the tile that is scaled from it, then the images of 48, 32, 24 and 16 px that the icon has.</summary>
	public IReadOnlyList<object> PreviewItems
	{
		get
		{
			var items = new List<object>(_images);

			if (TilePixels is { } pixels)
				items.Insert(Math.Min(1, items.Count), new IconTileViewModel(pixels, TileSize, TileLabel, TileTooltip));

			return items;
		}
	}

	/// <summary>Gets the 256 px image, which the tile shows scaled down to <see cref="TileSize"/> as Explorer's Large icons view does; <see langword="null"/> when the icon has no such image.</summary>
	public RasterImage? TilePixels => _state.Status is LauncherIconStatus.Ready or LauncherIconStatus.NoIcon ? Find(_state, LauncherIconSizes.Largest) : null;

	/// <summary>Gets the edge of the tile in pixels: what Explorer's Large icons view draws at 100 % display scaling (<see cref="LauncherIconSizes.LargeIconsView"/>).</summary>
	public int TileSize => LauncherIconSizes.LargeIconsView;

	/// <summary>Gets the label of the tile: <c>Scaled from 256 to 90 px</c>.</summary>
	public string TileLabel => _text.Format("TombIDE.Shell.Game.Icon.Tile", LauncherIconSizes.Largest, TileSize);

	/// <summary>Gets the tooltip of the tile, which says what it imitates.</summary>
	public string TileTooltip => _text.Format("TombIDE.Shell.Game.Icon.TileTooltip", LauncherIconSizes.Largest, TileSize);

	/// <summary>
	/// Puts the section on the dark or the light surface when it has not been chosen yet: the view calls it with the theme of the application when it is shown, so the choice of the user is not
	/// undone when the page is shown again.
	/// </summary>
	/// <param name="isLight">Whether the theme of the application is the light one.</param>
	public void StartOnTheme(bool isLight)
	{
		if (_isLightSurface is null)
			IsLightSurface = isLight;
	}

	/// <summary>Gets the text on the left of the buttons: whether the icon is the default one of the engine.</summary>
	public string SourceText => !HasLauncher ? string.Empty : _state.IsDefault ? _text["TombIDE.Shell.Game.Icon.Default"] : _text["TombIDE.Shell.Game.Icon.Custom"];

	/// <summary>Gets the notice of the section: the icon lacks a size, the launcher is signed, an icon that the user chose waits for a fix, or a write failed. <see langword="null"/> when there is none.</summary>
	public NoticeViewModel? Notice => _error ?? _notice;

	/// <summary>Gets a value indicating whether an icon that the user chose waits for a fix.</summary>
	public bool HasPending => _pending is not null;

	/// <summary>Chooses another .ico file for the launcher.</summary>
	public IAsyncRelayCommand ChangeCommand { get; }

	/// <summary>Writes the default icon of the engine into the launcher; disabled while the icon is the default.</summary>
	public IAsyncRelayCommand ResetCommand { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<GameProblem> Problems => _problems;

	/// <summary>
	/// Reads the icon of the launcher.
	/// </summary>
	/// <returns>A task that is complete when the section shows the icon.</returns>
	public async Task RefreshAsync()
	{
		try
		{
			_state = await _services.Icons.ReadAsync(Current);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The icon of the launcher of {0} could not be read.", _session.Name);

			_state = LauncherIconState.None;
		}

		_isLoaded = true;
		_images = CreateImages(_state);

		UpdateNotice();
		NotifyAll();
	}

	/// <summary>
	/// Uses an icon file that the user chose or dropped on the section: it is checked first, and written at once when it has every size.
	/// </summary>
	/// <param name="file">The .ico file.</param>
	/// <returns>A task that is complete when the file is used or waits for a fix.</returns>
	public async Task ChooseFileAsync(string file)
	{
		if (!CanChange())
			return;

		LauncherIconCandidate candidate;

		try
		{
			candidate = await _services.Icons.CheckAsync(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The icon file {0} could not be read.", file);

			ShowError(_text.Format("TombIDE.Shell.Game.Icon.ReadFailed", Path.GetFileName(file), exception.Message));

			return;
		}

		_error = null;

		await UseOrWaitAsync(candidate);
	}

	/// <summary>Gets the command that adds the sizes that the icon of the launcher lacks, from its largest image.</summary>
	public ICommand AddMissingSizesCommand => _addMissingSizes ??= new AsyncRelayCommand(AddMissingSizesAsync, () => CanChange() && _state.Problems.Any(static problem => problem.CanFix));

	private AsyncRelayCommand? _addMissingSizes;

	private Func<Project> Current => () => _session.Session.Project;

	private bool CanChange()
		=> _busy.IsIdle && _state.CanChange;

	private static IReadOnlyList<IconImageViewModel> CreateImages(LauncherIconState state)
	{
		var images = new List<IconImageViewModel>();

		foreach (int size in LauncherIconSizes.Required)
			images.Add(new IconImageViewModel(size, Find(state, size), IsOptional: false));

		if (state.HasOptionalImage)
			images.Insert(LauncherIconSizes.Required.Count - 1, new IconImageViewModel(LauncherIconSizes.Optional, Find(state, LauncherIconSizes.Optional), IsOptional: true));

		return state.Status is LauncherIconStatus.Ready or LauncherIconStatus.NoIcon ? images : [];
	}

	private static RasterImage? Find(LauncherIconState state, int size)
		=> state.Images.FirstOrDefault(image => image.IsSquare && image.Width == size && image.Pixels is not null)?.Pixels;

	private async Task ChangeAsync()
	{
		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = _text["TombIDE.Shell.Game.Icon.PickerTitle"],
			InitialFolderPath = Directory.Exists(_session.Root) ? _session.Root : null,
			Filters = [new FilePickerFilter(_text["TombIDE.Shell.Game.Icon.PickerFilter"], ["*.ico"])]
		};

		PickerResult picked = await _services.Dialogs.PickOpenFilesAsync(_session.DialogOwner, options);

		if (picked.FirstPath is { } file)
			await ChooseFileAsync(Path.GetFullPath(file));
	}

	private async Task UseOrWaitAsync(LauncherIconCandidate candidate)
	{
		if (candidate.IsUnreadable)
		{
			_pending = null;

			ShowError(_text.Format("TombIDE.Shell.Game.Icon.NotAnIcon", candidate.SourceName));

			return;
		}

		if (!candidate.IsReady)
		{
			_pending = candidate;

			UpdateNotice();
			NotifyAll();

			return;
		}

		_pending = null;

		await WriteAsync(() => _services.Icons.UseAsync(Current, candidate), _text["TombIDE.Shell.Game.Icon.Used"]);
	}

	private async Task ResetAsync()
		=> await WriteAsync(() => _services.Icons.ResetAsync(Current), _text["TombIDE.Shell.Game.Icon.WasReset"]);

	private async Task AddMissingSizesAsync()
		=> await WriteAsync(() => _services.Icons.AddMissingSizesAsync(Current), _text["TombIDE.Shell.Game.Icon.SizesAdded"]);

	private async Task WriteAsync(Func<Task<LauncherIconChange>> write, string message)
	{
		LauncherIconChange change;

		// The page is busy until the section shows the result.
		using IDisposable scope = _busy.Begin();

		try
		{
			change = await write();
		}
		catch (LauncherIconException exception)
		{
			s_logger.Warn(exception, "The icon of the launcher of {0} was not changed ({1}).", _session.Name, exception.Failure);

			ShowError(_text.Format("TombIDE.Shell.Game.Icon.Error." + exception.Failure, exception.Message));

			return;
		}

		_error = null;
		_pending = null;

		await RefreshAsync();

		_services.Status.Report(message, _text["TombIDE.Shell.Game.Undo"], () => _ = UndoAsync(change));
	}

	private async Task UndoAsync(LauncherIconChange change)
	{
		using IDisposable scope = _busy.Begin();

		try
		{
			await change.Undo.UndoAsync(Current);
		}
		catch (LauncherIconException exception)
		{
			s_logger.Warn(exception, "The change of the icon could not be taken back.");

			ShowError(_text.Format("TombIDE.Shell.Game.UndoFailed", exception.Message));

			return;
		}

		await RefreshAsync();

		_services.Status.Report(_text.Format("TombIDE.Shell.Game.Undone", _text["TombIDE.Shell.Game.Icon.Name"]));
	}

	private void ShowError(string message)
	{
		_error = new NoticeViewModel(NoticeSeverity.Error, message) { AutomationId = "IconNotice" };

		OnPropertyChanged(nameof(Notice));
	}

	// The notice follows the state: an icon that waits for a fix first, then what the launcher's icon lacks, then the signature.
	private void UpdateNotice()
	{
		var problems = new List<GameProblem>();
		NoticeViewModel? notice = null;

		if (_pending is { } pending)
		{
			notice = CreatePendingNotice(pending);
			problems.Add(new GameProblem(GameSectionIds.Icon, null, _text["TombIDE.Shell.Game.Icon.Name"], DescribeSizes(pending.Problems)));
		}
		else if (_state.Problems.Count > 0 && _state.Status is LauncherIconStatus.Ready or LauncherIconStatus.NoIcon)
		{
			bool canFix = _state.Problems.Any(static problem => problem.CanFix) && _state.CanChange;
			string sizes = DescribeSizes(_state.Problems);

			notice = new NoticeViewModel(NoticeSeverity.Warning, _text.Format(canFix ? "TombIDE.Shell.Game.Icon.Lacks" : "TombIDE.Shell.Game.Icon.LacksNoFix", sizes))
			{
				AutomationId = "IconNotice",
				Actions = canFix ? [new NoticeAction(CreateAddSizesLabel(_state.Problems), AddMissingSizesCommand, AutomationId: "AddMissingSizes")] : []
			};

			problems.Add(new GameProblem(GameSectionIds.Icon, null, _text["TombIDE.Shell.Game.Icon.Name"], sizes));
		}
		else if (_state.IsSigned)
		{
			notice = new NoticeViewModel(NoticeSeverity.Information, _text["TombIDE.Shell.Game.Icon.Signed"]) { AutomationId = "IconNotice" };
		}
		else if (_state.Status == LauncherIconStatus.Unreadable)
		{
			notice = new NoticeViewModel(NoticeSeverity.Error, _text["TombIDE.Shell.Game.Icon.Unreadable"]) { AutomationId = "IconNotice" };
		}

		_notice = notice;
		_problems = problems;
	}

	private NoticeViewModel CreatePendingNotice(LauncherIconCandidate candidate)
	{
		string sizes = DescribeSizes(candidate.Problems);
		bool canFix = candidate.CanAddMissingSizes;

		NoticeAction? fix = canFix ? new NoticeAction(CreateAddSizesLabel(candidate.Problems), new AsyncRelayCommand(FixPendingAsync), AutomationId: "AddMissingSizes") : null;
		var footer = new List<NoticeAction> { new(_text["TombIDE.Shell.Game.Cancel"], new RelayCommand(CancelPending), AutomationId: "CancelPending") };

		if (canFix)
			footer.Add(new NoticeAction(_text["TombIDE.Shell.Game.FixAndUse"], new AsyncRelayCommand(FixPendingAsync), IsDefault: true, AutomationId: "FixAndUse"));

		return new NoticeViewModel(NoticeSeverity.Warning, _text.Format("TombIDE.Shell.Game.Icon.NotUsedYet", candidate.SourceName))
		{
			AutomationId = "IconNotice",
			Problems = [new NoticeProblem(_text["TombIDE.Shell.Game.Icon.ProblemSubject"], _text.Format(canFix ? "TombIDE.Shell.Game.Icon.Lacks" : "TombIDE.Shell.Game.Icon.LacksNoFix", sizes), NoticeSeverity.Warning, fix is null ? null : [fix])],
			FooterActions = footer
		};
	}

	private string CreateAddSizesLabel(IReadOnlyList<LauncherIconProblem> problems)
		=> _text.Format("TombIDE.Shell.Game.Icon.AddSizes", JoinSizes(problems.Where(static problem => problem.CanFix)));

	private string DescribeSizes(IReadOnlyList<LauncherIconProblem> problems)
		=> JoinSizes(problems);

	private string JoinSizes(IEnumerable<LauncherIconProblem> problems)
	{
		string[] sizes = [.. problems.Select(static problem => problem.Size.ToString(System.Globalization.CultureInfo.InvariantCulture))];

		return sizes.Length switch
		{
			0 => string.Empty,
			1 => sizes[0] + " px",
			_ => string.Join(", ", sizes[..^1]) + " " + _text["TombIDE.Shell.Game.And"] + " " + sizes[^1] + " px"
		};
	}

	private async Task FixPendingAsync()
	{
		if (_pending is not { } pending)
			return;

		LauncherIconCandidate fixedCandidate = pending.AddMissingSizes();

		_pending = fixedCandidate;

		if (fixedCandidate.IsReady)
		{
			_pending = null;

			await WriteAsync(() => _services.Icons.UseAsync(Current, fixedCandidate), _text["TombIDE.Shell.Game.Icon.Used"]);

			return;
		}

		// A fix that did not complete the icon (a missing 256 px has none) leaves the notice with what is still wrong.
		UpdateNotice();
		NotifyAll();
	}

	private void CancelPending()
	{
		_pending = null;

		UpdateNotice();
		NotifyAll();
	}

	private void NotifyAll()
	{
		OnPropertyChanged(string.Empty);
		ChangeCommand.NotifyCanExecuteChanged();
		ResetCommand.NotifyCanExecuteChanged();
		(AddMissingSizesCommand as IRelayCommand)?.NotifyCanExecuteChanged();
		NotifyProblemsChanged();
	}
}
