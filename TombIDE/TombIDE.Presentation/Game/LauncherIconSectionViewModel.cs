using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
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
/// The size of one image of the icon of the launcher as the page shows it: the image at real size, or the empty cell of a size that the icon lacks.
/// </summary>
/// <param name="Size">The edge of the image in pixels.</param>
/// <param name="Pixels">The pixels, or <see langword="null"/> for a size that the icon lacks or an image that cannot be read.</param>
/// <param name="IsOptional">Whether the size is the optional 24 pixels, which the icon need not have.</param>
public sealed record IconImageViewModel(int Size, RasterImage? Pixels, bool IsOptional)
{
	/// <summary>Gets the text under the image: <c>256</c>.</summary>
	public string Label => Size.ToString(CultureInfo.InvariantCulture);

	/// <summary>Gets a value indicating whether the icon lacks the size.</summary>
	public bool IsMissing => Pixels is null;
}

/// <summary>
/// The tile that imitates the Large icons view of Explorer: the 256 px image scaled down to the size that Explorer draws, labeled as scaled so that it does not read as a
/// real image of the icon. It sits at the top of the right column of the mosaic, beside the 256 px image.
/// </summary>
/// <param name="Pixels">The 256 px image.</param>
/// <param name="Size">The edge of the tile cell in pixels.</param>
/// <param name="DrawnSize">The edge at which the image is drawn, centered in the cell.</param>
/// <param name="IsFallback">Whether the icon has no 256 px image, so that the tile shows the largest image as it is, with a dashed frame.</param>
/// <param name="Label">The text under the tile (<c>Scaled from 256 to 96 px</c>).</param>
/// <param name="Tooltip">What the tile imitates.</param>
public sealed record IconTileViewModel(RasterImage Pixels, int Size, int DrawnSize, bool IsFallback, string Label, string Tooltip);

/// <summary>
/// A slot of the icon mosaic: the image that fills it and the size it is drawn at (centered in the slot), and whether it is the fallback that Windows draws because the icon lacks the size.
/// </summary>
/// <param name="Size">The edge of the slot in pixels.</param>
/// <param name="Pixels">The image, or <see langword="null"/> for an empty slot.</param>
/// <param name="DrawnSize">The edge at which the image is drawn.</param>
/// <param name="IsFallback">Whether the slot shows a fallback, or nothing, because the icon lacks its size.</param>
/// <param name="Label">The text under the slot.</param>
/// <param name="Tooltip">What the slot shows when it is not the image of its own size.</param>
/// <param name="AutomationName">The name for UI Automation: the size, and that it is a fallback.</param>
public sealed record IconSlotViewModel(int Size, RasterImage? Pixels, int DrawnSize, bool IsFallback, string Label, string Tooltip, string AutomationName);

/// <summary>
/// The Launcher icon section of the Game page: the images inside the icon of the launcher at real size, on a dark and a light surface, the check of the sizes that Windows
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

	/// <summary>
	/// Gets the slots of the mosaic, the largest first: 256, 48, 32 and 16 px always, and 24 px when the icon holds it. A size that the icon lacks shows what Windows draws instead (a fallback), and an
	/// icon with no image has empty slots. Empty when the launcher cannot be read or the project has none.
	/// </summary>
	public IReadOnlyList<IconSlotViewModel> Slots => _state.Status is LauncherIconStatus.Ready or LauncherIconStatus.NoIcon ? [.. LauncherIconPreview.ResolveSlots(_state.Images).Select(CreateSlot)] : [];

	/// <summary>Gets the 256 px slot, which sits on the left of the mosaic and sets its height.</summary>
	public IconSlotViewModel? Largest => Slots.FirstOrDefault();

	/// <summary>Gets the smaller slots, largest first, which wrap under the tile.</summary>
	public IReadOnlyList<IconSlotViewModel> SmallImages => [.. Slots.Skip(1)];

	/// <summary>Gets the tile that is scaled from the 256 px image (the largest image when there is none of 256 px), at the top of the right column of the mosaic; <see langword="null"/> when the icon has no image.</summary>
	public IconTileViewModel? Tile => Preview is { } tile ? new IconTileViewModel(tile.Source, TileSize, tile.DrawnSize, tile.IsFallback, TileLabel, TileTooltip) : null;

	/// <summary>Gets a value indicating whether the launcher has no icon: the slots are empty and a line says what Windows shows.</summary>
	public bool HasNoIcon => _state.Status == LauncherIconStatus.NoIcon;

	/// <summary>Gets the line under the empty slots of a launcher that has no icon.</summary>
	public string NoIconText => HasNoIcon ? _text["TombIDE.Shell.Game.Icon.NoIcon"] : string.Empty;

	/// <summary>Gets the image that the tile shows, or <see langword="null"/>.</summary>
	public RasterImage? TilePixels => Preview?.Source;

	/// <summary>Gets the edge of the tile in pixels: what Explorer's Large icons view draws at 100 % display scaling (<see cref="LauncherIconSizes.LargeIconsView"/>).</summary>
	public int TileSize => LauncherIconSizes.LargeIconsView;

	/// <summary>Gets the label of the tile: <c>Scaled from 256 to 96 px</c>, or <c>Windows uses 48 px</c> when the icon has none of 256 px.</summary>
	public string TileLabel => Preview is { IsFallback: true } fallback ? _text.Format("TombIDE.Shell.Game.Icon.TileFallback", fallback.SourceSize) : _text.Format("TombIDE.Shell.Game.Icon.Tile", LauncherIconSizes.Largest, TileSize);

	/// <summary>Gets the tooltip of the tile, which says what it imitates.</summary>
	public string TileTooltip => Preview is { IsFallback: true } fallback ? _text.Format("TombIDE.Shell.Game.Icon.TileFallbackTooltip", fallback.SourceSize) : _text.Format("TombIDE.Shell.Game.Icon.TileTooltip", LauncherIconSizes.Largest, TileSize);

	private IconTilePreview? Preview => _state.Status is LauncherIconStatus.Ready or LauncherIconStatus.NoIcon ? LauncherIconPreview.ResolveTile(_state.Images) : null;

	private IconSlotViewModel CreateSlot(IconSlotPreview slot)
	{
		string size = slot.Size.ToString(CultureInfo.InvariantCulture);

		if (!slot.IsFallback)
			return new IconSlotViewModel(slot.Size, slot.Source, slot.DrawnSize, IsFallback: false, size, string.Empty, _text.Format("TombIDE.Shell.Game.Icon.SlotName", slot.Size));

		if (slot.Source is null)
			return new IconSlotViewModel(slot.Size, null, 0, IsFallback: true, size, _text.Format("TombIDE.Shell.Game.Icon.SlotEmptyTooltip", slot.Size), _text.Format("TombIDE.Shell.Game.Icon.SlotEmptyName", slot.Size));

		// The long text fits under a large slot; under a small one the label says only which image fills it.
		string label = _text.Format(slot.Size >= LauncherIconSizes.LargeIconsView ? "TombIDE.Shell.Game.Icon.Fallback" : "TombIDE.Shell.Game.Icon.FallbackShort", slot.Size, slot.SourceSize);

		return new IconSlotViewModel(slot.Size, slot.Source, slot.DrawnSize, IsFallback: true, label, _text.Format("TombIDE.Shell.Game.Icon.FallbackTooltip", slot.Size, slot.SourceSize), _text.Format("TombIDE.Shell.Game.Icon.SlotFallbackName", slot.Size, slot.SourceSize));
	}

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
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// The refresh of one section never stops the refresh of the others: a launcher that nothing expected (a malformed resource, a bug of a decoder) is logged and the section says that it cannot be read.
			s_logger.Error(exception, "The icon of the launcher of {0} could not be read.", _session.Name);

			_state = new LauncherIconState(LauncherIconStatus.Unreadable, null, [], [], false, false);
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

			ShowError(_text.Format("TombIDE.Shell.Game.Icon.ReadFailed", Path.GetFileName(file)));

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

	// An operation without a page (an engine update of an agent) works in the folders that this changes too.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _text);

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
		if (RefuseWhileBusy())
			return;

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
		if (RefuseWhileBusy())
			return;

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
		if (RefuseWhileBusy())
			return;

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

			ShowError(_text["TombIDE.Shell.Game.Icon.Error." + exception.Failure]);

			return;
		}
		catch (OperationCanceledException exception)
		{
			s_logger.Info(exception, "The change of the icon of the launcher of {0} was cancelled.", _session.Name);

			return;
		}
		catch (Exception exception)
		{
			ShowUnexpected(exception, "The icon of the launcher of {0} could not be changed.");

			return;
		}

		_error = null;
		_pending = null;

		await RefreshAsync();

		// The launcher keeps its path, so the lists that show its icon are told to read it again.
		_session.NotifyLauncherIconChanged();

		UndoOffer.Report(_services, _session, _busy, message, () => _ = UndoAsync(change));
	}

	private async Task UndoAsync(LauncherIconChange change)
	{
		using IDisposable scope = _busy.Begin();

		try
		{
			await _services.Icons.UndoAsync(Current, change);
		}
		catch (Exception exception) when (exception is LauncherIconException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The change of the icon of the launcher of {0} could not be taken back.", _session.Name);

			// A launcher that an update replaced since says so; the old launcher is not written over it.
			ShowError(exception is LauncherIconException { Failure: LauncherIconFailure.ChangedSince } ? _text["TombIDE.Shell.Game.Icon.Error.ChangedSince"] : _text.Format("TombIDE.Shell.Game.UndoFailed", _text["TombIDE.Shell.Game.Icon.Name"]));

			return;
		}
		catch (OperationCanceledException exception)
		{
			s_logger.Info(exception, "The undo of the icon of the launcher of {0} was cancelled.", _session.Name);

			return;
		}
		catch (Exception exception)
		{
			ShowUnexpected(exception, "The change of the icon of the launcher of {0} could not be taken back.");

			return;
		}

		await RefreshAsync();

		_session.NotifyLauncherIconChanged();

		_services.Status.Report(_text.Format("TombIDE.Shell.Game.Undone", _text["TombIDE.Shell.Game.Icon.Name"]));
	}

	// The boundary of the section's actions: whatever else an operation throws is logged with its context and told in words, never as the text of the exception.
	private void ShowUnexpected(Exception exception, string logMessage)
	{
		s_logger.Error(exception, logMessage, _session.Name);

		ShowError(_text["TombIDE.Shell.Game.Icon.Unexpected"]);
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

			notice = new NoticeViewModel(NoticeSeverity.Warning, DescribeLacks(_state.Problems, _state.CanChange))
			{
				AutomationId = "IconNotice",
				Actions = canFix ? [new NoticeAction(CreateAddSizesLabel(_state.Problems), AddMissingSizesCommand, IconKey: "General/plus_math", AutomationId: "AddMissingSizes")] : []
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
		bool canFix = candidate.CanAddMissingSizes;

		NoticeAction? fix = canFix ? new NoticeAction(CreateAddSizesLabel(candidate.Problems), new AsyncRelayCommand(FixPendingAsync), IconKey: "General/plus_math", AutomationId: "AddMissingSizes") : null;
		var footer = new List<NoticeAction> { new(_text["TombIDE.Shell.Game.Cancel"], new RelayCommand(CancelPending), AutomationId: "CancelPending") };

		if (canFix)
			footer.Add(new NoticeAction(_text["TombIDE.Shell.Game.FixAndUse"], new AsyncRelayCommand(FixPendingAsync), IsDefault: true, AutomationId: "FixAndUse"));

		return new NoticeViewModel(NoticeSeverity.Warning, _text.Format("TombIDE.Shell.Game.Icon.NotUsedYet", candidate.SourceName))
		{
			AutomationId = "IconNotice",
			Problems = [new NoticeProblem(_text["TombIDE.Shell.Game.Icon.ProblemSubject"], DescribeLacks(candidate.Problems, canChange: true), NoticeSeverity.Warning, fix is null ? null : [fix])],
			FooterActions = footer
		};
	}

	private string CreateAddSizesLabel(IReadOnlyList<LauncherIconProblem> problems)
		=> _text.Format("TombIDE.Shell.Game.Icon.AddSizes", JoinSizes(problems.Where(static problem => problem.CanFix)));

	private string DescribeSizes(IReadOnlyList<LauncherIconProblem> problems)
		=> JoinSizes(problems);

	// What the icon lacks, in words that agree with how many sizes it is: all of it can be made from the largest image, none of it can, or some of it can and the sizes that cannot are named.
	private string DescribeLacks(IReadOnlyList<LauncherIconProblem> problems, bool canChange)
	{
		LauncherIconProblem[] fixable = canChange ? [.. problems.Where(static problem => problem.CanFix)] : [];
		string all = JoinSizes(problems);
		bool isOne = problems.Count == 1;

		if (fixable.Length == 0)
			return _text.Format(isOne ? "TombIDE.Shell.Game.Icon.LacksNoFixOne" : "TombIDE.Shell.Game.Icon.LacksNoFix", all);

		if (fixable.Length == problems.Count)
			return _text.Format(isOne ? "TombIDE.Shell.Game.Icon.LacksOne" : "TombIDE.Shell.Game.Icon.Lacks", all);

		return _text.Format("TombIDE.Shell.Game.Icon.LacksMixed", all, JoinSizes(fixable), JoinSizes(problems.Where(problem => !fixable.Contains(problem))));
	}

	// The sizes as the text says them: "256, 48 and 32 px". The unit is part of the text (a format string), not of the code.
	private string JoinSizes(IEnumerable<LauncherIconProblem> problems)
	{
		string[] sizes = [.. problems.Select(static problem => problem.Size.ToString(CultureInfo.InvariantCulture))];

		if (sizes.Length == 0)
			return string.Empty;

		string list = sizes.Length == 1 ? sizes[0] : string.Join(", ", sizes[..^1]) + " " + _text["TombIDE.Shell.Game.And"] + " " + sizes[^1];

		return _text.Format("TombIDE.Shell.Game.Icon.Sizes", list);
	}

	private async Task FixPendingAsync()
	{
		if (_pending is not { } pending || RefuseWhileBusy())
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
