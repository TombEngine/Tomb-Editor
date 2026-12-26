using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.Toolkit.QuickPick;

namespace TombLib.Workbench.Palette;

/// <summary>
/// Hands the rows of the command mode to a host that decides, row by row, whether a command is listed and whether it is dimmed, and lets the mode answer a text that has no prefix.
/// </summary>
/// <remarks>
/// Everything but that is the inner provider's own, so the mode keeps its texts, its filter and its recent items.
/// </remarks>
internal sealed class CommandRowProvider : IQuickPickProvider
{
    private readonly IQuickPickProvider _inner;
    private readonly Func<QuickPickItem, QuickPickItem?>? _refine;
    private readonly bool _ignoreCommandPrefix;

    /// <param name="inner">The command provider.</param>
    /// <param name="refine">Decides how a row is shown, or <see langword="null"/> to show every row as it is.</param>
    /// <param name="ignoreCommandPrefix">
    /// <see langword="true"/> when the mode is offered under the empty prefix, so the <c>&gt;</c> that opens it is part of the text and not of the query: the filter leaves it out.
    /// </param>
    public CommandRowProvider(IQuickPickProvider inner, Func<QuickPickItem, QuickPickItem?>? refine, bool ignoreCommandPrefix = false)
    {
        _inner = inner;
        _refine = refine;
        _ignoreCommandPrefix = ignoreCommandPrefix;
    }

    public string Prefix
        => _ignoreCommandPrefix ? string.Empty : _inner.Prefix;

    public string Name
        => _inner.Name;

    public string Placeholder
        => _inner.Placeholder;

    public QuickPickFilterMode FilterMode
        => _inner.FilterMode;

    public QuickPickGroup? RecentGroup
        => _inner.RecentGroup;

    public TimeSpan? QueryDebounceDelay
        => _inner.QueryDebounceDelay;

    public string? InitialActiveKey
        => _inner.InitialActiveKey;

    public string EmptyText
        => _inner.EmptyText;

    public event EventHandler? ItemsChanged
    {
        add => _inner.ItemsChanged += value;
        remove => _inner.ItemsChanged -= value;
    }

    public string GetFilterText(string query)
        => _inner.GetFilterText(_ignoreCommandPrefix && query.StartsWith(PaletteModes.Commands.Prefix, StringComparison.Ordinal) ? query[PaletteModes.Commands.Prefix.Length..] : query);

    public async Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuickPickItem> items = await _inner.GetItemsAsync(request, cancellationToken).ConfigureAwait(true);

        return _refine is null ? items : [.. items.Select(_refine).OfType<QuickPickItem>()];
    }

    public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
        => _inner.AcceptAsync(request, cancellationToken);

    public void Preview(QuickPickItem item)
        => _inner.Preview(item);

    public void CancelPreview()
        => _inner.CancelPreview();

    public void OnDeactivated()
        => _inner.OnDeactivated();
}
