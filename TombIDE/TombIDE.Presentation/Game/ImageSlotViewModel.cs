using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Game;

/// <summary>
/// One picture of the game on the Game page: a slot of the engine's data, or the splash picture. One class serves every slot: it knows the picture that the
/// project has, the versions of it for other screen shapes, what the game draws on the chosen screen shape (<see cref="ShapePreview"/>), and the actions of the slot. A chosen picture is
/// checked before anything is written; a picture that has problems waits, "not used yet", with a fix for each; the user's file is never changed. Use Blank, Reset to Default, Remove and a new
/// picture act at once and offer Undo in the status bar.
/// </summary>
public sealed class ImageSlotViewModel : ObservableObject
{
	private const string MainPictureName = "";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly GameServices _services;
	private readonly GameBusyState _busy;
	private readonly ScreenShapeSelection _shape;
	private readonly Localizer _text;
	private readonly ImageProblemText _problemText;
	private readonly Dictionary<string, DecodedImage?> _versionImages = new(StringComparer.OrdinalIgnoreCase);
	private ImageSlotState? _state;
	private DecodedImage? _picture;
	private ImageCandidate? _pending;
	private ScreenShape? _pendingShape;
	private NoticeViewModel? _error;
	private AsyncRelayCommand? _addVersionCommand;
	private AsyncRelayCommand? _removeVersionCommand;
	private NoticeViewModel? _notice;
	private IReadOnlyList<GameProblem> _problems = [];
	private IReadOnlyList<SlotActionViewModel> _actions = [];
	private RasterImage? _previewImage;
	private ShapeLayout? _layout;
	private string _caption = string.Empty;
	private ShapeMenuViewModel? _menu;
	private string _fileLine = string.Empty;
	private string _statusText = string.Empty;
	private NoticeSeverity? _statusSeverity;
	private bool _isWorking;

	/// <summary>
	/// Creates the slot.
	/// </summary>
	/// <param name="session">The project that the slot is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="busy">Whether the page writes something.</param>
	/// <param name="shape">The screen shape of the previews of the page.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="isSplash">Whether the slot is the splash picture, which has no screen shape and shows the bars of <c>splash.xml</c> around it.</param>
	public ImageSlotViewModel(ProjectSessionViewModel session, GameServices services, GameBusyState busy, ScreenShapeSelection shape, ImageSlot slot, bool isSplash = false)
	{
		_session = session;
		_services = services;
		_busy = busy;
		_shape = shape;
		_text = services.Text;
		_problemText = new ImageProblemText(services.Text);

		Slot = slot;
		IsSplash = isSplash;
		Label = _text["TombIDE." + slot.LabelKey];

		ChangeCommand = new AsyncRelayCommand(ChangeAsync, CanChange);
		UseBlankCommand = new AsyncRelayCommand(UseBlankAsync, () => CanChange() && _state is { CanUseBlank: true });
		ResetCommand = new AsyncRelayCommand(ResetAsync, () => CanChange() && _state is { CanReset: true });
		RemoveCommand = new AsyncRelayCommand(RemoveAsync, () => CanChange() && HasPicture);
		ScriptLinkCommand = new AsyncRelayCommand(OpenScriptAsync, CanOpenScript);
		ShowInExplorerCommand = new RelayCommand(ShowInExplorer, () => _state?.PicturePath is { } path && File.Exists(path));

		busy.Changed += (_, _) => NotifyCommands();

		// The studio of the session is made again after a rename of the project, and the link follows it.
		session.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ProjectSessionViewModel.ScriptRequests))
				Rebuild();
		};
		shape.Changed += (_, _) =>
		{
			UpdatePreview();
			OnPropertyChanged(string.Empty);
		};

		Rebuild();
	}

	/// <summary>Gets the slot of the engine's data.</summary>
	public ImageSlot Slot { get; }

	/// <summary>Gets the id of the slot, which is stable.</summary>
	public string Id => Slot.Id;

	/// <summary>Gets a value indicating whether the slot is the splash picture.</summary>
	public bool IsSplash { get; }

	/// <summary>Gets the name of the slot ("Legal screen").</summary>
	public string Label { get; }

	/// <summary>Gets a value indicating whether the picture of the slot fills the screen, so that it has a screen shape preview.</summary>
	public bool IsFullScreen => Slot.IsFullScreen;

	/// <summary>Gets the file of the slot as the left column names it: <c>load.bmp</c>, or "gameflow.json5 names legal.webp".</summary>
	public string FileLine => _fileLine;

	/// <summary>Gets the rules of the slot, which are the tooltip of its file line.</summary>
	public string RulesTooltip => _problemText.Rules(Slot);

	/// <summary>Gets the status line under the preview: the size, whether the picture is the default or a custom one, and its versions.</summary>
	public string StatusText => _statusText;

	/// <summary>Gets how much the status line matters: <see langword="null"/> for a plain one, information for a state that is fine but worth saying, a warning or an error.</summary>
	public NoticeSeverity? StatusSeverity => _statusSeverity;

	/// <summary>Gets the key of the icon of the status line, or an empty text for a plain line.</summary>
	public string StatusIconKey => _statusSeverity is { } severity ? NoticeSeverities.GetIconKey(severity) : string.Empty;

	/// <summary>Gets a value indicating whether the slot shows a picture: it has a readable file that is not the blank.</summary>
	public bool HasPicture => _picture is not null && _state?.Status is ImageSlotStatus.Default or ImageSlotStatus.Custom;

	/// <summary>Gets a value indicating whether the slot holds the blank: a black screen or no logo.</summary>
	public bool IsBlank => _state?.Status == ImageSlotStatus.Blank;

	/// <summary>Gets a value indicating whether the preview shows an empty frame: the slot has no picture to draw (it is blank, not set, missing or unreadable).</summary>
	public bool ShowsEmptyFrame => !HasPicture;

	/// <summary>Gets the pixels that the preview draws: the picture, or the version that the game picks on the chosen screen shape. <see langword="null"/> when there is none to draw.</summary>
	public RasterImage? PreviewImage => _previewImage;

	/// <summary>Gets how the game draws the picture on the chosen screen shape, or <see langword="null"/> for a slot that has no screen shape preview.</summary>
	public ShapeLayout? PreviewLayout => _layout;

	/// <summary>Gets the shape of the preview frame: the chosen screen shape for a full-screen picture, the shape of the picture for a logo or the splash.</summary>
	public double FrameRatio => IsFullScreen ? _shape.Selected.Ratio : _picture is { } picture ? (double)picture.Width / picture.Height : 2.0;

	/// <summary>Gets the caption strip at the bottom of the preview, which says what the game uses when the picture is not simply shown; empty when it is.</summary>
	public string Caption => _caption;

	/// <summary>Gets a value indicating whether the caption strip is shown.</summary>
	public bool HasCaption => _caption.Length > 0;

	/// <summary>Gets the menu of the screen shape chip, or <see langword="null"/> for a slot that has no chip (a logo, a slot without a picture).</summary>
	public ShapeMenuViewModel? ShapeMenu => _menu;

	/// <summary>Gets a value indicating whether the preview has the screen shape chip.</summary>
	public bool HasShapeChip => _menu is not null;

	/// <summary>Gets the actions of the slot, the primary one first.</summary>
	public IReadOnlyList<SlotActionViewModel> Actions => _actions;

	/// <summary>Gets the notice of the slot: a picture that waits for a fix, a problem of the picture in the project, or an error; <see langword="null"/> when there is none.</summary>
	public NoticeViewModel? Notice => _notice;

	/// <summary>Gets a value indicating whether a write of the slot runs, which the slot shows as a busy bar.</summary>
	public bool IsWorking
	{
		get => _isWorking;
		private set => SetProperty(ref _isWorking, value);
	}

	/// <summary>Gets the problems of the slot that count.</summary>
	public IReadOnlyList<GameProblem> Problems => _problems;

	/// <summary>Gets a value indicating whether a picture that the user chose waits for a fix.</summary>
	public bool HasPending => _pending is not null;

	/// <summary>Gets the key of the picture of the primary action.</summary>
	public string PrimaryText => _actions.Count > 0 ? _actions[0].Label : string.Empty;

	/// <summary>Chooses a picture for the slot: Change Picture..., Choose Picture... or Change Logo....</summary>
	public IAsyncRelayCommand ChangeCommand { get; }

	/// <summary>Writes the blank of the slot.</summary>
	public IAsyncRelayCommand UseBlankCommand { get; }

	/// <summary>Brings back the picture of the engine's package.</summary>
	public IAsyncRelayCommand ResetCommand { get; }

	/// <summary>Removes the picture of the slot (the splash picture).</summary>
	public IAsyncRelayCommand RemoveCommand { get; }

	/// <summary>Opens the script that the slot is about in the Scripting Studio, with the caret at the name of the picture (or where the name would be added); disabled when the session has no studio.</summary>
	public IAsyncRelayCommand ScriptLinkCommand { get; }

	/// <summary>Shows the file of the picture in the file explorer.</summary>
	public IRelayCommand ShowInExplorerCommand { get; }

	/// <summary>Raised when the picture, its problems or its state changed, for the page to count the problems again.</summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Reads the files of the slot again: the picture, its versions and its problems.
	/// </summary>
	/// <returns>A task that is complete when the slot shows what the project has.</returns>
	public async Task RefreshAsync()
	{
		try
		{
			ImageSlotState state = await _services.Images.ReadAsync(Current, Slot);
			DecodedImage? picture = state.PicturePath is null ? null : await _services.Images.LoadPictureAsync(Current, Slot);
			var versions = new Dictionary<string, DecodedImage?>(StringComparer.OrdinalIgnoreCase);

			foreach (ImageVersion version in state.Versions)
				versions[version.Path] = await _services.Images.LoadVersionAsync(version);

			_state = state;
			_picture = picture;

			_versionImages.Clear();

			foreach ((string path, DecodedImage? image) in versions)
				_versionImages[path] = image;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A file that another program holds, or that cannot be opened, says nothing about what it holds: the slot keeps what it showed, and does not offer to replace a picture that is only locked.
			// A slot that has not been read yet has nothing to keep, so it says that the file cannot be read, with no fix.
			s_logger.Warn(exception, "The slot {0} could not be read; it keeps what it showed.", Slot.Id);

			if (_state is null)
			{
				_state = new ImageSlotState { Slot = Slot, Status = ImageSlotStatus.Unreadable, Problems = [new ImageProblem(ImageProblemKind.Unreadable, [])] };
				_picture = null;

				_versionImages.Clear();
			}
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// The refresh of one slot never stops the refresh of the others: a file that nothing expected (a malformed picture, a bug of a decoder) is logged, and the slot says that it cannot be read.
			s_logger.Error(exception, "The slot {0} could not be read.", Slot.Id);

			_state = new ImageSlotState
			{
				Slot = Slot,
				Status = ImageSlotStatus.Unreadable,
				Problems = [new ImageProblem(ImageProblemKind.Unreadable, Slot.Default is not null ? [ImageFixKind.ResetToDefault] : [])]
			};
			_picture = null;

			_versionImages.Clear();
		}

		Rebuild();
	}

	/// <summary>
	/// Uses a file that the user chose or dropped on the preview: it is checked first, and written at once when the game can use it.
	/// </summary>
	/// <param name="file">The picture.</param>
	/// <returns>A task that is complete when the picture is used, waits for a fix, or was refused.</returns>
	public async Task ChooseFileAsync(string file)
	{
		if (!CanChange())
			return;

		ImageCandidate candidate;

		try
		{
			candidate = await _services.Images.CheckAsync(Current, Slot, file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The picture {0} could not be read.", file);

			ShowError(_text.Format("TombIDE.Shell.Game.Slot.ReadFailed", Path.GetFileName(file)));

			return;
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			ShowUnexpected(exception, "The picture {0} could not be checked.", file);

			return;
		}

		_error = null;

		await UseOrWaitAsync(candidate, shape: null);
	}

	/// <summary>
	/// Uses a file as the version of the picture for a screen shape.
	/// </summary>
	/// <param name="shape">The shape of the version.</param>
	/// <param name="file">The picture.</param>
	/// <returns>A task that is complete when the version is written, waits for a fix, or was refused.</returns>
	public async Task ChooseVersionFileAsync(ScreenShape shape, string file)
	{
		if (!CanChange() || Slot.ShapeVersions is null)
			return;

		ImageCandidate candidate;

		try
		{
			candidate = await _services.Images.CheckVersionAsync(Current, Slot, shape, file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The picture {0} could not be read.", file);

			ShowError(_text.Format("TombIDE.Shell.Game.Slot.ReadFailed", Path.GetFileName(file)));

			return;
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			ShowUnexpected(exception, "The picture {0} could not be checked as a version.", file);

			return;
		}

		_error = null;

		await UseOrWaitAsync(candidate, shape);
	}

	// The file name of the main picture, which a version shares.
	private string PictureFileName
		=> _state?.PicturePath is { } path ? Path.GetFileName(path) : string.Empty;

	// How many versions for other shapes the picture has, which the sentence about their file names counts.
	private int VersionCount
		=> _state?.Versions.Count ?? 0;

	private void ShowUnexpected(Exception exception, string logMessage, string context)
	{
		s_logger.Error(exception, logMessage, context);

		ShowError(_text.Format("TombIDE.Shell.Game.Slot.Unexpected", Label));
	}

	private Func<Project> Current => () => _session.Session.Project;

	private bool CanChange()
		=> _busy.IsIdle && _state is not { CanChoose: false };

	private void NotifyCommands()
	{
		ChangeCommand.NotifyCanExecuteChanged();
		UseBlankCommand.NotifyCanExecuteChanged();
		ResetCommand.NotifyCanExecuteChanged();
		RemoveCommand.NotifyCanExecuteChanged();
		ShowInExplorerCommand.NotifyCanExecuteChanged();
		ScriptLinkCommand.NotifyCanExecuteChanged();

		// The menu of the chip is made while a write still holds the page busy, so its commands have to look again when the page is idle.
		_addVersionCommand?.NotifyCanExecuteChanged();
		_removeVersionCommand?.NotifyCanExecuteChanged();
	}

	// The slot as a whole is read again: what the preview draws, the lines of text, the actions, the notice and the problems.
	private void Rebuild()
	{
		UpdatePreview();
		UpdateTexts();
		UpdateActions();
		UpdateNotice();

		OnPropertyChanged(string.Empty);
		NotifyCommands();

		Changed?.Invoke(this, EventArgs.Empty);
	}

	private void UpdatePreview()
	{
		_previewImage = null;
		_layout = null;
		_caption = string.Empty;
		_menu = null;

		if (!HasPicture || _picture is null)
			return;

		if (!IsFullScreen)
		{
			_previewImage = _picture.Pixels;

			return;
		}

		ScreenShape screen = _shape.Selected;
		string fileName = Path.GetFileName(_state?.PicturePath ?? string.Empty);
		IReadOnlyList<ShapePicture> pictures = CreatePictures(_picture);
		ShapePreviewResult result = ShapePreview.Preview(Slot.Fit, screen, pictures);

		_layout = result.Layout;
		_previewImage = result.Picture.Name == MainPictureName ? _picture.Pixels : FindVersionImage(result.Picture.Name)?.Pixels ?? _picture.Pixels;
		_caption = DescribeCaption(Slot, screen, result, fileName);
		_menu = CreateMenu(screen, pictures, fileName);
	}

	private List<ShapePicture> CreatePictures(DecodedImage main)
	{
		ScreenShape rank = Slot.ShapeVersions?.PictureShape ?? ScreenShape.SixteenByNine;
		var pictures = new List<ShapePicture> { new(MainPictureName, new ImageSize(main.Width, main.Height), rank) };

		if (Slot.ShapeVersions is not null && _state is { } state)
		{
			foreach (ImageVersion version in state.Versions)
			{
				if (_versionImages.TryGetValue(version.Path, out DecodedImage? image) && image is not null)
					pictures.Add(new ShapePicture(version.Shape.FolderName, new ImageSize(image.Width, image.Height), version.Shape));
			}
		}

		return pictures;
	}

	private DecodedImage? FindVersionImage(string folderName)
	{
		ImageVersion? version = _state?.Versions.FirstOrDefault(candidate => string.Equals(candidate.Shape.FolderName, folderName, StringComparison.OrdinalIgnoreCase));

		return version is not null && _versionImages.TryGetValue(version.Path, out DecodedImage? image) ? image : null;
	}

	private string DescribeCaption(ImageSlot slot, ScreenShape screen, ShapePreviewResult result, string fileName)
	{
		if (result.Layout.Mode == PreviewMode.Fills)
			return string.Empty;

		string how = _text["TombIDE.Shell.Game.Mode." + result.Layout.Mode];

		if (result.Picture.Name != MainPictureName)
			return _text.Format("TombIDE.Shell.Game.Caption.Uses", result.Picture.Name + "\\" + fileName);

		bool hasVersions = slot.ShapeVersions is not null && slot.ShapeVersions.Offered.Contains(screen);

		return hasVersions
			? _text.Format("TombIDE.Shell.Game.Caption.NoVersion", screen.Name, fileName, how)
			: _text.Format("TombIDE.Shell.Game.Caption.Plain", fileName, how);
	}

	private ShapeMenuViewModel CreateMenu(ScreenShape screen, IReadOnlyList<ShapePicture> pictures, string fileName)
	{
		var items = new List<ShapeMenuItemViewModel>();
		var shapes = new List<(ScreenShape Shape, bool IsExtra)>(ScreenShape.Standard.Select(static shape => (shape, false)));

		foreach (ImageVersion version in _state?.Versions ?? [])
		{
			if (!shapes.Any(entry => entry.Shape == version.Shape))
				shapes.Add((version.Shape, true));
		}

		foreach ((ScreenShape shape, bool isExtra) in shapes)
		{
			ShapePreviewResult result = ShapePreview.Preview(Slot.Fit, shape, pictures);
			string how = _text["TombIDE.Shell.Game.Mode." + result.Layout.Mode];
			string detail = result.Picture.Name == MainPictureName ? _text.Format("TombIDE.Shell.Game.Caption.Plain", fileName, how) : result.Picture.Name + "\\" + fileName;

			items.Add(new ShapeMenuItemViewModel(shape, detail, shape == screen, isExtra, new AsyncRelayCommand(() => _shape.SelectAsync(shape))));
		}

		bool offersVersion = Slot.ShapeVersions is { } rules && rules.Offered.Contains(screen);
		bool hasVersion = _state?.Versions.Any(version => version.Shape == screen) == true;
		string addText = offersVersion ? _text.Format(hasVersion ? "TombIDE.Shell.Game.Shape.Replace" : "TombIDE.Shell.Game.Shape.Add", screen.Name) : string.Empty;
		string removeText = offersVersion && hasVersion ? _text.Format("TombIDE.Shell.Game.Shape.Remove", screen.Name) : string.Empty;

		_addVersionCommand = new AsyncRelayCommand(AddVersionAsync, () => CanChange() && offersVersion);
		_removeVersionCommand = new AsyncRelayCommand(RemoveVersionAsync, () => CanChange() && hasVersion);

		return new ShapeMenuViewModel(
			screen,
			items,
			_text["TombIDE.Shell.Game.Shape.Note." + Slot.Fit],
			addText,
			_addVersionCommand,
			removeText,
			_removeVersionCommand);
	}

	private void UpdateTexts()
	{
		_fileLine = DescribeFile();
		(_statusText, _statusSeverity) = DescribeStatus();
	}

	private string DescribeFile()
	{
		if (_state is not { } state)
			return string.Empty;

		string? picture = state.PicturePath is { } path ? Path.GetFileName(path) : state.ReferenceName;

		if (state.ScriptFile is { } script && state.ReferenceName is { } reference)
			return _text.Format("TombIDE.Shell.Game.Slot.FileScript", Path.GetFileName(script), Path.GetFileName(reference.Replace('\\', '/')));

		if (state.PicturePath is { } full)
		{
			string relative = Path.GetRelativePath(Current().EngineRoot, full);

			return relative.StartsWith("..", StringComparison.Ordinal) ? Path.GetFileName(full) : relative;
		}

		return picture ?? string.Empty;
	}

	private (string Text, NoticeSeverity? Severity) DescribeStatus()
	{
		if (_state is not { } state)
			return (string.Empty, null);

		string size = state.Info is { } info ? info.Size + " \u00b7 " : string.Empty;

		switch (state.Status)
		{
			case ImageSlotStatus.Default:
			case ImageSlotStatus.Custom:
			{
				string chip = _text["TombIDE.Shell.Game.Status." + state.Status];
				string versions = DescribeVersions(state);

				return (size + chip + (versions.Length > 0 ? " \u00b7 " + versions : string.Empty), null);
			}

			case ImageSlotStatus.Blank:
				return (_text["TombIDE.Shell.Game.Status.Blank." + Slot.Blank], null);

			case ImageSlotStatus.NotSet:
				return (_text["TombIDE.Shell.Game.Status.NotSet." + Slot.Id], NoticeSeverity.Information);

			case ImageSlotStatus.Missing:
				return state.IsInformation
					? (_text.Format("TombIDE.Shell.Game.Status.MissingInformation", state.ReferenceName ?? string.Empty), NoticeSeverity.Information)
					: (_text.Format("TombIDE.Shell.Game.Status.Missing", state.ReferenceName ?? string.Empty), NoticeSeverity.Warning);

			case ImageSlotStatus.Unreadable:
				return (_text["TombIDE.Shell.Game.Status.Unreadable"], NoticeSeverity.Error);

			default:
				return (_text["TombIDE.Shell.Game.Status.ScriptMissing"], NoticeSeverity.Warning);
		}
	}

	private string DescribeVersions(ImageSlotState state)
	{
		string[] shapes = [.. state.Versions.Select(static version => version.Shape.Name)];

		return shapes.Length switch
		{
			0 => string.Empty,
			1 => _text.Format("TombIDE.Shell.Game.Status.WithVersion", shapes[0]),
			_ => _text.Format("TombIDE.Shell.Game.Status.WithVersions", string.Join(", ", shapes[..^1]) + " " + _text["TombIDE.Shell.Game.And"] + " " + shapes[^1])
		};
	}

	private void UpdateActions()
	{
		var actions = new List<SlotActionViewModel>();
		bool hasNoPicture = _state is null || _state.Status is ImageSlotStatus.NotSet or ImageSlotStatus.Missing or ImageSlotStatus.ScriptMissing;
		string primary = hasNoPicture ? "ChoosePicture" : IsFullScreen || IsSplash ? "ChangePicture" : "ChangeLogo";

		actions.Add(new SlotActionViewModel(_text["TombIDE.Shell.Game.Action." + primary], "General/folder", ChangeCommand, _text["TombIDE.Shell.Game.Action." + primary + "Tooltip"], "Slot" + Id + "Change"));

		if (Slot.Blank != BlankKind.None)
			actions.Add(new SlotActionViewModel(_text["TombIDE.Shell.Game.Action.UseBlank"], "General/clear-all", UseBlankCommand, _text["TombIDE.Shell.Game.Action.UseBlankTooltip." + Slot.Blank], "Slot" + Id + "UseBlank"));

		if (Slot.Default is not null)
			actions.Add(new SlotActionViewModel(_text["TombIDE.Shell.Game.Action.Reset"], "General/undo", ResetCommand, _text["TombIDE.Shell.Game.Action.ResetTooltip"], "Slot" + Id + "Reset"));

		if (Slot.ScriptLinkFile is { } link)
		{
			string tooltip = _text.Format(_session.ScriptRequests.CanOpenAt ? "TombIDE.Shell.Game.Action.ScriptLinkTooltip" : "TombIDE.Shell.Game.Action.ScriptLinkUnavailable", link);

			actions.Add(new SlotActionViewModel(_text.Format("TombIDE.Shell.Game.Action.ScriptLink", link), "General/edit", ScriptLinkCommand, tooltip, "Slot" + Id + "ScriptLink"));
		}

		actions.Add(new SlotActionViewModel(_text["TombIDE.Shell.Game.Action.ShowInExplorer"], "General/folder", ShowInExplorerCommand, _text["TombIDE.Shell.Game.Action.ShowInExplorerTooltip"], "Slot" + Id + "Show"));

		_actions = actions;
	}

	// The notice: a failed write first, then the picture that waits for a fix, then what is wrong with the picture that the project has.
	private void UpdateNotice()
	{
		var problems = new List<GameProblem>();
		NoticeViewModel? notice = null;

		if (_pending is { } pending)
		{
			notice = CreatePendingNotice(pending);

			problems.AddRange(pending.Problems.Select(problem => new GameProblem(Section, Id, Label, _problemText.Subject(problem) + ": " + _problemText.Sentence(problem, PictureFileName, VersionCount))));
		}
		else if (_state is { CountedProblems.Count: > 0 } state)
		{
			notice = CreateStateNotice(state);

			problems.AddRange(state.CountedProblems.Select(problem => new GameProblem(Section, Id, Label, _problemText.Subject(problem) + ": " + _problemText.Sentence(problem, PictureFileName, VersionCount))));
		}

		_notice = _error ?? notice;
		_problems = problems;
	}

	private string Section => IsSplash ? GameSectionIds.Splash : GameSectionIds.Images;

	private NoticeViewModel CreatePendingNotice(ImageCandidate candidate)
	{
		var footer = new List<NoticeAction> { new(_text["TombIDE.Shell.Game.Cancel"], new RelayCommand(CancelPending), AutomationId: "CancelPending") };

		if (candidate.Problems.Any(static problem => problem.HasFix))
		{
			string label = candidate.Problems.Count(static problem => problem.HasFix) > 1 ? "TombIDE.Shell.Game.FixBothAndUse" : "TombIDE.Shell.Game.FixAndUse";

			footer.Add(new NoticeAction(_text[label], new AsyncRelayCommand(FixAllAndUseAsync), IsDefault: true, AutomationId: "FixAndUse"));
		}

		return new NoticeViewModel(NoticeSeverity.Warning, _text["TombIDE.Shell.Game.Slot.NotUsedYetText"])
		{
			Title = _text.Format("TombIDE.Shell.Game.Slot.NotUsedYet", candidate.SourceName),
			AutomationId = "Slot" + Id + "Notice",
			Problems = [.. candidate.Problems.Select(problem => CreateProblemRow(problem, fix => ApplyPendingFixAsync(fix)))],
			FooterActions = footer
		};
	}

	private NoticeViewModel CreateStateNotice(ImageSlotState state)
	{
		string key = state.CountedProblems.Count == 1 ? "TombIDE.Shell.Game.Slot.HasProblemsOne" : "TombIDE.Shell.Game.Slot.HasProblems";

		return new NoticeViewModel(NoticeSeverity.Warning, _text.Format(key, Label))
		{
			AutomationId = "Slot" + Id + "Notice",
			Problems = [.. state.CountedProblems.Select(problem => CreateProblemRow(problem, fix => FixExistingAsync(fix)))]
		};
	}

	private NoticeProblem CreateProblemRow(ImageProblem problem, Func<ImageFixKind, Task> apply)
		=> new(
			_problemText.Subject(problem),
			_problemText.Sentence(problem, PictureFileName, VersionCount),
			NoticeSeverity.Warning,
			[.. problem.Fixes.Select(fix => new NoticeAction(_problemText.FixLabel(fix, problem), new AsyncRelayCommand(() => apply(fix)), AutomationId: "Fix" + fix))]);

	private async Task UseOrWaitAsync(ImageCandidate candidate, ScreenShape? shape)
	{
		if (RefuseWhileBusy())
			return;

		_pendingShape = shape;

		// A file that is not a picture is refused with its reason; it is not a picture that waits, and not a problem of the project.
		if (candidate.IsUnreadable)
		{
			_pending = null;
			_pendingShape = null;

			ShowError(_text.Format("TombIDE.Shell.Game.Slot.NotAPicture", candidate.SourceName));

			return;
		}

		if (candidate.IsReady)
		{
			_pending = null;

			await WriteCandidateAsync(candidate, shape);

			return;
		}

		_pending = candidate;

		Rebuild();
	}

	private Task WriteCandidateAsync(ImageCandidate candidate, ScreenShape? shape)
	{
		IScriptReferenceChanger scripts = _session.ScriptRequests;

		return shape is { } versionShape
			? RunAsync(async () => await _services.Images.AddVersionAsync(Current, Slot, versionShape, candidate, scripts), _text.Format("TombIDE.Shell.Game.Slot.VersionAdded", Label, versionShape.Name))
			: RunAsync(async () => await _services.Images.UseAsync(Current, Slot, candidate, scripts), _text.Format("TombIDE.Shell.Game.Slot.Used", Label));
	}

	private async Task ApplyPendingFixAsync(ImageFixKind fix)
	{
		if (_pending is not { } pending)
			return;

		ImageCandidate fixedCandidate = pending.ApplyFix(fix);

		await UseOrWaitAsync(fixedCandidate, _pendingShape);
	}

	private async Task FixAllAndUseAsync()
	{
		if (_pending is not { } pending)
			return;

		await UseOrWaitAsync(pending.ApplyDefaultFixes(), _pendingShape);
	}

	// A fix of a picture that the project has: the picture is checked as a file, the fix applied to the copy, and the copy written over the picture.
	private async Task FixExistingAsync(ImageFixKind fix)
	{
		if (!CanChange() || _state is not { } state)
			return;

		if (fix == ImageFixKind.ResetToDefault)
		{
			await ResetAsync();

			return;
		}

		if (state.PicturePath is not { } path)
			return;

		try
		{
			ImageCandidate candidate = await _services.Images.CheckAsync(Current, Slot, path);

			if (candidate.Problems.Any(problem => problem.Fixes.Contains(fix)))
				candidate = candidate.ApplyFix(fix);

			_error = null;

			await UseOrWaitAsync(candidate, shape: null);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The picture {0} could not be fixed.", path);

			ShowError(_text.Format("TombIDE.Shell.Game.Slot.ReadFailed", Path.GetFileName(path)));
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			ShowUnexpected(exception, "The picture {0} could not be fixed.", path);
		}
	}

	private void CancelPending()
	{
		_pending = null;
		_pendingShape = null;

		Rebuild();
	}

	private async Task ChangeAsync()
	{
		if (RefuseWhileBusy())
			return;

		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = _text.Format("TombIDE.Shell.Game.Slot.PickerTitle", Label),
			InitialFolderPath = Directory.Exists(_session.Root) ? _session.Root : null,
			Filters = [new FilePickerFilter(_text["TombIDE.Shell.Game.Slot.PickerFilter"], [.. Slot.Rules.AcceptedExtensions.Select(static extension => "*" + extension)])]
		};

		PickerResult picked = await _services.Dialogs.PickOpenFilesAsync(_session.DialogOwner, options);

		if (picked.FirstPath is { } file)
			await ChooseFileAsync(Path.GetFullPath(file));
	}

	private async Task AddVersionAsync()
	{
		ScreenShape shape = _shape.Selected;

		if (Slot.ShapeVersions is not { } rules || !rules.Offered.Contains(shape) || RefuseWhileBusy())
			return;

		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = _text.Format("TombIDE.Shell.Game.Slot.VersionPickerTitle", Label, shape.Name),
			InitialFolderPath = Directory.Exists(_session.Root) ? _session.Root : null,
			Filters = [new FilePickerFilter(_text["TombIDE.Shell.Game.Slot.PickerFilter"], [.. Slot.Rules.AcceptedExtensions.Select(static extension => "*" + extension)])]
		};

		PickerResult picked = await _services.Dialogs.PickOpenFilesAsync(_session.DialogOwner, options);

		if (picked.FirstPath is { } file)
			await ChooseVersionFileAsync(shape, Path.GetFullPath(file));
	}

	private async Task RemoveVersionAsync()
	{
		ScreenShape shape = _shape.Selected;

		await RunAsync(() => _services.Images.RemoveVersionAsync(Current, Slot, shape), _text.Format("TombIDE.Shell.Game.Slot.VersionRemoved", Label, shape.Name));
	}

	private Task UseBlankAsync()
		=> RunAsync(async () => await _services.Images.UseBlankAsync(Current, Slot), _text.Format("TombIDE.Shell.Game.Slot.BlankUsed", Label));

	private Task ResetAsync()
	{
		IScriptReferenceChanger scripts = _session.ScriptRequests;

		return RunAsync(async () => await _services.Images.ResetAsync(Current, Slot, scripts), _text.Format("TombIDE.Shell.Game.Slot.WasReset", Label));
	}

	private Task RemoveAsync()
		=> RunAsync(() => _services.Images.RemoveAsync(Current, Slot), _text.Format("TombIDE.Shell.Game.Slot.Removed", Label));

	private bool CanOpenScript()
		=> _state?.ScriptLocation is not null && _session.ScriptRequests.CanOpenAt;

	// The place is read again from the script as it is now, so that a script that was edited since the page was read is not shown at an old line; the studio is brought into view first, so that
	// the document opens in a studio that is shown.
	private async Task OpenScriptAsync()
	{
		ScriptLocation? location = await _services.Images.FindScriptLocationAsync(Current, Slot) ?? _state?.ScriptLocation;

		if (location is null)
			return;

		_ = _session.NavigateTo(ShellPageIds.Script);

		if (!await _session.ScriptRequests.OpenAtAsync(location))
			s_logger.Warn("The script {0} could not be opened for the slot {1}.", location.File, Id);
	}

	private void ShowInExplorer()
	{
		if (_state?.PicturePath is not { } path)
			return;

		try
		{
			_services.Starter.Reveal(path);
		}
		catch (TombIDE.Core.Processes.ProcessStartException exception)
		{
			s_logger.Warn(exception, "The file {0} could not be shown.", path);

			// The text names the file; the reason is in the log.
			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Game.ShowFailed", path));
		}
	}

	// An operation without a page (an engine update of an agent) works in the folders that this changes too.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _text);

	private async Task RunAsync(Func<Task<ImageChange?>> operation, string message)
	{
		if (RefuseWhileBusy())
			return;

		ImageChange? change;

		IsWorking = true;

		// The page is busy until the slot shows the result: the files are read again before the scope ends.
		using IDisposable scope = _busy.Begin();

		try
		{
			change = await operation();
		}
		catch (ImageSlotException exception)
		{
			s_logger.Warn(exception, "The slot {0} was not changed ({1}).", Slot.Id, exception.Problem);

			// The text names the file that the problem is about, or the slot; the message of the exception is for the log.
			ShowError(_text.Format("TombIDE.Shell.Game.Slot.Error." + exception.Problem, exception.Detail ?? Label));

			return;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The slot {0} was not changed.", Slot.Id);

			ShowError(_text.Format("TombIDE.Shell.Game.Slot.Error.WriteFailed", Label));

			return;
		}
		catch (OperationCanceledException exception)
		{
			// The project or the application is closing: the store has taken the files back, and there is nobody to tell.
			s_logger.Info(exception, "The change of the slot {0} was cancelled.", Slot.Id);

			return;
		}
		catch (Exception exception)
		{
			// The page's action boundary: whatever else a picture operation throws is logged with its context and told in words, never as the text of the exception.
			ShowUnexpected(exception, "The slot {0} could not be changed.", Slot.Id);

			return;
		}
		finally
		{
			IsWorking = false;
		}

		_error = null;
		_pending = null;
		_pendingShape = null;

		await RefreshAsync();

		if (change is not null)
			UndoOffer.Report(_services, _session, _busy, message, () => _ = UndoAsync(change));
	}

	private async Task UndoAsync(ImageChange change)
	{
		using IDisposable scope = _busy.Begin();

		try
		{
			await _services.Images.UndoAsync(Current, change, _session.ScriptRequests);
		}
		catch (Exception exception) when (exception is ImageSlotException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The change of the slot {0} could not be taken back.", Slot.Id);

			// Nothing was lost: the text names the script to save, or says that a file may be open in another program.
			string text = exception is ImageSlotException { Problem: ImageSlotProblem.ScriptUnsaved or ImageSlotProblem.ScriptEncoding } named
				? _text.Format("TombIDE.Shell.Game.Slot.Error." + named.Problem, named.Detail ?? Label)
				: _text.Format("TombIDE.Shell.Game.UndoFailed", Label);

			ShowError(text);

			// A script that is back while a file is not shows as it is now.
			await RefreshAsync();

			// The files that could not be put back are kept, and the Undo is offered again: a click tries once more, when the file is free or the script is saved. A script that does not name
			// the picture any more, or that is not UTF-8, is not mended by another try.
			if (exception is not ImageSlotException { Problem: ImageSlotProblem.ScriptNotChanged or ImageSlotProblem.ScriptEncoding })
				UndoOffer.Report(_services, _session, _busy, text, () => _ = UndoAsync(change));

			return;
		}
		catch (OperationCanceledException exception)
		{
			s_logger.Info(exception, "The undo of the slot {0} was cancelled.", Slot.Id);

			return;
		}
		catch (Exception exception)
		{
			ShowUnexpected(exception, "The change of the slot {0} could not be taken back.", Slot.Id);

			return;
		}

		// The notice of an Undo that failed before is gone when the new try succeeds.
		_error = null;

		await RefreshAsync();

		_services.Status.Report(_text.Format("TombIDE.Shell.Game.Undone", Label));
	}

	private void ShowError(string message)
	{
		_error = new NoticeViewModel(NoticeSeverity.Error, message)
		{
			AutomationId = "Slot" + Id + "Notice",
			FooterActions = [new NoticeAction(_text["TombIDE.Shell.Game.Dismiss"], new RelayCommand(DismissError), AutomationId: "DismissError")]
		};

		Rebuild();
	}

	private void DismissError()
	{
		_error = null;

		Rebuild();
	}
}
