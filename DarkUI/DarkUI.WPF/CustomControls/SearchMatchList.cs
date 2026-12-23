using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// The matches of a search in the drop-down of a <see cref="SearchableComboBox"/>, which owns the list and tells it what to show. It looks like the entries of the drop-down, takes the
/// keyboard focus only from Tab and reports no selection of its own.
/// </summary>
[TemplatePart(Name = "PART_ScrollViewer", Type = typeof(ScrollViewer))]
public sealed class SearchMatchList : ListBox
{
    private int _markedIndex = -1;
    private Point _mousePosition;
    private ScrollViewer? _scrollViewer;

    /// <summary>Initializes a new instance of the <see cref="SearchMatchList"/> class.</summary>
    public SearchMatchList()
        => Focusable = false;

    /// <summary>Raised with the place of a match that the user clicked.</summary>
    internal event Action<int>? MatchClicked;

    /// <summary>Gets the place of the match that the arrow keys or the mouse marked last, or <c>-1</c> for none.</summary>
    internal int MarkedIndex
    {
        get => _markedIndex;
        private set
        {
            ShowMark(false);
            _markedIndex = value;
            ShowMark(true);
        }
    }

    /// <inheritdoc/>
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _scrollViewer = GetTemplateChild("PART_ScrollViewer") as ScrollViewer;
    }

    /// <summary>
    /// Takes the width of the whole list as the smallest width, so the drop-down does not get narrower with every search. Call it while the whole list is still shown.
    /// </summary>
    internal void KeepWidth()
        => MinWidth = (Parent as FrameworkElement)?.ActualWidth ?? 0;

    /// <summary>Shows matches and scrolls to the marked one.</summary>
    /// <param name="matches">The items that were found.</param>
    /// <param name="selectedIndex">The place of the item that the drop-down list has selected, or <c>-1</c> when it is no match.</param>
    /// <param name="markedIndex">The place that the arrow keys go on from, or <c>-1</c> for none.</param>
    internal void Show(IReadOnlyList<object> matches, int selectedIndex, int markedIndex)
    {
        MarkedIndex = -1;

        ItemsSource = matches;
        SelectedIndex = selectedIndex;
        MarkedIndex = markedIndex;
        _mousePosition = Mouse.GetPosition(this);
        ScrollToMark();
    }

    /// <summary>Moves the mark as an arrow, page, Home or End key moves it in a list.</summary>
    /// <param name="key">The key.</param>
    internal void MoveMark(Key key)
    {
        if (Items.Count == 0)
            return;

        int page = Math.Max(1, GetRowsInView() - 1);

        int index = key switch
        {
            Key.Up => _markedIndex - 1,
            Key.Down => _markedIndex + 1,
            Key.PageUp => _markedIndex - page,
            Key.PageDown => _markedIndex + page,
            Key.Home => 0,
            Key.End => Items.Count - 1,
            _ => _markedIndex
        };

        MarkedIndex = Math.Clamp(index, 0, Items.Count - 1);
        ScrollToMark();
    }

    /// <summary>Marks the match whose row Tab went to; a row of another list is ignored.</summary>
    /// <param name="row">The row.</param>
    internal void MarkRow(ComboBoxItem row)
    {
        if (ItemContainerGenerator.IndexFromContainer(row) is >= 0 and var index)
            MarkedIndex = index;
    }

    /// <summary>Does nothing: the drop-down list gives the keys their meaning, and the space key selects a row in an ordinary list.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    { }

    /// <summary>Does nothing: the text belongs to the search box, and an ordinary list jumps to an entry.</summary>
    protected override void OnTextInput(TextCompositionEventArgs e)
    { }

    /// <summary>Raises nothing: the event would reach the listeners of the drop-down list as a selection of its own.</summary>
    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    { }

    /// <inheritdoc/>
    protected override bool IsItemItsOwnContainerOverride(object item)
        => false;

    /// <inheritdoc/>
    protected override DependencyObject GetContainerForItemOverride()
        => new MatchRow(this);

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, GetContent(item)!);

        if (element is not MatchRow row)
            return;

        // An implicit style belongs to one type exactly, and the rows look like the entries of a drop-down list.
        if (ItemContainerStyle is null)
            row.SetResourceReference(StyleProperty, typeof(ComboBoxItem));

        row.IsMarked = ItemContainerGenerator.IndexFromContainer(row) == _markedIndex;
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        // Rows that appear under a resting mouse make WPF report a move too.
        Point position = e.GetPosition(this);

        if (position == _mousePosition)
            return;

        _mousePosition = position;

        if (e.OriginalSource is DependencyObject source && ContainerFromElement(source) is MatchRow row)
            MarkedIndex = ItemContainerGenerator.IndexFromContainer(row);
    }

    /// <summary>Takes a click beside the rows, which the drop-down list would take for a click outside of it.</summary>
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        => e.Handled = true;

    // An element that is an item itself stays in the whole list, so its row shows its content or its text.
    private static object? GetContent(object? item)
        => item switch
        {
            ContentControl container => GetContent(container.Content),
            Visual => item.ToString(),
            _ => item
        };

    private void ShowMark(bool isMarked)
    {
        if (_markedIndex >= 0 && ItemContainerGenerator.ContainerFromIndex(_markedIndex) is MatchRow row)
            row.IsMarked = isMarked;
    }

    // The list scrolls by row, so its viewport and offset are numbers of rows.
    private int GetRowsInView()
        => _scrollViewer is null ? 1 : Math.Max(1, (int)_scrollViewer.ViewportHeight);

    private void ScrollToMark()
    {
        if (_markedIndex < 0 || !IsVisible)
            return;

        UpdateLayout();

        if (_scrollViewer is null)
            return;

        int rows = GetRowsInView();

        if (_markedIndex < _scrollViewer.VerticalOffset)
            _scrollViewer.ScrollToVerticalOffset(_markedIndex);
        else if (_markedIndex >= _scrollViewer.VerticalOffset + rows)
            _scrollViewer.ScrollToVerticalOffset(_markedIndex - rows + 1);
    }

    private sealed class MatchRow : ComboBoxItem
    {
        private readonly SearchMatchList _list;

        public MatchRow(SearchMatchList list)
            => _list = list;

        public bool IsMarked
        {
            set => IsHighlighted = value;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            e.Handled = true;
            _list.MatchClicked?.Invoke(_list.ItemContainerGenerator.IndexFromContainer(this));
        }

        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
            => e.Handled = true;
    }
}
