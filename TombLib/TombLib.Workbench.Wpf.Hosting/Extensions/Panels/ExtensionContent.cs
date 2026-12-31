using Nickelony.Toolkit.KeyBindings.Wpf;
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// The place of a content that the code of an extension makes: the inside of a panel or of a window. When the content cannot be made, laid out or drawn, a text with a button to try again stands there, and the program goes on.
/// </summary>
/// <remarks>
/// The content is made when the place is seen for the first time (or with <see cref="Make"/>), and it is the same one when the place is hidden or moves to another part of the window. While the place is hidden, the content is
/// not in it. The content hears that it is hidden and shown, in <see cref="UIElement.IsVisibleChanged"/>, as it would anywhere else; what it throws then is caught here and does not stop the program in the middle of changing
/// its window.
/// </remarks>
public sealed class ExtensionContent : Border
{
    private readonly Func<CancellationToken, FrameworkElement> _create;
    private readonly ExtensionContents _all;
    private readonly ExtensionRuns _runs;
    private readonly ILocalizationService _text;

    private State _state = State.Empty;
    private CancellationTokenSource? _life;

    private FrameworkElement? _content;
    private bool _isSuspended;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionContent"/> class.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="create">Makes the content.</param>
    /// <param name="all">Knows the contents and takes the faults.</param>
    /// <param name="runs">Knows the runs of the commands, to which the content does not belong.</param>
    /// <param name="text">The language of the user.</param>
    internal ExtensionContent(ExtensionManifest extension, Func<CancellationToken, FrameworkElement> create, ExtensionContents all, ExtensionRuns runs, ILocalizationService text)
    {
        Extension = extension;
        _create = create;
        _all = all;
        _runs = runs;
        _text = text;

        SetResourceReference(BackgroundProperty, ProgramResources.Background);
        SetResourceReference(TextElement.ForegroundProperty, ProgramResources.Text);
    }

    private enum State
    {
        Empty,
        Making,
        Made,
        Failed,
        Ended
    }

    /// <summary>Gets the extension.</summary>
    public ExtensionManifest Extension { get; }

    /// <summary>
    /// Finds the place that an element is in.
    /// </summary>
    /// <param name="element">The element, or <see langword="null"/>.</param>
    /// <returns>The place, or <see langword="null"/> for an element of the program.</returns>
    public static ExtensionContent? Find(DependencyObject? element)
    {
        while (element is not null and not ExtensionContent)
            element = GetParent(element);

        return element as ExtensionContent;
    }

    /// <summary>
    /// Tells whether a key belongs to the content that has the keyboard focus, so that no command of the program takes it: a key without Ctrl and Alt, and the keys that select, copy, paste and delete.
    /// </summary>
    /// <param name="e">The press of the key.</param>
    /// <param name="focused">The element with the focus, or <see langword="null"/>.</param>
    /// <returns><see langword="false"/> for the keys of the program, and when the focus is outside of the contents.</returns>
    public static bool TakesKey(KeyEventArgs e, DependencyObject? focused)
        => IsContentKey(e.GetPressedKey(), e.KeyboardDevice.Modifiers) && Find(focused) is not null;

    /// <summary>
    /// Makes the content, unless it is there.
    /// </summary>
    /// <returns><see langword="false"/> when it failed, or was thrown away while it was made.</returns>
    /// <remarks>The code of the extension can let the program go on meanwhile, for example with a window of its own, so the project can be closed before the content is there.</remarks>
    public bool Make()
    {
        if (_state is State.Making or State.Made or State.Ended)
            return _state is State.Made;

        var life = new CancellationTokenSource();
        FrameworkElement? content = null;
        Exception? fault = null;

        _state = State.Making;
        _life = life;
        _runs.CallOutside(() =>
        {
            fault = Try(() => content = _create(life.Token));

            if (_life != life)
                Discard(content);
            else if (fault is null)
                fault = Try(() => Insert(content));
        });

        // An extension that stops because of its token has no fault.
        if (_life != life)
            _ = ReportFault(fault is OperationCanceledException ? null : fault, "make its content");
        else if (fault is null)
            _state = State.Made;
        else
            Fail(fault, "make its content");

        return _state is State.Made;
    }

    /// <summary>
    /// Takes the content out until <see cref="Resume"/>, also when the place is seen meanwhile, because the program rebuilds what is around it.
    /// </summary>
    public void Suspend()
    {
        _isSuspended = true;
        Detach();
    }

    /// <summary>
    /// Brings the content back after <see cref="Suspend"/>, at once or when the place is seen again.
    /// </summary>
    public void Resume()
    {
        _isSuspended = false;

        if (IsVisible)
            Attach();
    }

    /// <summary>
    /// Throws the content away and says so in its place.
    /// </summary>
    internal void TakeOut()
    {
        if (_state is State.Failed or State.Ended)
            return;

        _state = State.Failed;
        Release();
        Child = CreateNote();
    }

    /// <summary>
    /// Throws the content away for good.
    /// </summary>
    public void End()
    {
        if (_state is State.Ended)
            return;

        _state = State.Ended;
        _all.Remove(this);
        Release();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        if (e.Property != IsVisibleProperty)
        {
            base.OnPropertyChanged(e);
            return;
        }

        // WPF tells the content in here. A content that was taken out before would hear nothing and go on as if it were seen.
        Exception? fault = Try(() => base.OnPropertyChanged(e));

        if (!IsVisible)
            Detach(fault);
        else if (fault is not null)
            Fail(fault, "show its content");
        else if (!_isSuspended)
            Attach();
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        Size size = default;

        if (Try(() => size = base.MeasureOverride(constraint)) is not { } fault)
            return size;

        Fail(fault, "lay out its content");

        return base.MeasureOverride(constraint);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = default;

        if (Try(() => size = base.ArrangeOverride(finalSize)) is not { } fault)
            return size;

        Fail(fault, "lay out its content");

        return base.ArrangeOverride(finalSize);
    }

    // The keys that lists, tables and texts use, whatever the extension has in its panel.
    private static bool IsContentKey(Key key, ModifierKeys modifiers)
        => ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0 && key is not (Key.LeftAlt or Key.RightAlt))
            || (modifiers == ModifierKeys.Control && key is Key.A or Key.C or Key.X or Key.V or Key.Insert or Key.Delete or Key.Back);

    // A link in a text is no visual, and the root of a popup has only a logical parent.
    private static DependencyObject? GetParent(DependencyObject element)
        => (element is Visual or Visual3D ? VisualTreeHelper.GetParent(element) : null) ?? LogicalTreeHelper.GetParent(element);

    // The code of an extension can throw anything.
    private static Exception? Try(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    // The fault is what the content threw when it heard that it is hidden.
    private void Detach(Exception? fault = null)
    {
        if (_state is State.Made && Math.Max(ReportFault(fault, "hide its content"), RemoveChild()) >= ExtensionContents.FaultLimit)
            TakeOut();
    }

    // WPF refuses an element that is elsewhere too, but only after the place has taken it, and then the place could not give it back.
    private void Insert(FrameworkElement? content)
    {
        if (content is null)
            throw new InvalidOperationException("There is no content.");

        if (GetParent(content) is not null)
            throw new InvalidOperationException("The content is in another panel or window already. Each of them needs an element of its own.");

        _content = content;
        Child = content;
    }

    private void Attach()
    {
        if (_state is State.Empty)
            Make();
        else if (_state is State.Made && Child is null && Try(() => Insert(_content)) is { } fault)
            Fail(fault, "show its content");
    }

    // The place cannot show the content either way. A fault of the program itself goes on to where the program asks the user about its faults.
    private void Fail(Exception fault, string work)
    {
        if (FaultOrigin.Find(fault, typeof(ExtensionContent), ExtensionFaults.IsLayoutCall).IsProgram)
            Dispatcher.BeginInvoke(() => ExceptionDispatchInfo.Throw(fault));
        else
            _all.Report(Extension, $"The extension {Extension.Name} failed to {work}.", fault);

        TakeOut();
    }

    private void Release()
    {
        CancellationTokenSource? life = _life;
        var content = _content as IDisposable;

        _life = null;
        _content = null;
        _ = RemoveChild();
        _ = ReportFault(Try(() => life?.Cancel()), "end its content");
        _ = ReportFault(Try(() => content?.Dispose()), "end its content");
    }

    // The place was thrown away before the content came. An element that is elsewhere too belongs to that place.
    private void Discard(FrameworkElement? content)
    {
        if (content is IDisposable disposable && GetParent(content) is null)
            _ = ReportFault(Try(disposable.Dispose), "end its content");
    }

    // When a handler of the content throws, WPF stops in the middle and does the rest the second time.
    private int RemoveChild()
    {
        int count = ReportFault(Try(() => Child = null), "hide its content");

        return Child is null ? count : ReportFault(Try(() => Child = null), "hide its content");
    }

    // Gives how many faults count now, and 0 without one.
    private int ReportFault(Exception? fault, string work)
        => fault is null ? 0 : _all.Report(Extension, $"The extension {Extension.Name} failed to {work}.", fault);

    private StackPanel CreateNote()
    {
        var again = new Button { Content = _text["~TombLib.Extensions.TryAgain"], HorizontalAlignment = HorizontalAlignment.Center };
        var note = new TextBlock { Text = _text.Format("~TombLib.Extensions.ContentFailed", Extension.Name), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };

        note.SetResourceReference(MarginProperty, ProgramResources.MediumSpace);
        again.SetResourceReference(MarginProperty, ProgramResources.MediumSpace);
        again.Click += (_, _) => Make();

        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { note, again } };
    }
}
