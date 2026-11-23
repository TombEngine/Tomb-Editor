namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The short scripts that the previews of the Options window show, one for each language (plan phase 8): they hold a comment, a header, a name, a number and a string, so a
/// colour theme and the settings of the editor show on every kind of token.
/// </summary>
internal static class PreviewSamples
{
	/// <summary>
	/// Gets the sample of a language.
	/// </summary>
	/// <param name="languageId">The id of the language, for example <c>lua</c>.</param>
	/// <returns>The text of the sample, or a neutral text for a language that has none.</returns>
	public static string For(string languageId)
		=> languageId.ToLowerInvariant() switch
		{
			"classicscript" => "; The first level\r\n[Level]\r\nName= The Temple of Karnak\r\nLevel= DATA\\KARNAK, 105\r\nLegend= Welcome, Lara\r\nLoadCamera= $0001, 12345, 2048, 5, 1, 0, 0\r\nFlags= FLAG_FOG | FLAG_RAIN\r\n",
			"gameflow" => "; The first level\r\nTITLE:\r\n  FILE: DATA\\TITLE\r\n  LEVEL: Caves, DATA\\CAVES, 2\r\n  LOAD_PIC: \"PIX\\CAVES.BMP\"\r\n",
			"lua" => "-- The first level\r\nlocal function OnStart()\r\n\tlocal health = 1000\r\n\tTEN.Util.PrintLog(\"Welcome, Lara\", TEN.Util.LogLevel.INFO)\r\nend\r\n\r\nLevelFuncs.OnStart = OnStart\r\n",
			"trx" => "{\r\n\t// The first level\r\n\t\"levels\": [\r\n\t\t{\r\n\t\t\t\"path\": \"data/level1.phd\",\r\n\t\t\t\"music_track\": 57,\r\n\t\t\t\"sequence\": [{\"type\": \"loop_game\"}]\r\n\t\t}\r\n\t]\r\n}\r\n",
			_ => "A short text\r\nfor the preview.\r\n"
		};
}
