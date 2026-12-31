using System.Diagnostics.CodeAnalysis;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// What stands in the way of something that TombIDE can do to a project otherwise.
/// </summary>
/// <param name="Kind">
/// What kind of reason it is. After <see cref="RefusalKind.Busy"/> it can go away by itself or when the user closes something, such as a game that runs; the others need more, such as the rights to a file.
/// </param>
/// <param name="Reason">What the user would read, in the language of the user. It names the file or the program.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record ProjectObstacle(RefusalKind Kind, string Reason);
