using Microsoft.Extensions.Logging;
using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The log of one extension. It keeps an extension that writes without end from filling the file, and says what it left out.
/// </summary>
/// <remarks>An exception is written as a part of the text, so its message is cut and indented like it.</remarks>
/// <param name="logger">The logger with the stamp of the extension.</param>
/// <param name="time">Tells the time.</param>
public sealed class ExtensionLog(ILogger logger, TimeProvider time) : IExtensionLog
{
    /// <summary>The most entries in one <see cref="Span"/>. The failures that the program notices are counted apart, so what an extension writes itself does not hide them.</summary>
    public const int MaximumEntries = 200;

    /// <summary>The most characters of one text, and of one exception.</summary>
    public const int MaximumLength = 10_000;

    // The lines after the first are indented, so none of them looks like an entry of the program.
    private const string NextLine = "\n    ";

    /// <summary>The time after which an extension can write <see cref="MaximumEntries"/> again.</summary>
    public static readonly TimeSpan Span = TimeSpan.FromSeconds(10);

    private readonly object _lock = new();
    private long _begin = time.GetTimestamp();
    private int _written;
    private int _failures;
    private int _leftOut;

    /// <summary>Gets a value indicating whether the program has noticed a failure of the extension since it started.</summary>
    public bool HasFailure { get; private set; }

    /// <inheritdoc />
    public void Info(string text)
        => Write(LogLevel.Information, text, null, ref _written);

    /// <inheritdoc />
    public void Warning(string text, Exception? exception = null)
        => Write(LogLevel.Warning, text, exception, ref _written);

    /// <inheritdoc />
    public void Error(string text, Exception? exception = null)
        => Write(LogLevel.Error, text, exception, ref _written);

    /// <summary>
    /// Writes a failure of the extension that the program noticed.
    /// </summary>
    /// <param name="text">What failed.</param>
    /// <param name="exception">What was thrown, or <see langword="null"/>.</param>
    public void Fail(string text, Exception? exception = null)
    {
        HasFailure = true;
        Write(LogLevel.Error, text, exception, ref _failures);
    }

    // The entries keep their order, so the notes about what was left out stand where it is missing.
    private void Write(LogLevel level, string? text, Exception? exception, ref int written)
    {
        lock (_lock)
        {
            if (time.GetElapsedTime(_begin) >= Span)
                BeginSpan();

            if (written < MaximumEntries)
            {
                written++;
                Hand(level, Shape(text ?? string.Empty) + (exception is null ? string.Empty : NextLine + Shape(exception.ToString())));
            }
            else if (_leftOut++ == 0)
            {
                Hand(LogLevel.Warning, $"The extension writes more than {MaximumEntries} entries in {Span.TotalSeconds:0} seconds, so the next ones are left out.");
            }
        }
    }

    private void BeginSpan()
    {
        if (_leftOut > 0)
            Hand(LogLevel.Warning, $"{_leftOut} entries were left out.");

        _begin = time.GetTimestamp();
        _written = 0;
        _failures = 0;
        _leftOut = 0;
    }

    // The text is no template: it can hold braces. It is handed on as it is.
    private void Hand(LogLevel level, string text)
        => logger.Log(level, default, text, null, static (state, _) => state);

    private static string Shape(string text)
    {
        if (text.Length > MaximumLength)
            text = $"{text[..MaximumLength]}... ({text.Length - MaximumLength} more characters were left out)";

        return text.ReplaceLineEndings(NextLine);
    }
}
