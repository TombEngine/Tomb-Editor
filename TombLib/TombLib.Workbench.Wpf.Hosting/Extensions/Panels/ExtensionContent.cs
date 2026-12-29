using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// The place of a content that the code of an extension makes: the inside of a panel or of a window. When the content cannot be made, laid out or drawn, a text with a button to try again stands there, and the program goes on.
/// </summary>
/// <remarks>The content is made when the place is seen for the first time (or with <see cref="Make"/>), and it stays when the place is hidden or moves to another part of the window.</remarks>
public sealed class ExtensionContent : Border
{
    private readonly Func<CancellationToken, FrameworkElement> _create;
    private readonly ExtensionContents _all;
    private readonly ExtensionRuns _runs;
    private readonly ILocalizationService _text;

    private State _state = State.Empty;
    private CancellationTokenSource? _life;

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

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _state is State.Empty)
                Make();
        };
    }

    private enum State
    {
        Empty,
        Made,
        Failed,
        Ended
    }

    /// <summary>Gets the extension.</summary>
    public ExtensionManifest Extension { get; }

    /// <summary>
    /// Makes the content, unless it is there.
    /// </summary>
    /// <returns><see langword="false"/> when it failed.</returns>
    public bool Make()
    {
        if (_state is State.Made or State.Ended)
            return _state is State.Made;

        var life = new CancellationTokenSource();
        FrameworkElement? content = null;
        Exception? fault = null;

        _state = State.Empty;
        _life = life;
        _runs.CallOutside(() => fault = Try(() =>
        {
            content = _create(life.Token);
            Child = content;
        }));

        if (fault is null && content is null)
        {
            _all.Report(Extension, $"The extension {Extension.Name} made no content.", new InvalidOperationException("There is no content."));
            TakeOut();
        }
        else if (fault is not null)
        {
            Fail(fault, "make its content");
        }
        else
        {
            _state = State.Made;
        }

        return _state is State.Made;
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
    internal void End()
    {
        if (_state is State.Ended)
            return;

        _state = State.Ended;
        _all.Remove(this);
        Release();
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

    // The place cannot show the content either way. A fault of the program itself goes on to where the program asks the user about its faults.
    private void Fail(Exception fault, string work)
    {
        if (FaultOrigin.Find(fault, typeof(ExtensionContent)).IsProgram)
            Dispatcher.BeginInvoke(() => ExceptionDispatchInfo.Throw(fault));
        else
            _all.Report(Extension, $"The extension {Extension.Name} failed to {work}.", fault);

        TakeOut();
    }

    private void Release()
    {
        CancellationTokenSource? life = _life;
        var content = Child as IDisposable;

        _life = null;
        ReportFault(Try(() => Child = null));
        ReportFault(Try(() => life?.Cancel()));
        ReportFault(Try(() => content?.Dispose()));
    }

    private void ReportFault(Exception? fault)
    {
        if (fault is not null)
            _all.Report(Extension, $"The extension {Extension.Name} failed to end its content.", fault);
    }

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
