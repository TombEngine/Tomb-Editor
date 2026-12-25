using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;
using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TombLib.AgentNotes;
using TombLib.Theming.Wpf;

namespace TombLib.Workbench.Wpf.Controls;

/// <summary>
/// The box in which a user writes the notes for agents: a plain text editor with word wrap, the examples in the empty box, and the questions about a file that something else changed.
/// </summary>
/// <remarks>
/// The box shows an <see cref="AgentNotesDocument"/> and follows its file while it is on the screen. It never saves: the owner decides when the notes are written.
/// </remarks>
public partial class AgentNotesBox : UserControl
{
    /// <summary>Identifies the <see cref="Document"/> dependency property.</summary>
    public static readonly DependencyProperty DocumentProperty = DependencyProperty.Register(
        nameof(Document),
        typeof(AgentNotesDocument),
        typeof(AgentNotesBox),
        new PropertyMetadata(null, static (d, e) => ((AgentNotesBox)d).OnDocumentChanged((AgentNotesDocument?)e.OldValue, (AgentNotesDocument?)e.NewValue)));

    /// <summary>Identifies the <see cref="HasIntro"/> dependency property.</summary>
    public static readonly DependencyProperty HasIntroProperty = DependencyProperty.Register(
        nameof(HasIntro),
        typeof(bool),
        typeof(AgentNotesBox),
        new PropertyMetadata(true));

    /// <summary>Identifies the <see cref="EditorFontFamily"/> dependency property.</summary>
    public static readonly DependencyProperty EditorFontFamilyProperty = DependencyProperty.Register(nameof(EditorFontFamily), typeof(FontFamily), typeof(AgentNotesBox));

    /// <summary>Identifies the <see cref="EditorFontSize"/> dependency property.</summary>
    public static readonly DependencyProperty EditorFontSizeProperty = DependencyProperty.Register(
        nameof(EditorFontSize),
        typeof(double),
        typeof(AgentNotesBox),
        new PropertyMetadata(12.0));

    private static readonly TimeSpan s_debounce = TimeSpan.FromMilliseconds(150);
    private static readonly ILogger s_logger = new NLogLoggerFactory().CreateLogger<AgentNotesBox>();

    private DebouncedFolderWatcher? _watcher;
    private string? _watchedFile;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentNotesBox"/> class.
    /// </summary>
    public AgentNotesBox()
    {
        InitializeComponent();

        // Whole sentences are written here, so without a font of the owner the text is larger than the texts of the window.
        SetBinding(EditorFontFamilyProperty, new Binding(nameof(FontFamily)) { Source = this });
        SetResourceReference(EditorFontSizeProperty, "Metric_SubtitleFontSize");

        Surface.Options.EnableHyperlinks = false;
        Surface.Options.EnableEmailHyperlinks = false;
        Surface.TextArea.SetResourceReference(ICSharpCode.AvalonEdit.Editing.TextArea.SelectionBrushProperty, "Brush_Selection");
        Surface.TextArea.SetResourceReference(ICSharpCode.AvalonEdit.Editing.TextArea.SelectionForegroundProperty, "Brush_Selection_Text");
        Surface.TextArea.SelectionBorder = null;
        Surface.TextArea.SelectionCornerRadius = 0;

        // The text area has the focus, so a screen reader asks it for the name and the help, not the editor around it.
        FollowSurface(AutomationProperties.NameProperty);
        FollowSurface(AutomationProperties.HelpTextProperty);

        Loaded += (_, _) => Follow();
        Unloaded += (_, _) => StopWatching();
    }

    /// <summary>Gets or sets the notes that the box shows.</summary>
    public AgentNotesDocument? Document
    {
        get => (AgentNotesDocument?)GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the line that says what the notes are for is above the box; a page that has the line in its own heading leaves it out.</summary>
    public bool HasIntro
    {
        get => (bool)GetValue(HasIntroProperty);
        set => SetValue(HasIntroProperty, value);
    }

    /// <summary>Gets or sets the font of the text and of the examples: the one of the window, unless the owner has a font for longer texts.</summary>
    public FontFamily EditorFontFamily
    {
        get => (FontFamily)GetValue(EditorFontFamilyProperty);
        set => SetValue(EditorFontFamilyProperty, value);
    }

    /// <summary>Gets or sets the font size of the text and of the examples.</summary>
    public double EditorFontSize
    {
        get => (double)GetValue(EditorFontSizeProperty);
        set => SetValue(EditorFontSizeProperty, value);
    }

    /// <summary>Gets the editor of the text.</summary>
    public ICSharpCode.AvalonEdit.TextEditor Editor => Surface;

    private void FollowSurface(DependencyProperty property)
        => Surface.TextArea.SetBinding(property, new Binding { Source = Surface, Path = new PropertyPath(property) });

    private void OnDocumentChanged(AgentNotesDocument? previous, AgentNotesDocument? next)
    {
        if (previous is not null)
            previous.PropertyChanged -= OnDocumentPropertyChanged;

        if (next is not null)
            next.PropertyChanged += OnDocumentPropertyChanged;

        Parts.DataContext = next;

        ShowDocument();

        if (IsLoaded)
            Follow();
    }

    private void OnDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        ShowDocument();

        if (IsLoaded && Document?.FilePath != _watchedFile)
            Watch();
    }

    // The text is set as a whole, which ends the undo history: undo must not bring back what the file held before something else wrote it.
    private void ShowDocument()
    {
        string text = Document?.Text ?? string.Empty;

        if (Surface.Text != text)
        {
            int caret = Surface.CaretOffset;

            Surface.Text = text;
            Surface.CaretOffset = Math.Min(caret, text.Length);
        }

        Surface.IsReadOnly = Document?.CanEdit != true;
    }

    private void OnSurfaceTextChanged(object? sender, EventArgs e)
    {
        if (Document is { } document)
            document.Text = Surface.Text;
    }

    // The box is one stop of the Tab key, as every other text box of the windows is.
    private void OnSurfaceKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || e.KeyboardDevice.Modifiers is not (ModifierKeys.None or ModifierKeys.Shift))
            return;

        FocusNavigationDirection direction = e.KeyboardDevice.Modifiers == ModifierKeys.Shift ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next;

        e.Handled = Surface.TextArea.MoveFocus(new TraversalRequest(direction));
    }

    // The page behind the box scrolls when the text has nothing more to scroll.
    private void OnSurfaceMouseWheel(object sender, MouseWheelEventArgs e)
    {
        bool isAtEnd = e.Delta > 0 ? Surface.VerticalOffset <= 0 : Surface.VerticalOffset + Surface.ViewportHeight >= Surface.ExtentHeight - 1;

        if (!isAtEnd)
            return;

        e.Handled = true;

        RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = this });
    }

    private void OnKeepText(object sender, RoutedEventArgs e)
        => Document?.KeepText();

    private void OnLoadFile(object sender, RoutedEventArgs e)
        => Document?.LoadFile();

    // The file can have changed while the box was not on the screen.
    private void Follow()
    {
        Document?.Refresh();
        Watch();
    }

    private void Watch()
    {
        StopWatching();

        _watchedFile = Document?.FilePath;

        if (_watchedFile is null || Path.GetDirectoryName(_watchedFile) is not { } folder)
            return;

        _watcher = new DebouncedFolderWatcher(
            folder,
            _watchedFile,
            s_debounce,
            s_logger,
            () => Dispatcher.BeginInvoke(DispatcherPriority.Normal, OnFileChanged),
            "The notes for agents {File} are not watched, so an outside change shows when the page is opened again.",
            "The watcher of the notes for agents {File} lost events.",
            static e => string.Equals(e.Name, AgentNotesFile.FileName, StringComparison.OrdinalIgnoreCase));

        _watcher.Start();
    }

    private void OnFileChanged()
    {
        if (_watcher is not null)
            Document?.Refresh();
    }

    private void StopWatching()
    {
        _watcher?.Dispose();
        _watcher = null;
        _watchedFile = null;
    }
}
