using System.Text.RegularExpressions;

namespace R8Codemod;

/// <summary>Which kinds of use a run rewrites.</summary>
/// <param name="Aliases">Rename the old alias keys.</param>
/// <param name="Defaults">Rewrite the uses of <c>Defaults</c>.</param>
internal readonly record struct RewriteOptions(bool Aliases, bool Defaults)
{
    /// <summary>Gets the options that rewrite everything.</summary>
    public static RewriteOptions All => new(true, true);
}

/// <summary>
/// Rewrites the text of one XAML or C# file. It finds the uses with the same patterns as the host guard tests of DarkUI.WPF.Tests
/// (<c>ResourceKeyReads</c> and <c>HostScans</c>), on the text without its comments, so every use that a guard counts is either rewritten or refused with a reason, and the
/// number of both together is the number that the guard reports. Everything outside the edits stays byte for byte as it was.
/// </summary>
internal sealed partial class FileRewriter
{
    private const string DarkUiNamespaceUri = "http://schemas.darkui.wpf/xaml";

    private readonly RenameTable _renames;
    private readonly MetricMap _metrics;
    private readonly RewriteOptions _options;

    /// <summary>Creates a rewriter.</summary>
    public FileRewriter(RenameTable renames, MetricMap metrics, RewriteOptions options)
    {
        _renames = renames;
        _metrics = metrics;
        _options = options;
    }

    /// <summary>Rewrites the text of a file.</summary>
    /// <param name="relativePath">The path of the file; its extension tells XAML from C#.</param>
    /// <param name="text">The text of the file, as decoded from its bytes.</param>
    public RewriteResult Rewrite(string relativePath, string text)
    {
        bool xaml = relativePath.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase);
        string code = xaml ? CommentBlanker.Xaml(text) : CommentBlanker.CSharp(text);
        var run = new Run(text, code);

        if (xaml)
            RewriteXaml(run);
        else
            RewriteCSharp(run);

        string result = run.Apply();
        int removed = 0;
        int kept = 0;

        foreach (string prefix in run.TouchedPrefixes)
        {
            if (TryRemoveNamespace(result, prefix, out string withoutNamespace))
            {
                result = withoutNamespace;
                removed++;
            }
            else
            {
                kept++;
            }
        }

        return new RewriteResult(result, run.Edits, run.Refusals, removed, kept);
    }

    private void RewriteXaml(Run run)
    {
        if (_options.Aliases)
        {
            var defined = DefinedKeys().Matches(run.Code).Select(static match => match.Groups["key"].Value).ToHashSet(StringComparer.Ordinal);

            foreach (Match match in ResourceReference().Matches(run.Code))
            {
                Group key = match.Groups["key"];

                if (!_renames.IsAlias(key.Value))
                    continue;

                Decision decision = DecideAlias(key.Value);

                if (decision.NewKey is null)
                    run.Refuse(match.Index, UseKind.Alias, match.Value, decision.Reason ?? string.Empty);
                else if (defined.Contains(key.Value))
                    run.Refuse(match.Index, UseKind.Alias, match.Value, "the file defines this key itself, so the read may mean its own copy");
                else
                    run.Replace(key.Index, key.Length, decision.NewKey, UseKind.Alias, match.Index, match.Value, Splice(match, key, decision.NewKey));
            }

            // A dock brush that is read by its ResourceKeys member is counted as an alias read, and has no resource key to rename to.
            foreach (Match match in DockMember().Matches(run.Code))
            {
                string key = $"[ResourceKeys.{match.Groups["member"].Value}]";

                if (_renames.IsAlias(key))
                    run.Refuse(match.Index, UseKind.Alias, match.Value, _renames.Decide(key).Reason ?? string.Empty);
            }
        }

        if (_options.Defaults)
            RewriteDefaultsUses(run);
    }

    private void RewriteDefaultsUses(Run run)
    {
        var declarations = NamespaceDeclarations(run.Code);

        foreach (Match match in DefaultsUse().Matches(run.Code))
        {
            string prefix = match.Groups["prefix"].Value;
            string member = match.Groups["member"].Value;

            if (!declarations.TryGetValue(prefix, out var uris))
            {
                run.Refuse(match.Index, UseKind.Defaults, match.Value, $"the prefix {prefix} is not declared in this file");
                continue;
            }

            if (!uris.All(IsDarkUiNamespace))
            {
                run.Refuse(match.Index, UseKind.Defaults, match.Value, $"the prefix {prefix} does not stand for DarkUI.WPF in every declaration of this file");
                continue;
            }

            Decision decision = _metrics.Decide(member);

            if (decision.NewKey is null)
            {
                run.Refuse(match.Index, UseKind.Defaults, match.Value, $"{member}: {decision.Reason}");
                continue;
            }

            string replacement = "{StaticResource " + decision.NewKey + "}";

            run.Replace(match.Index, match.Length, replacement, UseKind.Defaults, match.Index, match.Value, replacement);
            run.TouchedPrefixes.Add(prefix);
        }
    }

    private void RewriteCSharp(Run run)
    {
        if (_options.Aliases)
        {
            foreach (Match match in KeyLiteral().Matches(run.Code))
            {
                Group key = match.Groups["key"];

                if (!_renames.IsAlias(key.Value))
                    continue;

                int end = key.Index + key.Length;
                bool whole = end < run.Code.Length && run.Code[end] == '"';
                string literal = run.Code[(key.Index - 1)..(whole ? end + 1 : end)];
                Decision decision = DecideAlias(key.Value);

                if (decision.NewKey is null)
                    run.Refuse(key.Index, UseKind.Alias, literal, decision.Reason ?? string.Empty);
                else if (!whole)
                    run.Refuse(key.Index, UseKind.Alias, literal, "the key is only the start of a longer string");
                else if (LooksLikeDefinition(run.Code, key.Index - 1, end + 1))
                    run.Refuse(key.Index, UseKind.Alias, literal, "the string looks like a definition of the key, not a read");
                else
                    run.Replace(key.Index, key.Length, decision.NewKey, UseKind.Alias, key.Index, literal, "\"" + decision.NewKey + "\"");
            }
        }

        // A Defaults member has no key to read in code: the guard counts it, and the code is edited by hand (FindResource of the Metric_ key).
        if (_options.Defaults && run.Code.Contains("DarkUI.WPF", StringComparison.Ordinal))
        {
            foreach (Match match in CSharpDefaultsRead().Matches(run.Code))
                run.Refuse(match.Index, UseKind.Defaults, match.Value, "a C# read has no resource form: use the Metric_ resource by hand");
        }
    }

    // The overlay pair is migrated by hand, whatever the table says.
    private Decision DecideAlias(string key)
        => OverlayPairKeys.IsMatch(key) ? Decision.Refuse("overlay pair: migrate by hand (I2/I7)") : _renames.Decide(key);

    // The text of a match with one of its groups replaced.
    private static string Splice(Match match, Group group, string replacement)
        => match.Value[..(group.Index - match.Index)] + replacement + match.Value[(group.Index - match.Index + group.Length)..];

    // An indexer assignment, Resources["key"] = value, or an Add("key", value) call defines the key.
    private static bool LooksLikeDefinition(string code, int openQuote, int afterClose)
    {
        int lineStart = code.LastIndexOf('\n', Math.Max(0, openQuote - 1)) + 1;
        string before = code[lineStart..openQuote];

        return AssignedIndexer().IsMatch(code, afterClose) || before.EndsWith(".Add(", StringComparison.Ordinal);
    }

    // The declarations of a prefix in a file: one prefix can be declared on several elements.
    private static Dictionary<string, List<string>> NamespaceDeclarations(string code)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (Match match in NamespaceDeclaration().Matches(code))
        {
            string prefix = match.Groups["prefix"].Value;

            if (!result.TryGetValue(prefix, out var uris))
                result[prefix] = uris = [];

            uris.Add(match.Groups["uri"].Value.Trim());
        }

        return result;
    }

    private static bool IsDarkUiNamespace(string uri)
        => string.Equals(uri, DarkUiNamespaceUri, StringComparison.Ordinal) || DarkUiClrNamespace().IsMatch(uri);

    /// <summary>
    /// Removes the declaration of a prefix that nothing in the file uses any more. The prefix stays when it is declared more than once, is named by
    /// <c>mc:Ignorable</c>, or has any other use.
    /// </summary>
    private static bool TryRemoveNamespace(string text, string prefix, out string result)
    {
        result = text;

        string code = CommentBlanker.Xaml(text);
        var declarations = NamespaceDeclarations(code);

        if (!declarations.TryGetValue(prefix, out var uris) || uris.Count != 1)
            return false;

        string escaped = Regex.Escape(prefix);
        Match declaration = Regex.Match(code, $@"\s+xmlns:{escaped}\s*=\s*(?:""[^""]*""|'[^']*')");

        if (!declaration.Success)
            return false;

        // Any other use of the prefix keeps the declaration, one in a comment too: the comment may hold markup that comes back.
        string rest = text.Remove(declaration.Index, declaration.Length);

        if (Regex.IsMatch(rest, $@"(?<![\w.\-]){escaped}:(?!//)"))
            return false;

        if (Regex.IsMatch(code, $@"Ignorable\s*=\s*""[^""]*(?<![\w.\-]){escaped}(?![\w.\-])"))
            return false;

        result = rest;

        return true;
    }

    /// <summary>The edits of one file: the matches are found in the text without comments and applied to the original text.</summary>
    private sealed class Run
    {
        private readonly string _text;
        private readonly List<(int Offset, int Length, string Replacement)> _changes = [];
        private readonly int[] _lineStarts;

        public Run(string text, string code)
        {
            _text = text;
            Code = code;

            var starts = new List<int> { 0 };

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    starts.Add(i + 1);
            }

            _lineStarts = [.. starts];
        }

        /// <summary>Gets the text of the file with its comments blanked; the offsets are the same as in the file.</summary>
        public string Code { get; }

        public List<Edit> Edits { get; } = [];

        public List<Refusal> Refusals { get; } = [];

        /// <summary>Gets the namespace prefixes of the edits, which may have become unused.</summary>
        public HashSet<string> TouchedPrefixes { get; } = new(StringComparer.Ordinal);

        public void Replace(int offset, int length, string replacement, UseKind kind, int reportOffset, string before, string after)
        {
            _changes.Add((offset, length, replacement));
            Edits.Add(new Edit(LineOf(reportOffset), kind, before, after));
        }

        public void Refuse(int offset, UseKind kind, string text, string reason)
            => Refusals.Add(new Refusal(LineOf(offset), kind, text, reason));

        public string Apply()
        {
            if (_changes.Count == 0)
                return _text;

            var builder = new System.Text.StringBuilder(_text);

            foreach (var (offset, length, replacement) in _changes.OrderByDescending(static change => change.Offset))
                builder.Remove(offset, length).Insert(offset, replacement);

            return builder.ToString();
        }

        private int LineOf(int offset)
        {
            int index = Array.BinarySearch(_lineStarts, offset);

            return (index >= 0 ? index : ~index - 1) + 1;
        }
    }

    // The same patterns as the guards of DarkUI.WPF.Tests (ResourceKeyReads and HostScans).
    [GeneratedRegex(@"\{\s*(?:DynamicResource|StaticResource)\s+(?:ResourceKey\s*=\s*)?(?<key>[A-Za-z]\w*)\s*\}")]
    private static partial Regex ResourceReference();

    [GeneratedRegex(@"ResourceKeys\.(?<member>\w+)\s*\}")]
    private static partial Regex DockMember();

    [GeneratedRegex(@"""(?<key>(?:Brush|Color|Opacity|Dock|DarkUI|DropShadow|Legacy)_?\w*)")]
    private static partial Regex KeyLiteral();

    [GeneratedRegex(@"\{\s*x:Static\s+(?<prefix>\w+):Defaults\.(?<member>\w+)\s*\}")]
    private static partial Regex DefaultsUse();

    [GeneratedRegex(@"\bDefaults\.(?!CurrentTheme\b)\w+")]
    private static partial Regex CSharpDefaultsRead();

    [GeneratedRegex(@"x:Key\s*=\s*""(?<key>[^""]+)""")]
    private static partial Regex DefinedKeys();

    [GeneratedRegex(@"xmlns:(?<prefix>[\w.\-]+)\s*=\s*(?:""(?<uri>[^""]*)""|'(?<uri>[^']*)')")]
    private static partial Regex NamespaceDeclaration();

    [GeneratedRegex(@"^clr-namespace:DarkUI\.WPF(?:;assembly=DarkUI\.WPF)?$")]
    private static partial Regex DarkUiClrNamespace();

    [GeneratedRegex(@"\G\s*\]\s*=(?!=)")]
    private static partial Regex AssignedIndexer();
}
