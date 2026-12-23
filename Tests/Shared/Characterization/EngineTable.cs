using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TombLib.LevelData;

namespace TestSupport;

/// <summary>
/// A golden table of what the code answers for each engine: a line per question, a column per engine, and sections by topic. The answers come from the code under test, so the table shows that a
/// change of the place that answers a question changed no answer.
/// </summary>
/// <remarks>
/// <para>
/// An answer that is too long for a column stands under its question behind a letter, and so does the message that comes with an answer. A question that throws has the type of the exception as its
/// answer, so a table with one broken question still compares the others.
/// </para>
/// <para>
/// The file is compared question by question, and a failure names the question, the engine, and both answers. <see cref="Golden"/> writes the file and has its rules: <c>TE_UPDATE_GOLDENS=1</c>.
/// </para>
/// </remarks>
public sealed partial class EngineTable
{
    private const string Separator = " | ";
    private const string DetailIndent = "    ";
    private const string EnginePlaceholder = "{engine}";
    private const string EveryEngine = "all";
    private const int LongestShownAnswer = 9;
    private const int MostReportedDifferences = 40;

    private readonly List<(string Title, List<Question> Questions)> _sections = [];
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);

    /// <summary>Gets the engines in the order of the columns.</summary>
    public static IReadOnlyList<TRVersion.Game> Engines { get; } =
    [
        TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TR5, TRVersion.Game.TR1X, TRVersion.Game.TR2X, TRVersion.Game.TR3X,
        TRVersion.Game.TRNG, TRVersion.Game.TRNGCE, TRVersion.Game.TombEngine
    ];

    /// <summary>Gets the short name of an engine, as the head of its column shows it.</summary>
    /// <param name="engine">The engine.</param>
    /// <returns>The name.</returns>
    public static string NameOf(TRVersion.Game engine)
        => engine == TRVersion.Game.TombEngine ? "TEN" : engine.ToString();

    /// <summary>Starts a section; the questions that follow belong to it.</summary>
    /// <param name="title">The topic of the section.</param>
    public void Section(string title)
        => _sections.Add((title, []));

    /// <summary>Asks a question for every engine.</summary>
    /// <param name="question">The question in plain words, with who asks it. It names one line of the table.</param>
    /// <param name="answer">Gives the answer of the code for an engine: a flag, a number, a text, a list of them, or an <see cref="EngineAnswer"/> with a message.</param>
    public void Ask(string question, Func<TRVersion.Game, object?> answer)
    {
        if (!_names.Add(_sections[^1].Title + "\n" + question))
            throw new ArgumentException($"The section {_sections[^1].Title} asks twice: {question}", nameof(question));

        _sections[^1].Questions.Add(new Question(question, [.. Engines.Select(engine => Answer(answer, engine))]));
    }

    /// <summary>
    /// Asks a question for every engine and keeps it only when the engines do not all give the same answer. It is for a sweep over many things of which few know the engine: one that starts to know it
    /// brings a line that the file does not have.
    /// </summary>
    /// <param name="question">The question, as in <see cref="Ask"/>.</param>
    /// <param name="answer">Gives the answer of the code for an engine.</param>
    public void AskIfDifferent(string question, Func<TRVersion.Game, object?> answer)
    {
        Ask(question, answer);

        List<Question> questions = _sections[^1].Questions;

        if (questions[^1].Answers.Distinct().Count() == 1)
            questions.RemoveAt(questions.Count - 1);
    }

    /// <summary>Compares the table with its golden file, or writes the file when regenerating.</summary>
    /// <param name="folder">The folder of the golden.</param>
    /// <param name="caseName">The name of the golden without its extension.</param>
    public void Verify(string folder, string caseName)
    {
        string path = Path.Combine(folder, caseName + ".txt");
        string actual = Render();

        if (!Golden.Updating && File.Exists(path))
        {
            List<string> differences = Differences(Parse(File.ReadAllText(path)), Parse(actual));

            if (differences.Count > 0)
            {
                Assert.Fail($"{differences.Count} answers differ from {path}:" + Environment.NewLine + string.Join(Environment.NewLine, differences.Take(MostReportedDifferences))
                    + Environment.NewLine + $"If the change is intended, set {Golden.UpdateVariable}=1, run the test, and review the diff of the file.");
            }
        }

        Golden.Verify(folder, caseName, actual);
    }

    private static EngineAnswer Answer(Func<TRVersion.Game, object?> answer, TRVersion.Game engine)
    {
        try
        {
            object? value = answer(engine);

            return value is EngineAnswer given ? given with { Message = given.Message is null ? null : OneLine(given.Message) } : new EngineAnswer(Text(value));
        }
        catch (Exception exception)
        {
            return new EngineAnswer("throws " + exception.GetType().Name, OneLine(exception.Message));
        }
    }

    private static string Text(object? value)
        => value switch
        {
            null => "none",
            true => "yes",
            false => "no",
            string text => text.Length == 0 ? "empty" : OneLine(text),
            IFormattable number => number.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            IEnumerable list => string.Join(", ", list.Cast<object?>().Select(Text)) is { Length: > 0 } items ? items : "nothing",
            _ => OneLine(value.ToString() ?? "none")
        };

    private static string OneLine(string text)
        => string.Join(" ", text.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Replace('|', '/');

    private string Render()
    {
        var text = new StringBuilder();

        text.AppendLine("What the code answers for each engine. Written by a test from the answers of the code, never by hand.");
        text.AppendLine("A letter stands for the longer answer below its question; a message stands there after the engines that give it, and {engine} in it is the name of each of them.");

        foreach ((string title, List<Question> questions) in _sections)
        {
            if (questions.Count == 0)
                continue;

            int width = Math.Max(title.Length + 6, questions.Max(static question => question.Name.Length));
            string head = "== " + title + " ==";

            text.AppendLine();
            text.AppendLine(head.PadRight(width) + string.Concat(Engines.Select(static engine => Separator + NameOf(engine).PadRight(LongestShownAnswer))).TrimEnd());

            foreach (Question question in questions)
                Render(text, question, width);
        }

        return text.ToString();
    }

    private static void Render(StringBuilder text, Question question, int width)
    {
        List<string> distinct = [.. question.Answers.Select(static answer => answer.Text).Distinct(StringComparer.Ordinal)];
        bool letters = distinct.Any(static answer => answer.Length > LongestShownAnswer);

        text.AppendLine(question.Name.PadRight(width)
            + string.Concat(question.Answers.Select(answer => Separator + (letters ? Letter(distinct.IndexOf(answer.Text)) : answer.Text).PadRight(LongestShownAnswer))).TrimEnd());

        if (letters)
        {
            foreach (string answer in distinct)
                text.AppendLine(DetailIndent + Letter(distinct.IndexOf(answer)) + " = " + answer);
        }

        foreach ((List<TRVersion.Game> engines, string message) in Messages(question))
            text.AppendLine(DetailIndent + (engines.Count == Engines.Count ? EveryEngine : string.Join(" ", engines.Select(NameOf))) + ": " + message);
    }

    // The messages of a question with the engines that give them. Messages that only differ in the name of their own engine are one message, with a placeholder where the name stood.
    private static List<(List<TRVersion.Game> Engines, string Message)> Messages(Question question)
    {
        var messages = new List<(List<TRVersion.Game> Engines, string[] Words)>();

        for (int index = 0; index < Engines.Count; index++)
        {
            if (question.Answers[index].Message is not { } message)
                continue;

            TRVersion.Game engine = Engines[index];
            string[] words = Word().Split(message);
            int known = messages.FindIndex(other => SameButForTheEngine(other.Words, other.Engines[0], words, engine));

            if (known < 0)
            {
                messages.Add(([engine], words));
                continue;
            }

            string[] shared = messages[known].Words;

            messages[known].Engines.Add(engine);

            for (int word = 0; word < shared.Length; word++)
                shared[word] = shared[word] == words[word] ? shared[word] : EnginePlaceholder;
        }

        return [.. messages.Select(static message => (message.Engines, string.Concat(message.Words)))];
    }

    private static bool SameButForTheEngine(string[] shared, TRVersion.Game sharedEngine, string[] words, TRVersion.Game engine)
        => shared.Length == words.Length
            && !shared.Where((word, index) => word != words[index] && !((word == EnginePlaceholder || word == sharedEngine.ToString()) && words[index] == engine.ToString())).Any();

    [GeneratedRegex(@"(\w+)")]
    private static partial Regex Word();

    private static string Letter(int index)
        => ((char)('a' + index)).ToString();

    // Reads a rendered table back: the answer and the message of every engine, by section and question.
    private static Dictionary<string, string[]> Parse(string text)
    {
        var answers = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string section = string.Empty;
        string[]? current = null;

        foreach (string line in Golden.Normalize(text).Split('\n'))
        {
            string[] cells = line.Split(Separator);

            if (line.StartsWith(DetailIndent, StringComparison.Ordinal) && current is not null)
                ApplyDetail(current, line[DetailIndent.Length..]);
            else if (line.StartsWith("== ", StringComparison.Ordinal))
                section = cells[0].Trim().Trim('=').Trim();
            else if (cells.Length == Engines.Count + 1)
                answers[section + ": " + cells[0].TrimEnd()] = current = [.. cells.Skip(1).Select(static cell => cell.TrimEnd())];
        }

        return answers;
    }

    private static void ApplyDetail(string[] answers, string detail)
    {
        if (detail.Length > 4 && detail[1..4] == " = ")
        {
            for (int index = 0; index < answers.Length; index++)
            {
                if (answers[index] == detail[..1])
                    answers[index] = detail[4..];
            }

            return;
        }

        int colon = detail.IndexOf(": ", StringComparison.Ordinal);
        string[] names = colon < 0 ? [] : detail[..colon].Split(' ');

        for (int index = 0; index < answers.Length; index++)
        {
            if (names is [EveryEngine] || names.Contains(NameOf(Engines[index])))
                answers[index] += " (" + detail[(colon + 2)..].Replace(EnginePlaceholder, Engines[index].ToString(), StringComparison.Ordinal) + ")";
        }
    }

    private static List<string> Differences(Dictionary<string, string[]> golden, Dictionary<string, string[]> actual)
    {
        var differences = new List<string>();

        foreach ((string question, string[] expected) in golden)
        {
            if (!actual.TryGetValue(question, out string[]? answers))
            {
                differences.Add($"  {question}: the question is not asked any more");
                continue;
            }

            for (int index = 0; index < expected.Length; index++)
            {
                if (expected[index] != answers[index])
                    differences.Add($"  {question}: {NameOf(Engines[index])} was [{expected[index]}] and is [{answers[index]}]");
            }
        }

        differences.AddRange(actual.Keys.Where(question => !golden.ContainsKey(question)).Select(static question => $"  {question}: the question is not in the file"));

        return differences;
    }

    private sealed record Question(string Name, IReadOnlyList<EngineAnswer> Answers);
}

/// <summary>An answer of the code for one engine.</summary>
/// <param name="Text">The answer.</param>
/// <param name="Message">The message that the user or the caller gets with it, or <see langword="null"/>.</param>
public sealed record EngineAnswer(string Text, string? Message = null);
