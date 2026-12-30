using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions;

/// <summary>
/// A button among the options of an extension. It runs code of the extension and shows the answer beside it. It has no value, so nothing is stored for it, and a command cannot ask for it.
/// </summary>
/// <param name="Name">The name of the button inside the extension.</param>
/// <param name="Title">The text of the button.</param>
/// <param name="RunAsync">
/// Does the work, on the UI thread, and gives the answer. An exception is shown as a failure with its message. The button cannot be pressed again before the work has ended.
/// </param>
/// <example>
/// A button that tries the address as the user has typed it, and one that sets other options:
/// <code>
/// new ButtonOption("test", "Test the connection", async run =&gt;
/// {
///     using HttpResponseMessage response = await s_client.GetAsync(run.Get(s_address), run.CancellationToken);
///
///     return response.IsSuccessStatusCode ? new ButtonAnswer("The server answers.") : new ButtonAnswer($"The server answers with {response.StatusCode}.") { HasFailed = true };
/// });
///
/// new ButtonOption("recommended", "Use recommended", async _ =&gt;
/// {
///     await options.SetAsync([OptionValue.Create(s_scale, 1), OptionValue.Create(s_format, "gltf")]);
///
///     return new ButtonAnswer("The recommended values are set.");
/// });
/// </code>
/// </example>
public sealed record ButtonOption(string Name, string Title, Func<ButtonRun, Task<ButtonAnswer>> RunAsync) : ExtensionOption(Name, Title);

/// <summary>
/// One press of a <see cref="ButtonOption"/>.
/// </summary>
public sealed class ButtonRun
{
    /// <summary>Gets the token that is cancelled when the user presses Cancel beside the button and when the program ends. The work goes on when the user closes the options, and the button shows it when they are opened again.</summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>Gets the values that the options show, by their names, also those that the user has not applied yet. <see cref="IExtensionOptions"/> has the ones that count.</summary>
    public IReadOnlyDictionary<string, object> Values { get; init; } = new Dictionary<string, object>();

    /// <summary>
    /// Gets the value that an option shows.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="option">The option.</param>
    /// <returns>The value as it was when the button was pressed.</returns>
    public T Get<T>(ExtensionOption<T> option)
        => Values.TryGetValue(option.Name, out object? value) ? (T)value : option.Default;
}

/// <summary>
/// What a <see cref="ButtonOption"/> answers.
/// </summary>
/// <param name="Text">What the user reads beside the button; an empty text shows that the work is done.</param>
public sealed record ButtonAnswer(string Text)
{
    /// <summary>Gets a value indicating whether the work failed, which is shown as an error.</summary>
    public bool HasFailed { get; init; }
}
