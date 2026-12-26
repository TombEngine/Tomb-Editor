using System.Collections.Generic;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// Finds the programs of a project that are running. The update checks it before it replaces the files of the engine; the tests give the service a fake, so that no program has to run.
/// </summary>
public interface IGameProcessProbe
{
	/// <summary>
	/// Finds the running programs whose file is in a folder or below it.
	/// </summary>
	/// <param name="folder">The folder, normally the project folder.</param>
	/// <returns>The file names of the programs (<c>TombEngine.exe</c>); an empty list when none runs.</returns>
	IReadOnlyList<string> FindRunning(string folder);
}
