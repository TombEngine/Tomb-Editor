using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using DarkUI.WPF.Extensions;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// A drop-down list with a search box above its entries. Typing on the list starts the search, Enter goes to the next match and selects it.
/// </summary>
/// <remarks>
/// A search only looks. The matches are shown in a list of their own (<see cref="SearchMatchList"/>) and <see cref="ItemsControl.Items"/> is never filtered, so the selected item, the index, the
/// current item of a shared collection and the other lists over that collection stay as they are. Only a match that the user takes is selected, in one step from the old item.
/// <para>While the list is open the search box keeps the keyboard focus; the arrow keys mark an entry without moving the focus.</para>
/// </remarks>
[TemplatePart(Name = "PART_SearchTextBox", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_SearchButton", Type = typeof(Button))]
[TemplatePart(Name = "PART_MatchList", Type = typeof(SearchMatchList))]
public class SearchableComboBox : ComboBox
{
	/// <summary>Identifies the <see cref="SearchText"/> dependency property.</summary>
	public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
		nameof(SearchText),
		typeof(string),
		typeof(SearchableComboBox),
		new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSearchTextChanged));

	private static readonly DependencyPropertyKey s_isPerformingSearchPropertyKey = DependencyProperty.RegisterReadOnly(
		nameof(IsPerformingSearch),
		typeof(bool),
		typeof(SearchableComboBox),
		new PropertyMetadata(false));

	/// <summary>Identifies the <see cref="IsPerformingSearch"/> dependency property.</summary>
	public static readonly DependencyProperty IsPerformingSearchProperty = s_isPerformingSearchPropertyKey.DependencyProperty;

	private SearchMatchList? _matchList;
	private ScrollViewer? _wholeList;

	// The matches as places in Items, and the place in them that the search stands on.
	private List<int> _matches = [];
	private int _position = -1;

	// The text that the matches belong to. The text in the search box can be newer: it counts from the next Enter on.
	private string _matchedText = string.Empty;

	// The items changed since the matches were found.
	private bool _areMatchesStale;

	// The arrow keys or Tab marked an entry since the last search or change of the text, so Enter means that entry.
	private bool _isMarkedByKey;

	// Tab is moving the focus, which may then go to an entry.
	private bool _isTabbing;

	/// <summary>Gets or sets the text in the search box.</summary>
	public string SearchText
	{
		get => (string)GetValue(SearchTextProperty);
		set => SetValue(SearchTextProperty, value);
	}

	/// <summary>
	/// Tells whether a search may find an item, or <see langword="null"/> when it may find all of them. The user can still choose the other items in the list.
	/// </summary>
	public Predicate<object>? IsSearchable { get; set; }

	/// <summary>
	/// Gets whether the drop-down shows the matches of a search instead of the whole list.
	/// </summary>
	public bool IsPerformingSearch
	{
		get => (bool)GetValue(IsPerformingSearchProperty);
		private set => SetValue(s_isPerformingSearchPropertyKey, value);
	}

	/// <summary>
	/// Gets the items that the search found, or an empty list when there is no search.
	/// </summary>
	public IReadOnlyList<object> Matches
	{
		get
		{
			RefreshMatches();

			return [.. _matches.Select(index => Items[index])];
		}
	}

	/// <summary>Gets the search box of the template.</summary>
	public TextBox? SearchTextBox { get; private set; }

	/// <summary>Gets the button beside the search box, which goes to the next match.</summary>
	public Button? SearchButton { get; private set; }

	private bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);

	/// <summary>
	/// Opens the drop-down and moves keyboard focus to the search box with its text selected.
	/// </summary>
	public void OpenAndFocusSearch()
	{
		Dispatcher.BeginInvoke(() =>
		{
			SetCurrentValue(IsDropDownOpenProperty, true);
			ApplyTemplate();
			UpdateLayout();
			SearchTextBox?.SelectAll();
			FocusSearchBox();
		}, DispatcherPriority.Input);
	}

	/// <summary>
	/// Goes to the next match of the text in the search box and selects it. Without a match the selection stays.
	/// </summary>
	public void FindNext()
	{
		_isMarkedByKey = false;

		if (!HasSearchText)
		{
			ClearFilter();
			return;
		}

		// The matches show before the selection changes: the selection scrolls in the whole list, which is hidden then.
		ShowMatchesOfText();
		_position = _position + 1 < _matches.Count ? _position + 1 : 0;

		if (_matches.Count == 0)
			_position = -1;

		ShowMatches();

		if (_position >= 0)
			SelectPlace(_matches[_position]);
	}

	/// <summary>
	/// Ends the search and shows the whole list again. The selection stays.
	/// </summary>
	/// <param name="clearSearchText"><see langword="true"/> to empty the search box too.</param>
	public void ClearFilter(bool clearSearchText = false)
	{
		_matches = [];
		_matchedText = string.Empty;
		_position = -1;
		_areMatchesStale = false;
		_isMarkedByKey = false;

		bool wasSearching = IsPerformingSearch;

		IsPerformingSearch = false;
		ShowMatches();

		// The whole list was hidden while the search selected its matches, so it did not scroll to them.
		if (wasSearching && IsDropDownOpen)
			ScrollToSelectedItem();

		if (clearSearchText)
			SetCurrentValue(SearchTextProperty, string.Empty);
	}

	/// <inheritdoc/>
	public override void OnApplyTemplate()
	{
		if (SearchButton is not null)
			SearchButton.Click -= SearchButton_Click;

		if (_matchList is not null)
			_matchList.MatchClicked -= TakeMatch;

		base.OnApplyTemplate();

		SearchTextBox = GetTemplateChild("PART_SearchTextBox") as TextBox;
		SearchButton = GetTemplateChild("PART_SearchButton") as Button;
		_matchList = GetTemplateChild("PART_MatchList") as SearchMatchList;
		_wholeList = GetTemplateChild("wholeList") as ScrollViewer;

		if (SearchButton is not null)
			SearchButton.Click += SearchButton_Click;

		if (_matchList is not null)
			_matchList.MatchClicked += TakeMatch;

		ShowMatches();
	}

	/// <inheritdoc/>
	protected override void OnDropDownOpened(EventArgs e)
	{
		base.OnDropDownOpened(e);

		// The drop-down opens after this call, so the search box cannot take the focus yet.
		Dispatcher.BeginInvoke(FocusSearchBox, DispatcherPriority.Input);
	}

	/// <inheritdoc/>
	protected override void OnDropDownClosed(EventArgs e)
	{
		base.OnDropDownClosed(e);
		ClearFilter(true);
	}

	/// <inheritdoc/>
	protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
	{
		base.OnItemsChanged(e);

		if (!IsPerformingSearch || _areMatchesStale)
			return;

		// Many items can change one after the other, so the search runs again when they are done.
		_areMatchesStale = true;
		Dispatcher.BeginInvoke(RefreshMatches, DispatcherPriority.DataBind);
	}

	/// <inheritdoc/>
	protected override void OnSelectionChanged(SelectionChangedEventArgs e)
	{
		base.OnSelectionChanged(e);

		if (IsPerformingSearch && !_areMatchesStale && _matchList is not null)
			_matchList.SelectedIndex = _matches.IndexOf(SelectedIndex);
	}

	/// <summary>
	/// Keeps the keyboard focus in the search box: WPF gives it to the selected entry when the list opens and to the entry under the mouse, and the next typed key would go there.
	/// Only Tab goes to the entries.
	/// </summary>
	protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
	{
		base.OnPreviewGotKeyboardFocus(e);

		if (IsDropDownOpen && !IsEditable && !_isTabbing && SearchTextBox is not null && e.NewFocus is ComboBoxItem)
			e.Handled = true;
	}

	/// <summary>
	/// Gives the keys of the open list their meaning before the search box takes them.
	/// </summary>
	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);

		if (e.Handled || !IsDropDownOpen || IsEditable)
			return;

		Key key = e.Key is Key.System ? e.SystemKey : e.Key;
		ModifierKeys modifiers = e.KeyboardDevice.Modifiers;
		bool isAltDown = modifiers.HasFlag(ModifierKeys.Alt);

		switch (key)
		{
			case Key.Enter when !isAltDown && !ReferenceEquals(e.OriginalSource, SearchButton):
				if (HasSearchText && !_isMarkedByKey)
					FindNext();
				else
					TakeMarkedEntry(e);

				break;

			case Key.F4 when !isAltDown:
			case Key.Up or Key.Down when isAltDown:
				if (HasSearchText && !_isMarkedByKey)
					SetCurrentValue(IsDropDownOpenProperty, false);
				else
					TakeMarkedEntry(e);

				break;

			case Key.Up or Key.Down or Key.PageUp or Key.PageDown when !isAltDown:
			case Key.Home or Key.End or Key.Left or Key.Right when modifiers is ModifierKeys.None && string.IsNullOrEmpty(SearchText):
				MarkEntry(key, e);
				break;

			default:
				return;
		}

		e.Handled = true;
	}

	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (IsEditable)
		{
			base.OnKeyDown(e);
			return;
		}

		if (IsDropDownOpen)
		{
			// The other keys of the open list were taken in the preview phase, and WPF would use the ones that are left on the whole list, which a search hides.
			if (e.Key is Key.Escape)
				base.OnKeyDown(e);
			else if (e.Key is Key.Tab && e.KeyboardDevice.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
				e.Handled = MoveFocusByTab(e.KeyboardDevice.Modifiers is ModifierKeys.Shift);
			else if (e.Key is Key.Left or Key.Right or Key.Home or Key.End)
				e.Handled = true;

			return;
		}

		// The control is the tab stop (its arrow button is not), so Space opens the list as it did on the button.
		if (e.Key is Key.Space && ReferenceEquals(e.OriginalSource, this) && e.KeyboardDevice.Modifiers is ModifierKeys.None)
		{
			SetCurrentValue(IsDropDownOpenProperty, true);
			e.Handled = true;
			return;
		}

		base.OnKeyDown(e);
	}

	/// <summary>
	/// Puts text that is typed on the list into the search box, and opens the list for it. This takes the place of the letter jump of WPF, which would change the selection.
	/// </summary>
	/// <remarks>
	/// The text and not the key starts the search, so a dead key or an input method has already made its text.
	/// </remarks>
	protected override void OnTextInput(TextCompositionEventArgs e)
	{
		if (IsEditable || SearchTextBox is not { } searchTextBox)
		{
			base.OnTextInput(e);
			return;
		}

		if (e.Handled || string.IsNullOrEmpty(e.Text) || e.Text.Any(char.IsControl) || (string.IsNullOrWhiteSpace(e.Text) && string.IsNullOrEmpty(SearchText)))
			return;

		SetCurrentValue(IsDropDownOpenProperty, true);

		if (!IsDropDownOpen)
			return;

		FocusSearchBox();
		searchTextBox.SelectedText = e.Text;
		searchTextBox.Select(searchTextBox.SelectionStart + searchTextBox.SelectionLength, 0);
		e.Handled = true;
	}

	private static void OnSearchTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var list = (SearchableComboBox)d;

		list._isMarkedByKey = false;

		if (list.IsPerformingSearch && !list.HasSearchText)
			list.ClearFilter();
	}

	private void SearchButton_Click(object sender, RoutedEventArgs e)
		=> FindNext();

	private void FocusSearchBox()
	{
		if (IsDropDownOpen)
			SearchTextBox?.Focus();
	}

	private void ScrollToSelectedItem()
	{
		if (SelectedIndex < 0)
			return;

		if (ItemContainerGenerator.ContainerFromIndex(SelectedIndex) is FrameworkElement entry)
		{
			entry.BringIntoView();
			return;
		}

		// A list that makes only the entries in view has none for the item yet.
		UpdateLayout();
		_wholeList.FindVisualDescendants<VirtualizingPanel>().FirstOrDefault()?.BringIndexIntoViewPublic(SelectedIndex);
	}

	private bool MoveFocusByTab(bool isBackward)
	{
		if (Keyboard.FocusedElement is not UIElement focused)
			return false;

		_isTabbing = true;

		try
		{
			bool isMoved = focused.MoveFocus(new TraversalRequest(isBackward ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));

			if (Keyboard.FocusedElement is ComboBoxItem entry && IsKeyboardFocusWithin)
			{
				// WPF marks the entry of the whole list by itself.
				_matchList?.MarkRow(entry);
				_isMarkedByKey = true;
			}

			return isMoved;
		}
		finally
		{
			_isTabbing = false;
		}
	}

	private void MarkEntry(Key key, KeyEventArgs e)
	{
		// The key goes through the matches of the text that is there now, also when Enter did not search for it yet.
		if (HasSearchText)
		{
			ShowMatchesOfText();
			_matchList?.MoveMark(key);
			_isMarkedByKey = _matches.Count > 0;
		}
		else
		{
			base.OnKeyDown(e);
			_isMarkedByKey = true;
		}

		// The mark moves without the focus, which Tab can have left on an entry.
		FocusSearchBox();
	}

	private void TakeMarkedEntry(KeyEventArgs e)
	{
		if (IsPerformingSearch)
			TakeMatch(_matchList?.MarkedIndex ?? -1);
		else
			base.OnKeyDown(e);
	}

	private void TakeMatch(int position)
	{
		if (_matchList is not null && position >= 0 && position < _matches.Count)
		{
			int index = _areMatchesStale ? Items.IndexOf(_matchList.Items[position]) : _matches[position];

			if (index >= 0)
				SelectPlace(index);
		}

		SetCurrentValue(IsDropDownOpenProperty, false);
	}

	// A view model can take the entry and clear or replace its value at once. The place stays then while the item is another one, so the same place is no change, but the item is.
	private void SelectPlace(int index)
	{
		if (SelectedIndex == index && !Equals(SelectedItem, Items[index]))
			SetCurrentValue(SelectedItemProperty, Items[index]);
		else
			SetCurrentValue(SelectedIndexProperty, index);
	}

	// Shows what the text in the search box finds. The search stands before the first match when the text is a new one.
	private void ShowMatchesOfText()
	{
		if (IsPerformingSearch && SearchText == _matchedText)
		{
			RefreshMatches();
			return;
		}

		_matchedText = SearchText;
		_position = -1;
		FindMatches();

		if (!IsPerformingSearch)
			_matchList?.KeepWidth();

		IsPerformingSearch = true;
		ShowMatches();
	}

	private void RefreshMatches()
	{
		if (!_areMatchesStale)
			return;

		FindMatches();
		_position = _matches.IndexOf(SelectedIndex);
		ShowMatches();
	}

	private void ShowMatches()
	{
		if (_matchList is null)
			return;

		// New rows take the place of the row that Tab gave the focus to.
		if (_matchList.IsKeyboardFocusWithin)
			FocusSearchBox();

		_matchList.Show([.. _matches.Select(index => Items[index])], _matches.IndexOf(SelectedIndex), _position);
	}

	// Texts that contain the searched text, or texts with one wrong letter when there are none.
	private void FindMatches()
	{
		_areMatchesStale = false;
		_matches = FindIndices(text => text.Contains(_matchedText, StringComparison.OrdinalIgnoreCase));

		if (_matches.Count > 0)
			return;

		string searchedText = _matchedText.ToLower();

		// Every text is one wrong letter away from a single letter.
		if (searchedText.Length > 1)
			_matches = FindIndices(text => Levenshtein.DistanceSubstring(text.ToLower(), searchedText, out _) < 2);
	}

	private List<int> FindIndices(Predicate<string> isMatch)
	{
		var indices = new List<int>();

		for (int i = 0; i < Items.Count; i++)
		{
			if (Items[i] is { } item && IsSearchable?.Invoke(item) != false && isMatch(GetText(item)))
				indices.Add(i);
		}

		return indices;
	}

	// The text that the list shows for an item.
	private string GetText(object item)
	{
		object? content = item is ContentControl container ? container.Content : item;

		if (content is not null && !string.IsNullOrEmpty(DisplayMemberPath) && TypeDescriptor.GetProperties(content).Find(DisplayMemberPath, false) is { } property)
			content = property.GetValue(content);

		return content?.ToString() ?? string.Empty;
	}
}
