using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The one region of the shell that shows notices, under the title bar and over the page: the update notice of the suite first, then the notices of the page in front
/// (<see cref="ShellPageViewModel.Notices"/>). The view shows them as bands one under the other with one spacing, and shows nothing, not even its margin, while there is no notice
/// that was not dismissed. A page never hosts a band of its own, so it never needs to know whether the shell shows another one above it.
/// </summary>
public sealed class NoticeRegionViewModel : ObservableObject
{
	private readonly TitleBarViewModel _titleBar;

	private ShellPageViewModel? _page;
	private NoticeViewModel[] _tracked = [];
	private IReadOnlyList<NoticeViewModel> _items = [];

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="titleBar">The title bar, which knows the update notice of the suite.</param>
	public NoticeRegionViewModel(TitleBarViewModel titleBar)
	{
		_titleBar = titleBar;

		titleBar.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(TitleBarViewModel.UpdateNotice))
				Refresh();
		};
	}

	/// <summary>Gets the notices that show, from the top: the update notice, then the notices of the page. A dismissed notice is not in the list.</summary>
	public IReadOnlyList<NoticeViewModel> Items
	{
		get => _items;
		private set
		{
			if (SetProperty(ref _items, value))
				OnPropertyChanged(nameof(HasItems));
		}
	}

	/// <summary>Gets a value indicating whether any notice shows; the region has no size while it does not.</summary>
	public bool HasItems => _items.Count > 0;

	/// <summary>
	/// Follows the page in front: its notices join the update notice, and the notices of the page that was in front leave.
	/// </summary>
	/// <param name="page">The page in front, or <see langword="null"/> when the main region shows something that is not a page of a session (the start pages, the loading surface).</param>
	public void ShowPage(ShellPageViewModel? page)
	{
		if (ReferenceEquals(_page, page))
			return;

		if (_page is not null)
			_page.PropertyChanged -= OnPagePropertyChanged;

		_page = page;

		if (_page is not null)
			_page.PropertyChanged += OnPagePropertyChanged;

		Refresh();
	}

	private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellPageViewModel.Notices))
			Refresh();
	}

	private void OnNoticePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(NoticeViewModel.IsDismissed))
			Refresh();
	}

	private void Refresh()
	{
		foreach (NoticeViewModel notice in _tracked)
			notice.PropertyChanged -= OnNoticePropertyChanged;

		_tracked = [.. new[] { _titleBar.UpdateNotice }.Concat(_page?.Notices ?? []).OfType<NoticeViewModel>()];

		foreach (NoticeViewModel notice in _tracked)
			notice.PropertyChanged += OnNoticePropertyChanged;

		Items = [.. _tracked.Where(static notice => !notice.IsDismissed)];
	}
}
