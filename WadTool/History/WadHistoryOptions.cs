#nullable enable

namespace WadTool.History;

/// <summary>The limits of the undo history of the destination wad.</summary>
/// <param name="MaxDepth">The most steps that the undo list keeps; a run of a command is one step.</param>
/// <param name="MaxEstimatedBytes">
/// The bytes that the held objects of the undo list may take, as the entries estimate them. The history drops the oldest steps beyond it and keeps the newest even when it alone is larger.
/// </param>
/// <remarks>
/// A removed or replaced object is kept alive by its step, so the budget is memory that the user would not pay otherwise. 128 MiB holds about sixty complete characters (about two
/// megabytes of mesh data each) and is small beside a wad of a hundred moveables that is open anyway. The depth is the default of the Toolkit.
/// </remarks>
public sealed record WadHistoryOptions(int MaxDepth = 100, long MaxEstimatedBytes = 128L * 1024 * 1024);
