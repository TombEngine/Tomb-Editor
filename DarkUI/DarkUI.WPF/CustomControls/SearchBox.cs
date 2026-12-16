using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// A text box for searching and filtering: a leading search glyph, a watermark while it is empty, a clear button while it has text, optional
/// content and a muted status text at the right, and the keys that every search box of an editor has (Enter submits, Escape clears). It is a
/// <see cref="TextBox"/>, so a binding to <see cref="TextBox.Text"/>, the selection, the undo and <see cref="Status.Severity"/> work as they do on a text box.
/// </summary>
/// <remarks>
/// DarkUI ships no English text: the watermark and the tool tip of the clear button come from the caller. The control does not debounce the text; a
/// view model that needs it does it on the binding. A binding to <see cref="TextBox.Text"/> updates its source on every change, not when the focus
/// leaves the box as a <see cref="TextBox"/> does, and a clear (Escape or the clear button) goes through it too.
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

    private static readonly DependencyPropertyKey s_hasTextPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasText), typeof(bool), typeof(SearchBox), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="HasText"/> dependency property.</summary>
    public static readonly DependencyProperty HasTextProperty = s_hasTextPropertyKey.DependencyProperty;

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

    /// <summary>Gets or sets the command that Enter runs, with <see cref="TextBox.Text"/> as the parameter. Enter is not handled when it is <see langword="null"/> or cannot run.</summary>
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

        if (e.Key == Key.Enter && SubmitCommand is { } command && command.CanExecute(Text))
        {
            command.Execute(Text);
            e.Handled = true;

            return;
        }

        if (e.Key == Key.Escape && ClearsOnEscape && HasText)
        {
            ClearText();
            e.Handled = true;

            return;
        }

        base.OnKeyDown(e);
    }

    private static void OnClearButtonToolTipChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((SearchBox)sender).UpdateClearButtonName();

    private static void OnStatusTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => sender.SetCurrentValue(AutomationProperties.ItemStatusProperty, e.NewValue as string ?? string.Empty);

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
