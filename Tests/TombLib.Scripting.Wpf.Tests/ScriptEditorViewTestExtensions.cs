using Nickelony.CodeKit.TextMate.Wpf;
using System.Runtime.CompilerServices;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Features;
using TombLib.Scripting.Wpf.Highlighting;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Helpers that say what a test needs, and fail the test with a reason when it is not there.
/// </summary>
internal static class ScriptEditorViewTestExtensions
{
	/// <summary>
	/// Gets the session of a view that is attached.
	/// </summary>
	/// <param name="view">The view.</param>
	/// <returns>The session of the controllers.</returns>
	public static ScriptEditorSession RequireSession(this ScriptEditorView view)
		=> view.Session ?? throw new AssertFailedException("The view has no session: it is not attached to a document.");

	/// <summary>
	/// Gets the TextMate session of a highlighting that runs.
	/// </summary>
	/// <param name="highlighting">The highlighting.</param>
	/// <returns>The session of the tokenizer.</returns>
	public static TextMateHighlightingSession RequireSession(this SyntaxHighlightingFeature highlighting)
		=> highlighting.Session ?? throw new AssertFailedException("The highlighting runs no session: the language has no readable grammar.");

	/// <summary>
	/// Gets a value that the test expects to exist.
	/// </summary>
	/// <typeparam name="T">The type of the value.</typeparam>
	/// <param name="value">The value.</param>
	/// <param name="expression">The text of the expression, for the message of the failure.</param>
	/// <returns>The value.</returns>
	public static T Required<T>(this T? value, [CallerArgumentExpression(nameof(value))] string? expression = null)
		where T : class
		=> value ?? throw new AssertFailedException($"Expected {expression} to have a value.");

	/// <summary>
	/// Gets a value of a nullable value type that the test expects to exist.
	/// </summary>
	/// <typeparam name="T">The type of the value.</typeparam>
	/// <param name="value">The value.</param>
	/// <param name="expression">The text of the expression, for the message of the failure.</param>
	/// <returns>The value.</returns>
	public static T RequiredValue<T>(this T? value, [CallerArgumentExpression(nameof(value))] string? expression = null)
		where T : struct
		=> value ?? throw new AssertFailedException($"Expected {expression} to have a value.");
}
