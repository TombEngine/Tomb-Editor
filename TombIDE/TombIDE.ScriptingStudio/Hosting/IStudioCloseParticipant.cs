using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// A part of the studio that can hold up the close of TombIDE, usually with a prompt (unsaved documents).
/// </summary>
/// <remarks>
/// Register it as a scoped service. The prompt is asynchronous: the host awaits it from an async event handler, so the prompt needs no
/// nested message pump (plan T40).
/// </remarks>
public interface IStudioCloseParticipant
{
	/// <summary>
	/// Asks whether TombIDE can close; may prompt the user.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when TombIDE can close; <see langword="false"/> when the user cancelled the close.</returns>
	Task<bool> CanCloseAsync(CancellationToken cancellationToken);
}
