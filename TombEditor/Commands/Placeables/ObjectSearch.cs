#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombEditor.Commands.Placeables;

/// <summary>Finds the entries of the object handbook that fit a wish in plain words.</summary>
/// <remarks>
/// The words of the wish are compared with the wish words and the slot names of an entry, which count most, and with the rest of its text, which counts little. A word also matches one that begins
/// with it, so that "flames" finds "flame". The words "stand" and "walk" find what carries Lara. Entries that fit much worse than the best one are left out.
/// </remarks>
public static class ObjectSearch
{
    /// <summary>The most entries that a search gives.</summary>
    public const int MostMatches = 6;

    private const int WholeWish = 4;
    private const int WishWord = 8;
    private const int WishWordStart = 4;
    private const int PurposeWord = 2;
    private const int OtherWord = 1;

    // A shorter word is no start of another: "car" is not the start of "carry".
    private const int ShortestStart = 4;

    private static readonly HashSet<string> s_fillers = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "and", "are", "at", "by", "can", "for", "from", "her", "i", "in", "into", "is", "it", "item", "its", "lara", "like", "make", "need", "object", "of", "on", "or", "she", "slot",
        "some", "something", "that", "the", "thing", "this", "to", "want", "when", "which", "with"
    };

    // Whoever asks for something to stand on wants an object that carries Lara, whatever its text says.
    private static readonly HashSet<string> s_standWords = new(StringComparer.OrdinalIgnoreCase) { "stand", "walk" };

    /// <summary>Finds the entries that fit a wish.</summary>
    /// <param name="entries">The entries to look through.</param>
    /// <param name="wish">The wish, in a few words.</param>
    /// <returns>At most <see cref="MostMatches"/> entries, the best first; none when no word fits.</returns>
    public static IReadOnlyList<ObjectHandbookEntry> Find(IEnumerable<ObjectHandbookEntry> entries, string wish)
    {
        string[] words = [.. WordsOf(wish).Where(static word => !s_fillers.Contains(word)).Distinct()];

        (ObjectHandbookEntry Entry, int Score)[] matches =
        [
            .. entries.Select(entry => (Entry: entry, Score: words.Sum(word => Score(entry, word)) + (IsWholeWish(entry, wish) ? WholeWish : 0)))
                .Where(static match => match.Score >= PurposeWord)
                .OrderByDescending(static match => match.Score)
        ];

        return [.. matches.TakeWhile(match => match.Score * 2 > matches[0].Score).Take(MostMatches).Select(static match => match.Entry)];
    }

    private static int Score(ObjectHandbookEntry entry, string word)
    {
        if (s_standWords.Contains(word))
            return entry.CarriesLara ? WishWord : 0;

        // The names of the slots are wish words too: whoever knows that a slot is an EMITTER may ask for it.
        string[] wishes = [.. WordsOf(entry.Wishes), .. WordsOf(entry.Names)];

        if (wishes.Contains(word))
            return WishWord;

        if (wishes.Any(other => IsSameStart(word, other)))
            return WishWordStart;

        if (WordsOf(entry.Purpose).Any(other => other == word || IsSameStart(word, other)))
            return PurposeWord;

        return WordsOf(string.Join(' ', entry.Brings, entry.Needs, entry.Place, entry.Ocb)).Contains(word) ? OtherWord : 0;
    }

    private static bool IsWholeWish(ObjectHandbookEntry entry, string wish)
        => entry.Wishes.Split(", ").Contains(wish.Trim(), StringComparer.OrdinalIgnoreCase);

    private static bool IsSameStart(string first, string second)
    {
        (string shorter, string longer) = first.Length <= second.Length ? (first, second) : (second, first);

        return shorter.Length >= ShortestStart && longer.StartsWith(shorter, StringComparison.Ordinal);
    }

    private static IEnumerable<string> WordsOf(string text)
    {
        int start = -1;

        for (int index = 0; index <= text.Length; index++)
        {
            bool isLetter = index < text.Length && char.IsAsciiLetter(text[index]);

            if (isLetter && start < 0)
            {
                start = index;
            }
            else if (!isLetter && start >= 0)
            {
                yield return text[start..index].ToLowerInvariant();
                start = -1;
            }
        }
    }
}
