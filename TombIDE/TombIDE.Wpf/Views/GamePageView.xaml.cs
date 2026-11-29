using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TombIDE.Presentation.Game;
using TombIDE.Wpf.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Game page. The view does what the view models cannot: it finds which section is in view while the column scrolls (the scroll spy, <see cref="ScrollSpy"/>), scrolls to a section or a slot
/// that the page asks for (at once: the UI gets no new animation) and moves the keyboard focus to its title, and asks the page to read the files again when it is shown again.
/// </summary>
public partial class GamePageView : UserControl
{
	private GamePageViewModel? _page;

	/// <summary>
	/// Creates the view.
	/// </summary>
	public GamePageView()
	{
		InitializeComponent();

		Loaded += OnLoaded;
		Unloaded += OnUnloaded;
		DataContextChanged += OnDataContextChanged;

		Scroller.ScrollChanged += OnScrollChanged;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		Attach(DataContext as GamePageViewModel);

		// The page that is shown again reads the files of the project again: a game flow edited in the Scripting Studio, a picture replaced in the file explorer.
		if (_page is { Loaded.IsCompleted: true } page)
			_ = page.RefreshAsync();

		_ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ApplyScrollRequest);
		_ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, UpdateCurrentSection);
	}

	private void OnUnloaded(object sender, RoutedEventArgs e)
		=> Attach(null);

	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		if (IsLoaded)
			Attach(e.NewValue as GamePageViewModel);
	}

	private void Attach(GamePageViewModel? page)
	{
		if (ReferenceEquals(page, _page))
			return;

		if (_page is not null)
			_page.PropertyChanged -= OnPagePropertyChanged;

		_page = page;

		if (_page is not null)
			_page.PropertyChanged += OnPagePropertyChanged;
	}

	private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(GamePageViewModel.ScrollRequest))
			_ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ApplyScrollRequest);
	}

	private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
		=> UpdateCurrentSection();

	// The scroll spy: the section whose title is nearest the top of the viewport is the current one.
	private void UpdateCurrentSection()
	{
		if (_page is null)
			return;

		var tops = new List<(string Id, double Top)>();

		foreach ((string id, FrameworkElement element) in GetSections().Where(static entry => entry.Element.Visibility == Visibility.Visible))
			tops.Add((id, GetTop(element)));

		bool atBottom = Scroller.ScrollableHeight > 0 && Scroller.VerticalOffset >= Scroller.ScrollableHeight - 1;

		if (ScrollSpy.FindCurrent(tops, Scroller.VerticalOffset, atBottom) is { } current)
			_page.SetCurrentSection(current);
	}

	private IEnumerable<(string Id, FrameworkElement Element)> GetSections()
	{
		yield return (GameSectionIds.Project, ProjectSection);
		yield return (GameSectionIds.Icon, IconSection);
		yield return (GameSectionIds.Splash, SplashSection);
		yield return (GameSectionIds.Images, ImagesSection);
	}

	// The offset of an element from the top of the scrolled content.
	private double GetTop(FrameworkElement element)
	{
		if (!element.IsDescendantOf(Column))
			return 0;

		return element.TransformToAncestor(Column).Transform(new Point(0, 0)).Y + Column.Margin.Top;
	}

	private void ApplyScrollRequest()
	{
		if (_page?.ScrollRequest is not { } request)
			return;

		FrameworkElement? target = request.SlotId is { } slotId ? ImagesSection.FindSlot(slotId) : null;

		target ??= GetSections().FirstOrDefault(entry => entry.Id == request.SectionId).Element;

		if (target is null)
			return;

		// The layout of a section that was hidden until now has to exist before its place is known.
		UpdateLayout();

		double offset = Math.Clamp(GetTop(target) - Column.Margin.Top, 0, Math.Max(0, Scroller.ScrollableHeight));

		ScrollTo(offset);

		_page.ConsumeScrollRequest();

		if (request.FocusBars)
			_ = SplashSection.FocusBars();
		else if (request.SlotId is null)
			_ = FocusTitleOf(request.SectionId);
	}

	// A jump moves the keyboard focus to the title of the section, so that a screen reader announces it.
	private bool FocusTitleOf(string sectionId)
	{
		FrameworkElement? section = GetSections().FirstOrDefault(entry => entry.Id == sectionId).Element;

		return section is not null && FindHeader(section) is { } header && header.FocusTitle();
	}

	private static GameSectionHeader? FindHeader(DependencyObject root)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is GameSectionHeader header)
				return header;

			if (FindHeader(child) is { } found)
				return found;
		}

		return null;
	}

	private void ScrollTo(double offset)
		=> Scroller.ScrollToVerticalOffset(offset);
}
