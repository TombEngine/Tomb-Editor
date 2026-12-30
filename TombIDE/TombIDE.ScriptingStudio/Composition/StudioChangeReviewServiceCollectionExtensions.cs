using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombIDE.ScriptingStudio.Features.ChangeReview;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The change review slice of the composition root: the window that shows a proposed change, and the review that applies what the user chose.
/// </summary>
public static class StudioChangeReviewServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the review of proposed changes.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>Needs the documents and the workspace slices. The turn is one for all projects: <see cref="StudioContainers"/> gives it to every container.</remarks>
	public static IServiceCollection AddStudioChangeReview(this IServiceCollection services)
	{
		services.AddSingleton<ChangeReviewTurn>();
		services.TryAddScoped<IChangeReviewPrompt, WpfChangeReviewPrompt>();
		services.TryAddScoped<IChangeReviewer, ChangeReviewer>();

		return services;
	}
}
