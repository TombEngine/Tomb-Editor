namespace TombLib.Scripting.Languages;

/// <summary>
/// Describes one problem in the options of a language binding.
/// </summary>
/// <remarks>
/// Options come from hand-written engine profile files, so the message is invariant English for the author of the
/// file, not text for the end user.
/// </remarks>
/// <param name="OptionName">The name of the option that has the problem.</param>
/// <param name="Message">What is wrong with the option.</param>
public sealed record ScriptLanguageOptionsIssue(string OptionName, string Message);
