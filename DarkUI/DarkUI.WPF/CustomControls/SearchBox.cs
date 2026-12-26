using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// A text box for searching and filtering: a leading search glyph, a watermark while it is empty, a clear button while it has text, optional
/// content and a muted status text at the right, and the keys that every search box of an editor has (Enter submits, Escape clears). It is a
/// <see cref="TextBox"/>, so a binding to <see cref="TextBox.Text"/>, the selection, the undo and <see cref="Status.Severity"/> work as they do on a text box.
/// </summary>
/// <remarks>
/// <para>
/// DarkUI ships no English text: the watermark and the tool tip of the clear button come from the caller. A binding to <see cref="TextBox.Text"/>
/// updates its source on every change, not when the focus leaves the box as a <see cref="TextBox"/> does, and a clear (Escape or the clear button)
/// goes through it too.
/// </para>
/// <para>
/// A search or a filter binds <see cref="SearchText"/> instead, which follows the typing after <see cref="SearchDelay"/> without a key, so a long list is
/// not filtered once for each letter; with <see cref="SearchBoxMode.OnEnter"/> it follows only when Enter is pressed. An empty text goes through at once in both modes. A box that is taken off
/// the screen keeps the waiting text and goes on with it when it is shown again, so nothing is searched in a window that is closed.
/// </para>
/// <para>
/// A box that filters names its list in <see cref="FilteredList"/>: Enter then only passes the waiting text on, and Down goes to the list.
/// </para>
/// </remarks>
[TemplatePart(Name = "PART_ContentHost", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Watermark", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_ClearButton", Type = typeof(ButtonBase))]
public class SearchBox : TextBox
{
    /// <summary>Identifies the <see cref="Watermark"/> dependency property.</summary>
    public static readonly DependencyProperty WatermarkProperty = DependencyProperty.Register(
        nameof(Watermark), typeof(string), typeof(SearchBox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="IsClearButtonEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsClearButtonEnabledProperty = DependencyProperty.Register(
        nameof(IsClearButtonEnabled), typeof(bool), typeof(SearchBox), new PropertyMetadata(true));

    /// <summary>Identifies the <see cref="ClearButtonToolTip"/> dependency property.</summary>
    public static readonly DependencyProperty ClearButtonToolTipProperty = DependencyProperty.Register(
        nameof(ClearButtonToolTip), typeof(string), typeof(SearchBox), new PropertyMetadata(null, OnClearButtonToolTipChanged));

    /// <summary>Identifies the <see cref="SubmitCommand"/> dependency property.</summary>
    public static readonly DependencyProperty SubmitCommandProperty = DependencyProperty.Register(
        nameof(SubmitCommand), typeof(ICommand), typeof(SearchBox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="ClearsOnEscape"/> dependency property.</summary>
    public static readonly DependencyProperty ClearsOnEscapeProperty = DependencyProperty.Register(
        nameof(ClearsOnEscape), typeof(bool), typeof(SearchBox), new PropertyMetadata(true));

    /// <summary>Identifies the <see cref="InlineContent"/> dependency property.</summary>
    public static readonly DependencyProperty InlineContentProperty = DependencyProperty.Register(
        nameof(InlineContent), typeof(object), typeof(SearchBox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="StatusText"/> dependency property.</summary>
    public static readonly DependencyProperty StatusTextProperty = DependencyProperty.Register(
        nameof(StatusText), typeof(string), typeof(SearchBox), new PropertyMetadata(null, OnStatusTextChanged));

    /// <summary>Identifies the <see cref="IsSearchIconVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsSearchIconVisibleProperty = DependencyProperty.Register(
        nameof(IsSearchIconVisible), typeof(bool), typeof(SearchBox), new PropertyMetadata(true));

    // Declared before the properties that use it: static fields are set in the order of the file.
    internal static readonly TimeSpan DefaultSearchDelay = TimeSpan.FromMilliseconds(200.0);

    /// <summary>Identifies the <see cref="SearchText"/> dependency property.</summary>
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText),
        typeof(string),
        typeof(SearchBox),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSearchTextChanged, static (_, value) => value ?? string.Empty));

    /// <summary>Identifies the <see cref="SearchDelay"/> dependency property.</summary>
    public static readonly DependencyProperty SearchDelayProperty = DependencyProperty.Register(
        nameof(SearchDelay), typeof(TimeSpan), typeof(SearchBox), new PropertyMetadata(DefaultSearchDelay, OnSearchSettingChanged), IsValidDelay);

    /// <summary>Identifies the <see cref="SearchMode"/> dependency property.</summary>
    public static readonly DependencyProperty SearchModeProperty = DependencyProperty.Register(
        nameof(SearchMode), typeof(SearchBoxMode), typeof(SearchBox), new PropertyMetadata(SearchBoxMode.AsYouType, OnSearchSettingChanged));

    /// <summary>Identifies the <see cref="FilteredList"/> dependency property.</summary>
    public static readonly DependencyProperty FilteredListProperty = DependencyProperty.Register(
        nameof(FilteredList), typeof(FrameworkElement), typeof(SearchBox), new PropertyMetadata(null));

    private static readonly DependencyPropertyKey s_hasTextPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasText), typeof(bool), typeof(SearchBox), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="HasText"/> dependency property.</summary>
    public static readonly DependencyProperty HasTextProperty = s_hasTextPropertyKey.DependencyProperty;

    private readonly DispatcherTimer _searchTimer = new(DispatcherPriority.Background);

    private ButtonBase? _clearButton;

    static SearchBox()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(SearchBox), new FrameworkPropertyMetadata(typeof(SearchBox)));

        // The text of a search box reaches a view model as it is typed, and a clear reaches it at once: a filter that waited for the focus to leave
        // the box would go on filtering by the old text. The other flags are the ones of the TextBox.
        TextProperty.OverrideMetadata(
            typeof(SearchBox),
            new FrameworkPropertyMetadata(
                string.Empty,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.Journal,
                null,
                null,
                true,
                UpdateSourceTrigger.PropertyChanged));
    }

    /// <summary>Initializes a new instance of the <see cref="SearchBox"/> class.</summary>
    public SearchBox()
    {
        _searchTimer.Tick += (_, _) => ApplySearchText();

        Loaded += (_, _) => PassTextOnWhenTypingStops();
        Unloaded += OnUnloaded;
    }

    /// <summary>Occurs when <see cref="SearchText"/> changed.</summary>
    public event EventHandler? SearchTextChanged;

    /// <summary>
    /// Occurs when Down moved the focus into <see cref="FilteredList"/>, so that the owner of a control that is no list of WPF can select the row to start from.
    /// </summary>
    public event EventHandler? ListEntered;

    /// <summary>
    /// Gets or sets the text to search for: <see cref="TextBox.Text"/> once the typing paused or Enter was pressed, as <see cref="SearchMode"/> says. A value that is set from outside is shown
    /// in the box at once, in place of a text that still waits.
    /// </summary>
    public string SearchText
    {
        get => (string)GetValue(SearchTextProperty);
        set => SetValue(SearchTextProperty, value);
    }

    /// <summary>
    /// Gets or sets the time without a key after which <see cref="SearchText"/> takes the typed text. The default is 200 ms, zero means at once with every key, and a negative time is refused.
    /// A text that waits when the time changes waits for the new time.
    /// </summary>
    public TimeSpan SearchDelay
    {
        get => (TimeSpan)GetValue(SearchDelayProperty);
        set => SetValue(SearchDelayProperty, value);
    }

    /// <summary>
    /// Gets or sets whether <see cref="SearchText"/> follows the typing or only Enter. A text that waits when the mode changes to <see cref="SearchBoxMode.OnEnter"/> waits for Enter, and
    /// one that waits when it changes to <see cref="SearchBoxMode.AsYouType"/> goes on after <see cref="SearchDelay"/>.
    /// </summary>
    public SearchBoxMode SearchMode
    {
        get => (SearchBoxMode)GetValue(SearchModeProperty);
        set => SetValue(SearchModeProperty, value);
    }

    /// <summary>
    /// Gets or sets the list that the text filters, or <see langword="null"/> when the box does not filter a list. With a list, Enter passes the waiting text on, does nothing else
    /// and never presses the default button of a dialog; Down moves the focus to the selected row of the list, or selects the first row when the filter hides the selected one.
    /// </summary>
    public FrameworkElement? FilteredList
    {
        get => (FrameworkElement?)GetValue(FilteredListProperty);
        set => SetValue(FilteredListProperty, value);
    }

    /// <summary>Gets or sets the text that is shown while the box is empty. It is <see langword="null"/> for no watermark; the caller localizes it.</summary>
    public string? Watermark
    {
        get => (string?)GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the clear button is shown while the box has text. The default is <see langword="true"/>.</summary>
    public bool IsClearButtonEnabled
    {
        get => (bool)GetValue(IsClearButtonEnabledProperty);
        set => SetValue(IsClearButtonEnabledProperty, value);
    }

    /// <summary>Gets or sets the tool tip and the automation name of the clear button; the caller localizes it.</summary>
    public string? ClearButtonToolTip
    {
        get => (string?)GetValue(ClearButtonToolTipProperty);
        set => SetValue(ClearButtonToolTipProperty, value);
    }

    /// <summary>
    /// Gets or sets the command that Enter runs, with <see cref="TextBox.Text"/> as the parameter, after <see cref="SearchText"/> took the text. Without a <see cref="FilteredList"/>, Enter is
    /// not handled when the command is <see langword="null"/> or cannot run; a box with a list does not run it.
    /// </summary>
    public ICommand? SubmitCommand
    {
        get => (ICommand?)GetValue(SubmitCommandProperty);
        set => SetValue(SubmitCommandProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether Escape clears the text. The default is <see langword="true"/>. With no text, Escape is not handled, so a dialog that holds the box
    /// still cancels.
    /// </summary>
    public bool ClearsOnEscape
    {
        get => (bool)GetValue(ClearsOnEscapeProperty);
        set => SetValue(ClearsOnEscapeProperty, value);
    }

    /// <summary>Gets or sets the content at the right of the text, before the clear button: the toggles of a find box (match case, whole word, regular expression).</summary>
    public object? InlineContent
    {
        get => GetValue(InlineContentProperty);
        set => SetValue(InlineContentProperty, value);
    }

    /// <summary>
    /// Gets or sets the muted text at the right, such as "3 of 10". It is also the <see cref="AutomationProperties.ItemStatusProperty"/> of the box, so a screen reader hears it
    /// (the text box peer has no element for the label).
    /// </summary>
    public string? StatusText
    {
        get => (string?)GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the leading search glyph is shown. The default is <see langword="true"/>.</summary>
    public bool IsSearchIconVisible
    {
        get => (bool)GetValue(IsSearchIconVisibleProperty);
        set => SetValue(IsSearchIconVisibleProperty, value);
    }

    /// <summary>Gets a value indicating whether the box has text.</summary>
    public bool HasText
        => (bool)GetValue(HasTextProperty);

    /// <summary>Passes the typed text on to <see cref="SearchText"/> now, without waiting for the end of the typing.</summary>
    public void ApplySearchText()
    {
        _searchTimer.Stop();

        if (SearchText != Text)
            SetCurrentValue(SearchTextProperty, Text);
    }

    /// <summary>Passes the text on for a key of the box: Enter always does, and a key that goes to the list does only when the text follows the typing.</summary>
    /// <param name="isEnter">Whether the key is Enter.</param>
    internal void ApplySearchText(bool isEnter)
    {
        if (isEnter || SearchMode == SearchBoxMode.AsYouType)
            ApplySearchText();
    }

    /// <inheritdoc/>
    public override void OnApplyTemplate()
    {
        if (_clearButton is not null)
            _clearButton.Click -= OnClearButtonClick;

        base.OnApplyTemplate();

        _clearButton = GetTemplateChild("PART_ClearButton") as ButtonBase;

        if (_clearButton is not null)
            _clearButton.Click += OnClearButtonClick;

        UpdateClearButtonName();
    }

    /// <inheritdoc/>
    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);

        SetValue(s_hasTextPropertyKey, !string.IsNullOrEmpty(Text));

        PassTextOnWhenTypingStops();
    }

    /// <inheritdoc/>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Handled || e.Key != Key.Down || e.KeyboardDevice.Modifiers != ModifierKeys.None || !ReferenceEquals(e.OriginalSource, this) || FilteredList is not { } list)
            return;

        // The text box has a command of its own on this key, which takes it before the key down event reaches the box.
        ApplySearchText(isEnter: false);
        ListEntry.Enter(list);
        ListEntered?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        // A key of an inline control (a toggle of a find box) bubbles through the box: Enter and Escape on it are its own, and the text stays as it is.
        if (!ReferenceEquals(e.OriginalSource, this))
        {
            base.OnKeyDown(e);

            return;
        }

        if (e.Key == Key.Enter)
        {
            ApplySearchText();

            if (FilteredList is not null)
            {
                e.Handled = true;

                return;
            }

            if (SubmitCommand is { } command && command.CanExecute(Text))
            {
                command.Execute(Text);
                e.Handled = true;

                return;
            }
        }

        if (e.Key == Key.Escape && ClearsOnEscape && HasText)
        {
            ClearText();
            e.Handled = true;

            return;
        }

        base.OnKeyDown(e);
    }

    private static bool IsValidDelay(object value)
        => value is TimeSpan delay && delay >= TimeSpan.Zero;

    private static void OnSearchSettingChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((SearchBox)sender).PassTextOnWhenTypingStops();

    private static void OnSearchTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var box = (SearchBox)sender;

        box._searchTimer.Stop();

        if (box.Text != box.SearchText)
            box.SetCurrentValue(TextProperty, box.SearchText);

        box.SearchTextChanged?.Invoke(box, EventArgs.Empty);
    }

    private static void OnClearButtonToolTipChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((SearchBox)sender).UpdateClearButtonName();

    private static void OnStatusTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => sender.SetCurrentValue(AutomationProperties.ItemStatusProperty, e.NewValue as string ?? string.Empty);

    // Starts the wait for the end of the typing again, or passes the text on when it does not have to wait.
    private void PassTextOnWhenTypingStops()
    {
        _searchTimer.Stop();

        if (Text == SearchText)
            return;

        if (Text.Length == 0)
        {
            ApplySearchText();

            return;
        }

        if (SearchMode == SearchBoxMode.OnEnter)
            return;

        if (SearchDelay == TimeSpan.Zero)
        {
            ApplySearchText();
        }
        else if (IsLoaded)
        {
            _searchTimer.Interval = SearchDelay;
            _searchTimer.Start();
        }
    }

    // A box that moves to another parent can be told about the old one when it is already in the new one.
    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
            _searchTimer.Stop();
    }

    private void UpdateClearButtonName()
    {
        if (_clearButton is null)
            return;

        _clearButton.ToolTip = ClearButtonToolTip;
        AutomationProperties.SetName(_clearButton, ClearButtonToolTip ?? string.Empty);
    }

    private void OnClearButtonClick(object sender, RoutedEventArgs e)
    {
        ClearText();
        Focus();
    }

    // SetCurrentValue keeps a binding on the text alive: a one-way binding goes on following its source, and a two-way one passes the clear on.
    private void ClearText()
        => SetCurrentValue(TextProperty, string.Empty);
}
