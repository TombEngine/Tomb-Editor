using System.Collections.Generic;

namespace TombLib.Extensions;

/// <summary>
/// A question to the user, described as plain data (<see cref="IExtensionQuestions"/>). A later version can add kinds.
/// </summary>
public abstract record Question
{
    // The program has to know how to show each kind, so all of them are in this library.
    private protected Question(string text)
        => Text = text;

    /// <summary>Gets the text that the user reads.</summary>
    public string Text { get; init; }
}

/// <summary>
/// A message that the user closes with OK before the work goes on.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Kind">What the message is, which decides about its picture.</param>
public sealed record MessageQuestion(string Text, MessageKind Kind = MessageKind.Information) : Question(Text);

/// <summary>
/// A question with a button for each answer. The program adds a button that closes the window without an answer, so none of the answers has to be "Cancel".
/// </summary>
/// <param name="Text">The question.</param>
/// <param name="Answers">One to four answers, whose titles are on the buttons. Their descriptions are not shown.</param>
public sealed record AnswerQuestion(string Text, IReadOnlyList<OptionChoice> Answers) : Question(Text)
{
    /// <summary>Gets the value of the answer that the Enter key gives, or <see langword="null"/> for the first one. Choose one that loses nothing.</summary>
    public string? Suggested { get; init; }

    /// <summary>Gets a value indicating whether an answer can lose something, which the picture of the question says.</summary>
    public bool IsWarning { get; init; }
}

/// <summary>
/// A question for one line of text.
/// </summary>
/// <param name="Text">What to enter.</param>
public sealed record TextQuestion(string Text) : Question(Text)
{
    /// <summary>Gets the text that stands there at first.</summary>
    public string Suggested { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the user can also leave it empty.</summary>
    public bool AllowsEmpty { get; init; }
}

/// <summary>
/// A question for one entry of a list, which can be long.
/// </summary>
/// <param name="Text">What to choose.</param>
/// <param name="Choices">The entries. Their descriptions are not shown.</param>
public sealed record ChoiceQuestion(string Text, IReadOnlyList<OptionChoice> Choices) : Question(Text)
{
    /// <summary>Gets the value of the entry that is chosen at first, or <see langword="null"/> for the first one.</summary>
    public string? Suggested { get; init; }
}

/// <summary>
/// A question for a file or a folder, in the dialog of Windows.
/// </summary>
/// <param name="Text">What to pick, which stands in the title of the dialog.</param>
/// <param name="Kind">What the user picks.</param>
public sealed record FileQuestion(string Text, FileOptionKind Kind = FileOptionKind.FileToOpen) : Question(Text)
{
    /// <summary>Gets the types of files that the dialog offers, or none for all files. A folder has none.</summary>
    public IReadOnlyList<FileType> Types { get; init; } = [];

    /// <summary>Gets the path where the dialog begins: a folder, or a file whose name the user finds there. An empty text leaves it to Windows.</summary>
    public string Suggested { get; init; } = string.Empty;
}
