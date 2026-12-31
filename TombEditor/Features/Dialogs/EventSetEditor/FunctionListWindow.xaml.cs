#nullable enable

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>Searchable popup list of node functions: sections of functions, a search box and the description of the selected function.</summary>
public partial class FunctionListWindow : Window
{
    private readonly List<FunctionTreeNode> _sections = [];
    private readonly ObservableCollection<FunctionTreeNode> _shownSections = [];

    // The sections that were open before the search, which opens the ones with a match, or null without a search.
    private HashSet<FunctionTreeNode>? _openSections;

    // The row that the user selected last. The search can hide it.
    private FunctionTreeNode? _selectedNode;
    private bool _isFiltering;
    private bool _closing;

    /// <summary>Gets the function that was chosen, or null when the list was dismissed.</summary>
    public NodeFunction? ChosenFunction { get; private set; }

    /// <summary>Creates the list.</summary>
    /// <param name="functions">The functions to choose from.</param>
    /// <param name="pointer">The place of the pointer, in pixels of the screen.</param>
    public FunctionListWindow(IEnumerable<NodeFunction> functions, Point pointer)
    {
        InitializeComponent();

        foreach (var group in functions.GroupBy(f => f.Section))
        {
            var section = new FunctionTreeNode(string.IsNullOrEmpty(group.Key) ? "Misc" : group.Key);

            // Conditions are listed before actions inside every section.
            foreach (var function in group.OrderBy(f => !f.Conditional))
                section.Children.Add(new FunctionTreeNode(function.Name ?? string.Empty, function));

            section.Show(section.Children);
            _sections.Add(section);
            _shownSections.Add(section);
        }

        functionTree.ItemsSource = _shownSections;
        RowDoubleClick.SetCommand(functionTree, new RelayCommand(ApplySelected));

        // The window opens with its top-left corner at the pointer, kept inside the screen.
        PixelPlacement.OpenAt(this, pointer, pointer);

        Loaded += (_, _) => searchBox.Focus();
        // Closed after the activation change has finished: closing during it hands the focus to another application.
        Deactivated += (_, _) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => CloseWith(null)));
    }

    private void CloseWith(NodeFunction? function)
    {
        if (_closing)
            return;

        _closing = true;
        ChosenFunction = function;
        var owner = Owner;
        Close();

        // After a choice or Escape the editor takes the focus back; after a click elsewhere it keeps what the user picked.
        if (function is not null || Keyboard.IsKeyDown(Key.Escape))
            owner?.Activate();
    }

    // Shows the functions that match and their sections, which are open during a search. The selected row stays the selected one while the search hides it.
    private void FilterNodes(string text)
    {
        bool isSearching = text.Length > 0;
        bool hasExactMatch = isSearching && _sections.Any(section => section.Children.Any(HasText));

        _isFiltering = true;

        try
        {
            if (isSearching)
                _openSections ??= [.. _sections.Where(static section => section.IsExpanded)];

            _shownSections.Clear();

            foreach (FunctionTreeNode section in _sections)
            {
                section.IsSelected = false;
                section.Show(section.Children.Where(node => !isSearching || (hasExactMatch ? HasText(node) : IsNear(node))));

                foreach (FunctionTreeNode child in section.Children)
                    child.IsSelected = false;

                if (isSearching)
                    section.IsExpanded = true;
                else if (_openSections is not null)
                    section.IsExpanded = _openSections.Contains(section) || (_selectedNode is { } node && section.Children.Contains(node));

                if (section.ShownChildren.Count > 0)
                    _shownSections.Add(section);
            }

            if (!isSearching)
                _openSections = null;

            if (_selectedNode is { } selected && IsShown(selected))
                selected.IsSelected = true;

            functionTree.UpdateLayout();
        }
        finally
        {
            _isFiltering = false;
        }

        ShowDescription();

        bool HasText(FunctionTreeNode node) => node.Text.Contains(text, StringComparison.OrdinalIgnoreCase);

        bool IsNear(FunctionTreeNode node)
            => node.Text.Length > 0 && Levenshtein.DistanceSubstring(node.Text.ToLowerInvariant(), text.ToLowerInvariant(), out _) < 2;
    }

    private bool IsShown(FunctionTreeNode node)
        => _shownSections.Any(section => section == node || section.ShownChildren.Contains(node));

    private void ApplySelected()
    {
        if (_selectedNode is { Function: { } function } node && IsShown(node))
            CloseWith(function);
    }

    private void FunctionTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        // The tree selects another row when the search takes the selected one away.
        if (_isFiltering)
            return;

        _selectedNode = e.NewValue as FunctionTreeNode;
        ShowDescription();
    }

    private void ShowDescription()
        => descriptionText.Text = _selectedNode is { Function: { } function } node && IsShown(node) ? TextExtensions.SingleLineToMultiLine(function.Description) : string.Empty;

    private void SearchBox_SearchTextChanged(object? sender, EventArgs e) => FilterNodes(searchBox.SearchText);

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        // The box takes the key while it has a text to clear.
        if (e.Key == Key.Escape)
            CloseWith(null);
    }

    private void ExpandButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var section in _sections)
            section.IsExpanded = true;
    }

    private void FunctionTree_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            ApplySelected();
        else if (e.Key == Key.Escape)
            CloseWith(null);
    }

    /// <summary>A section or a function of the list.</summary>
    private sealed class FunctionTreeNode(string text, NodeFunction? function = null) : INotifyPropertyChanged
    {
        private bool _isExpanded;
        private bool _isSelected;

        public string Text { get; } = text;

        public NodeFunction? Function { get; } = function;

        public string Kind => Function is null ? "Section" : Function.Conditional ? "Condition" : "Action";

        public List<FunctionTreeNode> Children { get; } = [];

        /// <summary>Gets the children that the search shows.</summary>
        public ObservableCollection<FunctionTreeNode> ShownChildren { get; } = [];

        public bool IsExpanded
        {
            get => _isExpanded;
            set => Set(ref _isExpanded, value, nameof(IsExpanded));
        }

        public bool IsSelected
        {
            get => _isSelected;
            set => Set(ref _isSelected, value, nameof(IsSelected));
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public void Show(IEnumerable<FunctionTreeNode> children)
        {
            ShownChildren.Clear();

            foreach (FunctionTreeNode child in children)
                ShownChildren.Add(child);
        }

        private void Set(ref bool field, bool value, string name)
        {
            if (field == value)
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
