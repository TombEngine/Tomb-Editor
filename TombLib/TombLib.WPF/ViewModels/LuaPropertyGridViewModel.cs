#nullable enable

// ViewModel for the Lua property grid control.
// Manages a collection of LuaPropertyRowViewModels populated from XML property definitions
// and current values from a LuaPropertyContainer.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib.LuaProperties;

namespace TombLib.WPF.ViewModels;

/// <summary>
/// ViewModel for the <see cref="Views.LuaPropertyGridControl"/>.
/// Displays property definitions for a specific object type, populated
/// with current values from a <see cref="LuaPropertyContainer"/>.
/// </summary>
public partial class LuaPropertyGridViewModel : ObservableObject
{
    /// <summary>
    /// All property rows, grouped by category.
    /// </summary>
    public ObservableCollection<LuaPropertyRowViewModel> Properties { get; }
        = new ObservableCollection<LuaPropertyRowViewModel>();

    /// <summary>
    /// Distinct categories present in the current property set.
    /// Empty string represents uncategorized properties.
    /// </summary>
    public IEnumerable<string> Categories =>
        Properties.Select(p => p.Category).Distinct().OrderBy(c => string.IsNullOrEmpty(c) ? "~" : c);

    /// <summary>
    /// Returns properties grouped by category.
    /// Uncategorized properties (empty category) come first.
    /// </summary>
    public IEnumerable<IGrouping<string, LuaPropertyRowViewModel>> GroupedProperties =>
        Properties.GroupBy(p => p.Category).OrderBy(g => string.IsNullOrEmpty(g.Key) ? "" : g.Key);

    /// <summary>
    /// True if no properties are currently loaded.
    /// </summary>
    public bool IsEmpty => Properties.Count == 0;

    /// <summary>
    /// Whether the rows without a category sit in a box of their own. A host that already puts the grid in a box turns it off.
    /// </summary>
    public bool FramesUncategorizedRows { get; init; } = true;

    /// <summary>
    /// Fired when any property value changes. The sender is the modified row ViewModel.
    /// </summary>
    public event EventHandler? PropertyValueChanged;

    /// <summary>
    /// Fired when an edit that tried out several values has ended (see <see cref="Edit"/>). The sender is the edited row ViewModel.
    /// </summary>
    public event EventHandler? EditEnded;

    /// <summary>
    /// Gets a value indicating whether an edit is open whose values are only tried out so far.
    /// </summary>
    public bool IsEditOpen { get; private set; }

    /// <summary>
    /// Runs an edit of one row that tries out several values before it ends with the chosen one, such as the color picker. Every value fires <see cref="PropertyValueChanged"/>, and
    /// <see cref="EditEnded"/> tells a host with an undo history that the values belong together.
    /// </summary>
    /// <param name="row">The edited row.</param>
    /// <param name="edit">The edit.</param>
    public void Edit(LuaPropertyRowViewModel row, Action edit)
    {
        IsEditOpen = true;

        try
        {
            edit();
        }
        finally
        {
            IsEditOpen = false;
            EditEnded?.Invoke(row, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Status message displayed when the property grid is empty.
    /// </summary>
    [ObservableProperty]
    private string _statusMessage = "No properties defined for this object type.";

    /// <summary>
    /// The display title for the property grid header.
    /// </summary>
    [ObservableProperty]
    private string _title = "Properties";

    /// <summary>
    /// The currently bound property container (set during Load).
    /// </summary>
    private LuaPropertyContainer? _container;

    private readonly Action<string>? _copyText;

    /// <param name="copyText">Puts text on the clipboard, or <see langword="null"/> for the clipboard of the user.</param>
    public LuaPropertyGridViewModel(Action<string>? copyText = null)
        => _copyText = copyText;

    /// <summary>
    /// Loads property definitions for the given object type and populates current values
    /// from the provided container. If container is null, defaults are used.
    /// </summary>
    /// <param name="definitions">Property definitions for this object type (from XML catalog).</param>
    /// <param name="container">Existing property container with saved values, or null.</param>
    /// <param name="globalDefaults">Optional global defaults from the wad2 object type.
    /// When provided, these values override XML catalog defaults for display and reset purposes.</param>
    /// <param name="isOCBSet">If true, the associated ItemInstance has a non-zero OCB value.
    /// Properties with ReplacesOCB=true will be disabled and grayed out.</param>
    public void Load(List<LuaPropertyDefinition> definitions, LuaPropertyContainer? container, LuaPropertyContainer? globalDefaults = null, bool isOCBSet = false)
    {
        Properties.Clear();
        _container = container;

        if (definitions is null || definitions.Count == 0)
        {
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(GroupedProperties));
            OnPropertyChanged(nameof(Categories));
            return;
        }

        foreach (var definition in definitions)
        {
            if (!definition.IsValid)
                continue;

            // Resolve global default from wad2 (if available) for this property.
            string? wadDefault = globalDefaults?.GetValue(definition.InternalName);

            // Get the current instance value from container, falling back to
            // wad2 global default, then XML catalog default.
            string currentValue = container?.GetValue(definition.InternalName) ?? definition.GetEffectiveDefault(wadDefault);

            var row = new LuaPropertyRowViewModel(definition, currentValue, wadDefault, _copyText);
            row.ValueChanged += OnRowValueChanged;

            // Disable and gray out properties that conflict with a non-zero OCB.
            if (isOCBSet && definition.ReplacesOCB)
                row.IsEnabled = false;

            Properties.Add(row);
        }

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(GroupedProperties));
        OnPropertyChanged(nameof(Categories));
    }

    /// <summary>
    /// Writes all current values back to the provided container.
    /// Only values that differ from defaults are written.
    /// </summary>
    public void SaveTo(LuaPropertyContainer container)
    {
        if (container is null)
            return;

        container.Clear();

        foreach (var row in Properties)
        {
            // Only store values that differ from their defaults.
            container.SetUnlessDefault(row.Definition.InternalName, row.BoxedValue, row.EffectiveDefault);
        }
    }

    /// <summary>
    /// Returns a new container with all modified values.
    /// </summary>
    public LuaPropertyContainer ToContainer()
    {
        var container = new LuaPropertyContainer();
        SaveTo(container);
        return container;
    }

    /// <summary>
    /// Resets all properties to their default values.
    /// </summary>
    [RelayCommand]
    public void ResetAll()
    {
        foreach (var row in Properties)
            row.ResetToDefault();
    }

    /// <summary>
    /// Clears the property grid.
    /// </summary>
    public void Clear()
    {
        foreach (var row in Properties)
            row.ValueChanged -= OnRowValueChanged;

        Properties.Clear();
        _container = null;

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(GroupedProperties));
        OnPropertyChanged(nameof(Categories));
    }

    private void OnRowValueChanged(object? sender, EventArgs e)
    {
        // Write back to container immediately when a value changes.
        if (sender is LuaPropertyRowViewModel row && _container is not null)
            _container.SetUnlessDefault(row.Definition.InternalName, row.BoxedValue, row.EffectiveDefault);

        PropertyValueChanged?.Invoke(sender, e);
    }
}
