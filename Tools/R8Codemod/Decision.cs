namespace R8Codemod;

/// <summary>What the codemod does with one old key or one <c>Defaults</c> member: a new key to write, or the reason why it will not touch it.</summary>
/// <param name="NewKey">The key that replaces the old one, or <see langword="null"/> when the use is refused.</param>
/// <param name="Reason">Why the use is refused, or <see langword="null"/> when it is rewritten.</param>
internal readonly record struct Decision(string? NewKey, string? Reason)
{
    /// <summary>Gets a decision that rewrites the use to a key.</summary>
    public static Decision Rename(string newKey)
        => new(newKey, null);

    /// <summary>Gets a decision that leaves the use alone and reports it.</summary>
    public static Decision Refuse(string reason)
        => new(null, reason);
}

/// <summary>The kind of use that an edit or a refusal is about; the guard tests of the R8 plan count each kind on its own.</summary>
internal enum UseKind
{
    /// <summary>A read of an old alias key (<c>HostAliasReadTests</c>).</summary>
    Alias,

    /// <summary>A use of a <c>Defaults</c> member (<c>HostDefaultsStaticTests</c>).</summary>
    Defaults
}

/// <summary>A use that the codemod rewrote.</summary>
/// <param name="Line">The 1-based line of the use.</param>
/// <param name="Kind">The kind of use.</param>
/// <param name="Before">The text before the edit.</param>
/// <param name="After">The text after the edit.</param>
internal sealed record Edit(int Line, UseKind Kind, string Before, string After);

/// <summary>A use that the codemod found and did not rewrite.</summary>
/// <param name="Line">The 1-based line of the use.</param>
/// <param name="Kind">The kind of use.</param>
/// <param name="Text">The text of the use.</param>
/// <param name="Reason">Why it was left alone.</param>
internal sealed record Refusal(int Line, UseKind Kind, string Text, string Reason);

/// <summary>The result of the rewrite of one file.</summary>
/// <param name="Text">The text after the rewrite; the text of the file when nothing changed.</param>
/// <param name="Edits">The uses that were rewritten.</param>
/// <param name="Refusals">The uses that were found and left alone.</param>
/// <param name="NamespacesRemoved">The number of <c>xmlns</c> declarations that became unused and were removed.</param>
/// <param name="NamespacesKept">The number of <c>xmlns</c> declarations that the edits touched and that stay, because the prefix still has a use in the file.</param>
internal sealed record RewriteResult(string Text, IReadOnlyList<Edit> Edits, IReadOnlyList<Refusal> Refusals, int NamespacesRemoved, int NamespacesKept = 0)
{
    /// <summary>Gets the number of uses of a kind that the rewrite found: the ones it rewrote and the ones it refused. This is the number that the guard tests count.</summary>
    public int Found(UseKind kind)
        => Edits.Count(edit => edit.Kind == kind) + Refusals.Count(refusal => refusal.Kind == kind);
}
