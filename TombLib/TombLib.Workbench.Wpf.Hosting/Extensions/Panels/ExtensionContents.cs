using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// The contents of the panels and windows of all extensions, and what happened to them. It is used on the UI thread.
/// </summary>
/// <param name="notices">Logs the faults and tells the user.</param>
/// <param name="runs">Knows the runs of the commands, to which the contents do not belong.</param>
/// <param name="text">The language of the user.</param>
/// <param name="time">Tells the time, or <see langword="null"/> for that of the computer.</param>
public sealed class ExtensionContents(ExtensionNotices notices, ExtensionRuns runs, ILocalizationService text, TimeProvider? time = null)
{
    /// <summary>The number of faults in <see cref="Span"/> after which the contents of an extension are taken out.</summary>
    public const int FaultLimit = 3;

    /// <summary>How long a fault counts. The user is told of one when none before it counts any more.</summary>
    public static readonly TimeSpan Span = TimeSpan.FromSeconds(10);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly List<ExtensionContent> _contents = [];

    // The faults of each extension that still count.
    private readonly Dictionary<string, List<DateTimeOffset>> _faults = new(StringComparer.OrdinalIgnoreCase);

    private bool _isEnding;

    /// <summary>
    /// Makes the place of a content, which is empty until it is needed.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="create">Makes the content with the code of the extension. The token is cancelled when the content is thrown away.</param>
    /// <returns>The place.</returns>
    public ExtensionContent Add(ExtensionManifest extension, Func<CancellationToken, FrameworkElement> create)
    {
        var content = new ExtensionContent(extension, create, this, runs, text);

        _contents.Add(content);

        return content;
    }

    /// <summary>
    /// Throws all contents away, when the program ends. The main window is gone by then, so faults are only logged.
    /// </summary>
    public void EndAll()
    {
        _isEnding = true;

        foreach (ExtensionContent content in _contents.ToArray())
            content.End();
    }

    /// <summary>
    /// Forgets a content that was thrown away.
    /// </summary>
    /// <param name="content">The content.</param>
    internal void Remove(ExtensionContent content)
        => _contents.Remove(content);

    /// <summary>
    /// Takes the contents of an extension out of its panels and windows, which say so instead.
    /// </summary>
    /// <param name="extension">The extension.</param>
    internal void TakeOut(ExtensionManifest extension)
    {
        foreach (ExtensionContent content in _contents.Where(content => content.Extension.Id == extension.Id).ToArray())
            content.TakeOut();
    }

    /// <summary>
    /// Logs a fault of an extension and tells the user, unless they have just been told of another one.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="what">What failed, for the log.</param>
    /// <param name="exception">The exception.</param>
    /// <returns>How many faults of the extension count now.</returns>
    internal int Report(ExtensionManifest extension, string what, Exception exception)
    {
        if (!_faults.TryGetValue(extension.Id, out List<DateTimeOffset>? times))
            _faults.Add(extension.Id, times = []);

        DateTimeOffset now = _time.GetUtcNow();

        times.RemoveAll(before => now - before >= Span);
        times.Add(now);
        notices.Report(extension, what, exception, isShown: times.Count == 1 && !_isEnding);

        return times.Count;
    }
}
