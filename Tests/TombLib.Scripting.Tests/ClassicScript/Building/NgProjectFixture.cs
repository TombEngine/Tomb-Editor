using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.ClassicScript.Building;

/// <summary>
/// A throwaway TRNG project on disk: a project root with an engine folder (<c>Objects.h</c>) and a <c>Script</c> folder.
/// </summary>
internal sealed class NgProjectFixture : IDisposable
{
	public const string ValidScript =
		"[Language]\r\nFile= 0,English.txt\r\n\r\n[Title]\r\nLevel= data\\title,0\r\nLoadCamera= 0,0,0,0,0,0,0\r\n\r\n"
		+ "[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nLoadCamera= 0,0,0,0,0,0,0\r\n";

	public const string ValidLanguage = "[Strings]\r\nFirst Level\r\n\r\n[PSXStrings]\r\nPSX Text\r\n\r\n[PCStrings]\r\nPC Text\r\n";

	public NgProjectFixture()
	{
		Root = Path.Combine(Path.GetTempPath(), "TombLibScriptingTests", Path.GetRandomFileName());
		EngineFolder = Path.Combine(Root, "Engine");
		ScriptFolder = Path.Combine(EngineFolder, "script");

		Directory.CreateDirectory(ScriptFolder);
		File.WriteAllText(Path.Combine(EngineFolder, "Objects.h"), string.Empty);

		WriteScript(ValidScript);
		WriteScriptFile("English.txt", ValidLanguage);
	}

	public string Root { get; }

	public string EngineFolder { get; }

	public string ScriptFolder { get; }

	public string ScriptPath => Path.Combine(ScriptFolder, "script.txt");

	public static ScriptEngineProfile CreateProfile(string rootFolder = ".")
		=> new(new("trng"), [new LanguageBinding(ClassicScriptIds.Language, rootFolder, ["*.txt"], [])], [new BuilderBinding(ClassicScriptIds.NgScripterBuilder, ["*.txt"])], [], [], null);

	public ScriptWorkspace CreateWorkspace(ScriptEngineProfile? profile = null)
		=> new(Root, ScriptFolder, EngineFolder, profile ?? CreateProfile(), new ScriptResourceLocator(AppContext.BaseDirectory));

	public void WriteScript(string text)
		=> WriteScriptFile("script.txt", text);

	public void WriteScriptFile(string name, string text)
		=> File.WriteAllText(Path.Combine(ScriptFolder, name), text, TombLib.Scripting.IO.ScriptEncodings.Windows1252);

	public void Dispose()
	{
		try
		{
			Directory.Delete(Root, recursive: true);
		}
		catch (IOException)
		{
			// A temp folder that is still locked is left for the system to clean.
		}
	}
}
