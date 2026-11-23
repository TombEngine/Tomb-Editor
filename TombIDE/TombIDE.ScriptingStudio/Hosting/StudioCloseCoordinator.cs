using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// Asks every <see cref="IStudioCloseParticipant"/> in turn whether TombIDE can close; the first refusal ends the question.
/// </summary>
internal sealed class StudioCloseCoordinator(IEnumerable<IStudioCloseParticipant> participants)
{
	private readonly IReadOnlyList<IStudioCloseParticipant> _participants = [.. participants];

	/// <summary>
	/// Asks the participants.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when no participant refused.</returns>
	public async Task<bool> CanCloseAsync(CancellationToken cancellationToken)
	{
		foreach (IStudioCloseParticipant participant in _participants)
		{
			if (!await participant.CanCloseAsync(cancellationToken).ConfigureAwait(true))
				return false;
		}

		return true;
	}
}
