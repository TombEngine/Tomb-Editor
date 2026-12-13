using System;
using System.Linq;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombLib.Scripting.IrisScript.Cleaning;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The short scripts that the previews of the Options window show, one for each language (plan phase 8): they hold a comment, a header, a name, a number and a string, so a
/// color theme and the settings of the editor show on every kind of token.
/// </summary>
internal static class PreviewSamples
{
	private const string LineBreak = "\r\n";

	/// <summary>
	/// Gets the sample of a language.
	/// </summary>
	/// <param name="languageId">The id of the language, for example <c>lua</c>.</param>
	/// <returns>The text of the sample, or a neutral text for a language that has none.</returns>
	public static string For(string languageId)
		=> languageId.ToLowerInvariant() switch
		{
			// The script of the preview of the WinForms studio (ClassicScriptSettingsControl): the spacing is bare, so every Reindent option has something to change. The Name line is
			// added: a comment and the gap before it are never reformatted, so the reduction of spaces needs spaces inside the code.
			// The Snow line is a command that TRNG added (F100): in a TRNG project the sample shows the color of the new commands next to Name and Layer1 of the classic script.
			"irisscript" => "[Level]\r\nName=The  Temple  of  Karnak\r\nRain=ENABLED,12   ; Has error\r\nSnow=SNOW_ALL_OUTSIDE\r\nLayer1=128,128,>\r\n\t\t128,-8\r\nMirror=69,$2137\r\n[Level]",
			"gameflow" => "; The first level\r\nTITLE:\r\n  FILE: DATA\\TITLE\r\n  LEVEL: Caves, DATA\\CAVES, 2\r\n  LOAD_PIC: \"PIX\\CAVES.BMP\"\r\n",
			"lua" => "-- The first level\r\nlocal function OnStart()\r\n\tlocal health = 1000\r\n\tTEN.Util.PrintLog(\"Welcome, Lara\", TEN.Util.LogLevel.INFO)\r\nend\r\n\r\nLevelFuncs.OnStart = OnStart\r\n",
			"trx" => "{\r\n\t// The first level\r\n\t\"levels\": [\r\n\t\t{\r\n\t\t\t\"path\": \"data/level1.phd\",\r\n\t\t\t\"music_track\": 57,\r\n\t\t\t\"sequence\": [{\"type\": \"loop_game\"}]\r\n\t\t}\r\n\t]\r\n}\r\n",
			_ => "A short text\r\nfor the preview.\r\n"
		};

	/// <summary>
	/// Gets the sample of a language as the settings that the Options window holds make it: a language that has options for the Reindent command shows its sample reindented
	/// with them, line by line through the same formatter as the command.
	/// </summary>
	/// <param name="languageId">The id of the language.</param>
	/// <param name="read">Gives the value of a setting as the window holds it.</param>
	/// <returns>The text of the sample.</returns>
	public static string For(string languageId, Func<SettingDescriptor, object?> read)
	{
		string sample = For(languageId);

		return string.Equals(languageId, "irisscript", StringComparison.OrdinalIgnoreCase) ? ReindentIrisScript(sample, read) : sample;
	}

	private static string ReindentIrisScript(string sample, Func<SettingDescriptor, object?> read)
	{
		bool Flag(SettingDescriptor<bool> descriptor)
			=> read(descriptor) is bool value ? value : descriptor.Default;

		var options = new IrisScriptFormatOptions(
			Flag(IrisScriptSettings.SpaceBeforeEquals),
			Flag(IrisScriptSettings.SpaceAfterEquals),
			Flag(IrisScriptSettings.SpaceBeforeComma),
			Flag(IrisScriptSettings.SpaceAfterComma),
			Flag(IrisScriptSettings.CollapseSpaces));

		var formatter = new IrisScriptDocumentFormatter(() => options);

		return string.Join(LineBreak, sample.Split(LineBreak).Select(formatter.FormatSingleLine));
	}
}
