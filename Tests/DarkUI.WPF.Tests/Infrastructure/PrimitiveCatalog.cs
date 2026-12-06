using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The primitives and keyed variants of DarkUI.WPF that the guard tests cover, with the states that their templates draw.
/// This list is the "primitive and state list" that the size and pixel goldens pin (plan, phase 0). A primitive that is missing here
/// has no golden: add it here and regenerate on purpose.
/// </summary>
internal static class PrimitiveCatalog
{
    private static readonly PrimitiveState[] s_buttonStates = [PrimitiveState.Hover, PrimitiveState.Pressed, PrimitiveState.Focused, PrimitiveState.Disabled, PrimitiveState.Default];
    private static readonly PrimitiveState[] s_flatButtonStates = [PrimitiveState.Hover, PrimitiveState.Pressed, PrimitiveState.Disabled];
    private static readonly PrimitiveState[] s_toggleButtonStates = [PrimitiveState.Hover, PrimitiveState.Pressed, PrimitiveState.Checked, PrimitiveState.Disabled];
    private static readonly PrimitiveState[] s_checkStates = [PrimitiveState.Hover, PrimitiveState.Pressed, PrimitiveState.Checked, PrimitiveState.Focused, PrimitiveState.Disabled];
    private static readonly PrimitiveState[] s_disabledOnly = [PrimitiveState.Disabled];

    private static readonly PrimitiveState[] s_flatToggleStates = [PrimitiveState.Hover, PrimitiveState.Pressed, PrimitiveState.Checked, PrimitiveState.CheckedHover, PrimitiveState.Disabled];
    private static readonly PrimitiveState[] s_statusStates = [PrimitiveState.StatusInformation, PrimitiveState.StatusSuccess, PrimitiveState.StatusWarning, PrimitiveState.StatusError];
    private static readonly PrimitiveState[] s_noticeStates = [PrimitiveState.StatusSuccess, PrimitiveState.StatusWarning, PrimitiveState.StatusError];

    private static readonly ContentKind[] s_withIconAndText = [ContentKind.Empty, ContentKind.Text, ContentKind.Icon, ContentKind.Rectangle, ContentKind.IconAndText];
    private static readonly ContentKind[] s_textOnly = [ContentKind.Empty, ContentKind.Text];
    private static readonly ContentKind[] s_emptyOnly = [ContentKind.Empty];

    private static readonly Lazy<IReadOnlyList<Primitive>> s_all = new(Build);

    public static IReadOnlyList<Primitive> All => s_all.Value;

    private static IReadOnlyList<Primitive> Build()
    {
        return
        [
            // Buttons.
            MakeButton("Button", style: null, s_buttonStates),
            MakeButton("Button.WithIconAndText", "ButtonWithIconAndText", s_flatButtonStates, s_withIconAndText),
            MakeButton("Button.WithIconOnly", "ButtonWithIconOnly", s_flatButtonStates),
            MakeButton("Button.FlatIconOnly", "ButtonFlatIconOnly", s_flatButtonStates),
            MakeButton("Button.FlatIconAndText", "ButtonFlatIconAndText", s_flatButtonStates, s_withIconAndText),
            MakeButton("Button.FlatLargeIconOnly", "ButtonFlatLargeIconOnly", s_flatButtonStates),
            MakeButton("Button.ToolBar", ToolBar.ButtonStyleKey, s_flatButtonStates),

            MakeToggle("ToggleButton", style: null, s_toggleButtonStates),
            MakeToggle("ToggleButton.WithIconAndText", "ToggleButtonWithIconAndText", [PrimitiveState.Hover, PrimitiveState.Checked, PrimitiveState.Disabled], s_withIconAndText),
            MakeToggle("ToggleButton.WithIconOnly", "ToggleButtonWithIconOnly", [PrimitiveState.Hover, PrimitiveState.Checked, PrimitiveState.Disabled]),
            MakeToggle("ToggleButton.ToolBar", ToolBar.ToggleButtonStyleKey, [PrimitiveState.Hover, PrimitiveState.Checked, PrimitiveState.Disabled]),

            // Check boxes and radio buttons.
            new Primitive
            {
                Name = "CheckBox",
                Create = content => new CheckBox { Content = ElementKit.CreateContent(content) },
                Parts = Named("box", "boxBorder"),
                States = s_checkStates
            },
            new Primitive
            {
                Name = "CheckBox.DataGrid",
                Create = content => new CheckBox { Style = ElementKit.FindStyle("DataGridCheckBoxStyle"), Content = ElementKit.CreateContent(content) },
                Contents = s_emptyOnly,
                States = [PrimitiveState.Hover, PrimitiveState.Checked, PrimitiveState.Disabled],
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "RadioButton",
                Create = content => new RadioButton { Content = ElementKit.CreateContent(content) },
                Parts = Named("box", "boxBorder"),
                States = s_checkStates
            },

            // Inputs.
            new Primitive
            {
                Name = "TextBox",
                Create = content => new TextBox { Text = content == ContentKind.Text ? ElementKit.SampleText : string.Empty },
                Contents = s_textOnly,
                States = s_disabledOnly,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "TextBox.FlatDark",
                Create = content => new TextBox { Style = ElementKit.FindStyle("FlatDarkTextBox"), Text = content == ContentKind.Text ? ElementKit.SampleText : string.Empty },
                Contents = s_textOnly,
                States = s_disabledOnly,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "ComboBox",
                Create = content => MakeComboBox(new ComboBox(), content),
                Parts = Named("arrow", "arrowDown"),
                States = s_disabledOnly,
                PopupChild = element => ElementKit.FindFirst<Popup>(element)?.Child as FrameworkElement,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "SearchableComboBox",
                Create = content => MakeComboBox(new SearchableComboBox(), content),
                Contents = s_textOnly,
                States = s_disabledOnly,
                PopupChild = element => ElementKit.FindFirst<Popup>(element)?.Child as FrameworkElement,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "AutoCompleteBox",
                Create = content => new AutoCompleteBox { Text = content == ContentKind.Text ? ElementKit.SampleText : string.Empty, ItemsSource = new[] { ElementKit.SampleText } },
                Contents = s_textOnly,
                States = s_disabledOnly,
                PopupChild = element => ElementKit.FindFirst<Popup>(element)?.Child as FrameworkElement,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "NumericUpDown",
                Create = _ => new NumericUpDown { Value = 5, Minimum = 0, Maximum = 10, FormatString = " " },
                Parts = [.. Named("increase", "PART_IncreaseButton"), .. Named("decrease", "PART_DecreaseButton")],
                Contents = s_emptyOnly,
                States = [PrimitiveState.Hover, PrimitiveState.Pressed, PrimitiveState.Disabled],
                StateTarget = (element, state) => state == PrimitiveState.Disabled ? element : ((NumericUpDown)element).IncreaseButton,
                PixelContent = ContentKind.Empty,
                Cell = new Size(104, 40)
            },
            new Primitive
            {
                Name = "ColorPickerButton",
                Create = _ => new ColorPickerButton { SelectedColor = Colors.Orange },
                Contents = s_emptyOnly,
                States = [PrimitiveState.Hover, PrimitiveState.Focused, PrimitiveState.Disabled],
                PixelContent = ContentKind.Empty
            },

            // Range controls.
            new Primitive
            {
                Name = "ProgressBar",
                HidesTemplateText = true,
                Create = _ => new ProgressBar { Minimum = 0, Maximum = 100, Value = 50 },
                Contents = s_emptyOnly,
                States = [],
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "ProgressBar.TombRaiderBar",
                HidesTemplateText = true,
                Create = _ => new ProgressBar { Style = ElementKit.FindStyle("TombRaiderBar"), Minimum = 0, Maximum = 100, Value = 50 },
                Contents = s_emptyOnly,
                States = [],
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "Slider.Horizontal",
                Create = _ => new Slider { Minimum = 0, Maximum = 100, Value = 50 },
                Contents = s_emptyOnly,
                States = [],
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "Slider.Vertical",
                Create = _ => new Slider { Minimum = 0, Maximum = 100, Value = 50, Orientation = Orientation.Vertical },
                Contents = s_emptyOnly,
                States = [],
                PixelContent = ContentKind.Empty,
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "ScrollBar.Vertical",
                Create = _ => new ScrollBar { Orientation = Orientation.Vertical, Minimum = 0, Maximum = 100, ViewportSize = 20, Value = 30 },
                Contents = s_emptyOnly,
                States = [PrimitiveState.Disabled],
                PixelContent = ContentKind.Empty,
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "ScrollBar.Horizontal",
                Create = _ => new ScrollBar { Orientation = Orientation.Horizontal, Minimum = 0, Maximum = 100, ViewportSize = 20, Value = 30 },
                Contents = s_emptyOnly,
                States = [PrimitiveState.Disabled],
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "ScrollViewer",
                Create = _ => new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Visible, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Content = new Rectangle { Width = 300, Height = 300, Fill = Brushes.Gray } },
                Contents = s_emptyOnly,
                Slot = new Size(100, 100),
                Cell = new Size(104, 104),
                PixelContent = ContentKind.Empty
            },

            // Text.
            new Primitive
            {
                Name = "Label",
                Create = content => new Label { Content = ElementKit.CreateContent(content) },
                States = []
            },
            new Primitive
            {
                Name = "TextBlock",
                DrawsPixels = false,
                Create = content => new TextBlock { Text = content == ContentKind.Text ? ElementKit.SampleText : string.Empty },
                Contents = s_textOnly,
                States = [],
                PixelContent = ContentKind.Empty
            },

            // Containers.
            new Primitive
            {
                Name = "GroupBox",
                Create = content => MakeGroupBox(new GroupBox(), content),
                States = [],
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "GroupBox.Section",
                Create = content => MakeGroupBox(new GroupBox { Style = ElementKit.FindStyle("SectionGroupBox") }, content),
                States = [],
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "TabControl",
                Create = MakeTabControl,
                States = [PrimitiveState.Disabled],
                Parts = Part("item", element => ElementKit.FindFirst<TabItem>(element)),
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "TabControl.Sidebar",
                Create = MakeSidebarTabControl,
                States = [PrimitiveState.Disabled],
                Parts = Part("item", element => ElementKit.FindFirst<TabItem>(element)),
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "StatusBar",
                Create = content => { var bar = new StatusBar(); bar.Items.Add(new StatusBarItem { Content = ElementKit.CreateContent(content) }); return bar; },
                Parts = Part("item", element => ElementKit.FindFirst<StatusBarItem>(element)),
                Cell = new Size(104, 40)
            },
            new Primitive
            {
                Name = "ToolBar",
                Create = MakeToolBar,
                Contents = [ContentKind.Empty, ContentKind.Icon, ContentKind.Rectangle],
                States = [PrimitiveState.Disabled],
                Parts = Part("button", element => ElementKit.FindFirst<Button>(element)),
                Cell = new Size(120, 40)
            },

            // Lists.
            new Primitive
            {
                Name = "ListBox",
                Create = MakeListBox,
                States = [PrimitiveState.Selected, PrimitiveState.Disabled, PrimitiveState.Hover],
                // The hover goes on the second item, which is not selected: the first is the one that the Selected state selects.
                StateTarget = (element, state) => state == PrimitiveState.Hover ? ElementKit.Descendants(element).OfType<ListBoxItem>().ElementAt(1) : element,
                Parts = Part("item", element => ElementKit.FindFirst<ListBoxItem>(element)),
                Cell = new Size(104, 70)
            },
            new Primitive
            {
                Name = "TreeView",
                Create = content => MakeTreeView(content, styled: true),
                States = [PrimitiveState.Disabled],
                Parts = Part("item", element => ElementKit.FindFirst<TreeViewItem>(element)),
                Cell = new Size(104, 70)
            },
            new Primitive
            {
                // The AlternatingTreeView of two dialogs of Tomb Editor has no style of its own; it draws the default style of the system. Pinned as found.
                Name = "TreeView.AlternatingUnstyled",
                Create = content => MakeTreeView(content, styled: false),
                States = [PrimitiveState.Disabled],
                Parts = Part("item", element => ElementKit.FindFirst<TreeViewItem>(element)),
                Cell = new Size(104, 70)
            },
            new Primitive
            {
                Name = "DataGrid",
                Create = MakeDataGrid,
                Contents = s_textOnly,
                States = [PrimitiveState.Disabled],
                PixelContent = ContentKind.Empty,
                Parts =
                [
                    new("row", element => ElementKit.FindFirst<DataGridRow>(element)),
                    new("cell", element => ElementKit.FindFirst<DataGridCell>(element)),
                    new("header", element => ElementKit.FindFirst<System.Windows.Controls.Primitives.DataGridColumnHeader>(element))
                ],
                Cell = new Size(120, 80)
            },

            // Menus and popups, measured without opening them.
            new Primitive
            {
                Name = "Menu",
                Create = MakeMenu,
                States = [PrimitiveState.Hover, PrimitiveState.Pressed, PrimitiveState.Disabled],
                StateTarget = (element, state) => state == PrimitiveState.Disabled ? element : ElementKit.FindFirst<MenuItem>(element),
                Parts = Part("item", element => ElementKit.FindFirst<MenuItem>(element)),
                PopupChild = element => ElementKit.FindFirst<Popup>(element)?.Child as FrameworkElement,
                Cell = new Size(104, 40)
            },
            new Primitive
            {
                Name = "ContextMenu",
                IsDetached = true,
                Create = MakeContextMenu,
                States = [PrimitiveState.Hover, PrimitiveState.Disabled],
                StateTarget = (element, state) => state == PrimitiveState.Disabled ? element : ElementKit.FindFirst<MenuItem>(element),
                Parts = Part("item", element => ElementKit.FindFirst<MenuItem>(element)),
                Slot = new Size(200, 120),
                Cell = new Size(120, 90)
            },
            new Primitive
            {
                Name = "GridSplitter",
                Create = _ => new GridSplitter { Width = 5, Height = 50 },
                Contents = s_emptyOnly,
                States = [PrimitiveState.Hover],
                PixelContent = ContentKind.Empty,
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "ToolTip",
                IsDetached = true,
                Create = content => new ToolTip { Content = ElementKit.CreateContent(content) },
                Cell = new Size(104, 40)
            },
            new Primitive
            {
                Name = "DropDownButton",
                Create = content => new DropDownButton { Content = ElementKit.CreateContent(content), DropDownContent = ElementKit.CreateRectangle() },
                States = s_flatButtonStates,
                StateTarget = (element, state) => state == PrimitiveState.Disabled ? element : ((DropDownButton)element).ToggleButton,
                PopupChild = element => ElementKit.FindFirst<Popup>(element)?.Child as FrameworkElement,
                Cell = new Size(104, 40)
            },

            // Status severity (R8, C1): a column for each severity, after the normal look. A new primitive goes at the end, so that no cell above moves.
            new Primitive
            {
                Name = "TextBox.Status",
                Create = _ => new TextBox(),
                Contents = s_emptyOnly,
                States = s_statusStates,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "ComboBox.Status",
                Create = content => MakeComboBox(new ComboBox(), content),
                Contents = s_emptyOnly,
                States = s_statusStates,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "SearchableComboBox.Status",
                Create = content => MakeComboBox(new SearchableComboBox(), content),
                Contents = s_emptyOnly,
                States = s_statusStates,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "AutoCompleteBox.Status",
                Create = _ => new AutoCompleteBox { ItemsSource = new[] { ElementKit.SampleText } },
                Contents = s_emptyOnly,
                States = s_statusStates,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "NumericUpDown.Status",
                Create = _ => new NumericUpDown { Value = 5, Minimum = 0, Maximum = 10, FormatString = " " },
                Contents = s_emptyOnly,
                States = s_statusStates,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "Button.Status",
                Create = content => new Button { Content = ElementKit.CreateContent(content) },
                Contents = [ContentKind.Rectangle],
                States = s_statusStates
            },
            new Primitive
            {
                // The severity goes on the second item, which is not the one that a selection would take.
                Name = "ListBox.Status",
                Create = MakeListBox,
                Contents = [ContentKind.Rectangle],
                States = s_statusStates,
                StateTarget = (element, _) => ElementKit.Descendants(element).OfType<ListBoxItem>().ElementAt(1),
                Cell = new Size(104, 70)
            },
            new Primitive
            {
                Name = "DataGrid.Status",
                Create = content =>
                {
                    // Rows of a fixed height, because the cells of the text-free grid have no content to give them one.
                    DataGrid grid = MakeDataGrid(content);

                    grid.RowHeight = 14;

                    return grid;
                },
                Contents = s_emptyOnly,
                States = s_statusStates,
                StateTarget = (element, _) => ElementKit.Descendants(element).OfType<DataGridRow>().ElementAt(1),
                PixelContent = ContentKind.Empty,
                Cell = new Size(120, 80)
            },
            new Primitive
            {
                Name = "InfoBar",
                Create = _ => new InfoBar(),
                Contents = s_emptyOnly,
                States = s_noticeStates,
                PixelContent = ContentKind.Empty,
                Cell = new Size(120, 72)
            },
            new Primitive
            {
                Name = "InfoBar.Band",
                Create = _ => new InfoBar { Style = ElementKit.FindStyle("InfoBarBand") },
                Contents = s_emptyOnly,
                States = s_noticeStates,
                PixelContent = ContentKind.Empty,
                Cell = new Size(120, 52)
            },

            // The flat family (R8, C2).
            MakeButton("Button.Flat", "ButtonFlat", s_flatButtonStates),
            MakeToggle("ToggleButton.Flat", "ToggleButtonFlat", s_flatToggleStates),
            new Primitive
            {
                Name = "RadioButton.ToolBar",
                Create = content => new RadioButton { Style = ElementKit.FindStyle(ToolBar.RadioButtonStyleKey), Content = ElementKit.CreateContent(content) },
                Contents = [ContentKind.Empty, ContentKind.Icon, ContentKind.Rectangle],
                States = s_flatToggleStates
            },

            // The search box (R8, C3): the size of a text box, and a column for each state that its template draws.
            new Primitive
            {
                Name = "SearchBox",
                Create = _ => new SearchBox(),
                Contents = s_emptyOnly,
                States = [PrimitiveState.Focused, PrimitiveState.WithText, PrimitiveState.Disabled],
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "SearchBox.Inline",
                Create = _ => new SearchBox { InlineContent = ElementKit.CreateRectangle() },
                Contents = s_emptyOnly,
                States = [PrimitiveState.WithText],
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "SearchBox.Status",
                Create = _ => new SearchBox(),
                Contents = s_emptyOnly,
                States = s_statusStates,
                PixelContent = ContentKind.Empty
            },

            // Muted text and the empty state (R8, C4). The text styles draw nothing without text, so only their sizes are pinned.
            new Primitive
            {
                Name = "TextBlock.MutedText",
                DrawsPixels = false,
                Create = content => new TextBlock { Style = ElementKit.FindStyle("MutedText"), Text = content == ContentKind.Text ? ElementKit.SampleText : string.Empty },
                Contents = s_textOnly,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "TextBlock.CaptionText",
                DrawsPixels = false,
                Create = content => new TextBlock { Style = ElementKit.FindStyle("CaptionText"), Text = content == ContentKind.Text ? ElementKit.SampleText : string.Empty },
                Contents = s_textOnly,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                // The message is text, so the pixel cell shows the icon alone; the size cells measure the message.
                Name = "EmptyState",
                Create = content => new EmptyState
                {
                    Message = content == ContentKind.Text ? ElementKit.SampleText : null,
                    Icon = content == ContentKind.Rectangle ? ElementKit.CreateRectangle() : null
                },
                Contents = [ContentKind.Empty, ContentKind.Text, ContentKind.Rectangle],
                Cell = new Size(120, 80)
            },
            new Primitive
            {
                Name = "EmptyState.WithAction",
                Create = content => new EmptyState
                {
                    Icon = ElementKit.CreateRectangle(),
                    Content = new Button { Style = ElementKit.FindStyle("ButtonLink"), Content = ElementKit.CreateContent(content) }
                },
                Contents = [ContentKind.Rectangle],
                Cell = new Size(120, 100)
            },

            // The badge and the chip (R8, C5).
            new Primitive
            {
                Name = "Badge",
                Create = content => new Badge { Content = ElementKit.CreateContent(content) },
                Cell = new Size(104, 40)
            },
            new Primitive
            {
                Name = "Badge.Chip",
                Create = content => new Badge { Style = ElementKit.FindStyle("ChipBadge"), Content = ElementKit.CreateContent(content) },
                Cell = new Size(104, 40)
            },

            // The section family (R8, C6).
            new Primitive
            {
                Name = "GroupBox.SectionFlat",
                Create = content => MakeGroupBox(new GroupBox { Style = ElementKit.FindStyle("SectionGroupBoxFlat") }, content),
                States = [PrimitiveState.Focused],
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "SectionHeader",
                Create = content => new SectionHeader { Content = ElementKit.CreateContent(content) },
                Contents = [ContentKind.Empty, ContentKind.Text, ContentKind.Rectangle],
                States = [PrimitiveState.Active]
            },
            new Primitive
            {
                Name = "ToggleButton.GroupHeader",
                Create = content => ElementKit.WithStyle(new ToggleButton { Content = ElementKit.CreateContent(content) }, "GroupHeaderToggle"),
                Contents = [ContentKind.Empty, ContentKind.Text, ContentKind.Rectangle],
                States = [PrimitiveState.Hover, PrimitiveState.Checked, PrimitiveState.Disabled]
            },

            // The dialog footer (R8, C7): one button and the leading content fit a cell; the behaviour test lays out the usual three buttons.
            new Primitive
            {
                Name = "DialogFooter",
                Create = content => new DialogFooter { LeadingContent = ElementKit.CreateRectangle(), Items = { new Button { Content = ElementKit.CreateContent(content) } } },
                Contents = [ContentKind.Rectangle],
                Cell = new Size(128, 40)
            },

            // The small library items (R8, C8).
            MakeButton("Button.DataGridCell", "DataGridCellButton", s_flatButtonStates, [ContentKind.Empty, ContentKind.Rectangle]),
            new Primitive
            {
                // The sidebar tab control with the selection active, as when the keyboard focus is inside it; the normal column is the inactive selection.
                Name = "TabControl.SidebarActive",
                Create = MakeSidebarTabControl,
                States = [PrimitiveState.SelectionActive],
                Parts = Part("item", element => ElementKit.FindFirst<TabItem>(element)),
                Cell = new Size(104, 60)
            },
            new Primitive
            {
                Name = "Border.SelectionMarquee",
                Create = _ => new Border { Style = ElementKit.FindStyle("SelectionMarquee"), Width = 80, Height = 24 },
                Contents = s_emptyOnly,
                PixelContent = ContentKind.Empty
            },
            new Primitive
            {
                Name = "Border.Checkerboard",
                Create = _ => new Border { Width = 80, Height = 24, Background = (Brush)Application.Current.FindResource("Pattern_Checkerboard") },
                Contents = s_emptyOnly,
                PixelContent = ContentKind.Empty
            }
        ];
    }

    private static Primitive MakeButton(string name, object? style, PrimitiveState[] states, ContentKind[]? contents = null)
        => new()
        {
            Name = name,
            Create = content => ElementKit.WithStyle(new Button { Content = ElementKit.CreateContent(content) }, style),
            Contents = contents ?? [ContentKind.Empty, ContentKind.Text, ContentKind.Icon, ContentKind.Rectangle],
            States = states
        };

    private static Primitive MakeToggle(string name, object? style, PrimitiveState[] states, ContentKind[]? contents = null)
        => new()
        {
            Name = name,
            Create = content => ElementKit.WithStyle(new ToggleButton { Content = ElementKit.CreateContent(content) }, style),
            Contents = contents ?? [ContentKind.Empty, ContentKind.Text, ContentKind.Icon, ContentKind.Rectangle],
            States = states
        };

    private static KeyValuePair<string, Func<FrameworkElement, FrameworkElement?>>[] Named(string name, string partName)
        => [new(name, element => ElementKit.FindPart(element, partName))];

    private static KeyValuePair<string, Func<FrameworkElement, FrameworkElement?>>[] Part(string name, Func<FrameworkElement, FrameworkElement?> find)
        => [new(name, find)];

    private static ComboBox MakeComboBox(ComboBox box, ContentKind content)
    {
        if (content != ContentKind.Empty)
        {
            for (int i = 0; i < 3; i++)
                box.Items.Add(ElementKit.CreateItem(content));

            box.SelectedIndex = 0;
        }

        return box;
    }

    private static GroupBox MakeGroupBox(GroupBox box, ContentKind content)
    {
        box.Header = ElementKit.CreateContent(content);
        box.Content = new Rectangle { Width = 40, Height = 20, Fill = Brushes.Gray };

        return box;
    }

    private static TabControl MakeTabControl(ContentKind content)
    {
        var tabs = new TabControl();

        for (int i = 0; i < 2; i++)
        {
            tabs.Items.Add(new TabItem
            {
                Header = ElementKit.CreateContent(content),
                Content = new Rectangle { Width = 40, Height = 20, Fill = Brushes.Gray }
            });
        }

        tabs.SelectedIndex = 0;

        return tabs;
    }

    private static TabControl MakeSidebarTabControl(ContentKind content)
    {
        TabControl tabs = MakeTabControl(content);

        tabs.Style = ElementKit.FindStyle("SidebarTabControlStyle");

        foreach (TabItem item in tabs.Items)
            item.Style = ElementKit.FindStyle("SidebarTabItemStyle");

        return tabs;
    }

    private static ToolBar MakeToolBar(ContentKind content)
    {
        var bar = new ToolBar();

        bar.Items.Add(new Button { Content = ElementKit.CreateContent(content) });
        bar.Items.Add(new ToggleButton { Content = ElementKit.CreateContent(content) });
        bar.Items.Add(new Separator());
        bar.Items.Add(new Button { Content = ElementKit.CreateContent(content) });

        return bar;
    }

    private static ListBox MakeListBox(ContentKind content)
    {
        var list = new ListBox();

        for (int i = 0; i < 3; i++)
            list.Items.Add(new ListBoxItem { Content = ElementKit.CreateContent(content) });

        return list;
    }

    private static TreeView MakeTreeView(ContentKind content, bool styled)
    {
        // The consumers set the implicit TreeView style on it by hand, because an implicit style does not reach a derived type.
        TreeView tree = new AlternatingTreeView();

        if (styled)
            tree.Style = ElementKit.FindStyle(typeof(TreeView));

        for (int i = 0; i < 2; i++)
        {
            var item = new AlternatingTreeViewItem { Header = ElementKit.CreateContent(content), IsExpanded = true };

            item.Items.Add(new AlternatingTreeViewItem { Header = ElementKit.CreateContent(content) });
            tree.Items.Add(item);
        }

        return tree;
    }

    private static DataGrid MakeDataGrid(ContentKind content)
    {
        string text = content == ContentKind.Text ? ElementKit.SampleText : string.Empty;
        var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true };

        grid.Columns.Add(new DataGridTextColumn { Header = text, Binding = new System.Windows.Data.Binding(nameof(Row.First)), Width = 50 });
        grid.Columns.Add(new DataGridTextColumn { Header = text, Binding = new System.Windows.Data.Binding(nameof(Row.Second)), Width = 50 });

        grid.ItemsSource = new[] { new Row(text, text), new Row(text, text), new Row(text, text) };

        return grid;
    }

    private static Menu MakeMenu(ContentKind content)
    {
        var menu = new Menu();

        for (int i = 0; i < 2; i++)
        {
            var item = new MenuItem { Header = ElementKit.CreateContent(content) };

            item.Items.Add(new MenuItem { Header = ElementKit.CreateContent(content) });
            item.Items.Add(new MenuItem { Header = ElementKit.CreateContent(content), IsCheckable = true });
            item.Items.Add(new Separator());
            item.Items.Add(new MenuItem { Header = ElementKit.CreateContent(content) });
            menu.Items.Add(item);
        }

        return menu;
    }

    private static ContextMenu MakeContextMenu(ContentKind content)
    {
        var menu = new ContextMenu();

        menu.Items.Add(new MenuItem { Header = ElementKit.CreateContent(content) });
        menu.Items.Add(new MenuItem { Header = ElementKit.CreateContent(content), IsCheckable = true });
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = ElementKit.CreateContent(content) });

        return menu;
    }

    private sealed record Row(string First, string Second);
}
