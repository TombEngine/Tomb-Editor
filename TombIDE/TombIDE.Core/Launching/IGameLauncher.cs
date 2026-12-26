using TombIDE.Core.Processes;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// Starts the game of a project: the launch gate and the start of the program.
/// </summary>
public interface IGameLauncher
{
	/// <summary>
	/// Asks the launch gate whether the game of a project can start now. Nothing is started.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The decision.</returns>
	GameLaunchDecision Evaluate(Project project);

	/// <summary>
	/// Starts the game when the launch gate lets it. A game that is blocked or running is not started.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The decision that was acted on; the game was started exactly when its status is <see cref="GameLaunchStatus.Ready"/>.</returns>
	/// <exception cref="ProcessStartException">The launcher could not be started.</exception>
	GameLaunchDecision Launch(Project project);

	/// <summary>
	/// Asks whether the splash screen of the project can be previewed: the launcher is TombIDE's own (its original file name is <c>launch.exe</c>). Nothing is started.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The decision.</returns>
	SplashPreviewDecision EvaluateSplashPreview(Project project);

	/// <summary>
	/// Runs the launcher in its preview mode (<c>-p</c>), which shows the splash screen of the project from the files that are saved and ends. Nothing starts when the preview is not
	/// possible.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The decision that was acted on; the launcher was started exactly when its status is <see cref="SplashPreviewStatus.Ready"/>.</returns>
	/// <exception cref="ProcessStartException">The launcher could not be started.</exception>
	SplashPreviewDecision StartSplashPreview(Project project);
}
