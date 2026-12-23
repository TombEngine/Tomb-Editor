#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections;
using System.ComponentModel;
using System.Windows.Data;

namespace TombLib.WPF;

/// <summary>
/// A list that a search box filters, together with the row that is chosen in it. The chosen row is a value of the view model, and a filter never changes it: while the filter hides
/// the row, the list shows no selection, and it shows the row selected again as soon as the row is back. Bind <see cref="Items"/> and <see cref="SelectedItem"/> to the list, and set
/// <c>IsSynchronizedWithCurrentItem</c> of the list to <see langword="false"/>, because it would choose the first row by itself.
/// </summary>
/// <typeparam name="T">The type of a row.</typeparam>
public sealed class FilteredSelection<T> : ObservableObject
    where T : class
{
    private readonly ListCollectionView _items;
    private readonly Func<T?> _getChosen;
    private readonly Action<T?> _setChosen;

    /// <summary>Initializes a new instance of the <see cref="FilteredSelection{T}"/> class.</summary>
    /// <param name="rows">Every row, as a list that reports its changes.</param>
    /// <param name="matches">Whether a row passes the filter as it is now.</param>
    /// <param name="getChosen">Reads the chosen row from the view model.</param>
    /// <param name="setChosen">Gives the view model the row that the user chose in the list.</param>
    public FilteredSelection(IList rows, Func<T, bool> matches, Func<T?> getChosen, Action<T?> setChosen)
    {
        _getChosen = getChosen;
        _setChosen = setChosen;
        _items = new ListCollectionView(rows) { Filter = item => item is T row && matches(row) };
    }

    /// <summary>Raised after the list was filtered again and shows the chosen row. A list of which several rows can be selected selects the others again here.</summary>
    public event Action? Filtered;

    /// <summary>Gets whether the list is being filtered, so a change of its selection is not a choice of the user.</summary>
    public bool IsFiltering { get; private set; }

    /// <summary>Gets the rows that pass the filter.</summary>
    public ICollectionView Items => _items;

    /// <summary>Gets or sets the chosen row, or <see langword="null"/> while the filter hides it. The list cannot take the choice away from a row that it does not show.</summary>
    public T? SelectedItem
    {
        get => _getChosen() is { } chosen && IsShown(chosen) ? chosen : null;
        set
        {
            if (!IsFiltering && (value is not null || SelectedItem is not null))
                _setChosen(value);
        }
    }

    /// <summary>Tells whether the list shows a row.</summary>
    /// <param name="row">The row.</param>
    /// <returns><see langword="true"/> when the row is in the list and passed the filter when the list was filtered last.</returns>
    public bool IsShown(T row) => _items.Contains(row);

    /// <summary>Filters the list again, after the text of the search changed.</summary>
    public void Refresh()
    {
        // A list of which rows are selected would choose another one when the first is hidden.
        IsFiltering = true;

        try
        {
            // A view cannot be filtered while a cell of it is edited.
            if (_items.IsEditingItem)
                _items.CommitEdit();

            _items.Refresh();
            ShowChosen();
            Filtered?.Invoke();
        }
        finally
        {
            IsFiltering = false;
        }
    }

    /// <summary>Selects the chosen row in the list, after the view model chose another one.</summary>
    public void ShowChosen() => OnPropertyChanged(nameof(SelectedItem));
}
