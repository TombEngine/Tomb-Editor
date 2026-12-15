namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// Creates the studio for one project.
/// </summary>
/// <remarks>
/// This is the whole of what TombIDE passes in: a project source. The factory takes no IDE, no game project and no messenger, so a
/// different project model (plan T25) only needs a different <see cref="IScriptingStudioProjectSource"/>.
/// </remarks>
public interface IScriptingStudioHostFactory
{
	/// <summary>
	/// Creates a studio for a project.
	/// </summary>
	/// <param name="project">What the studio needs to know about the project.</param>
	/// <returns>The studio, not yet mounted.</returns>
	IScriptingStudioHost Create(IScriptingStudioProjectSource project);
}
