using Nickelony.CodeKit.ColorThemes;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The two kinds of command of an IrisScript file in every theme that the application ships (owner item F100): a command of the classic TR4
/// script (OLD, the token <c>classicCommand</c>) and a command that TRNG added (NEW, <c>ngCommand</c>) have colors that tell them apart at a glance.
/// A theme that is written for VS Code carries no rule for IrisScript, so the pair of scopes that the two kinds take must come out different
/// through the ordinary rules of a theme: <c>support.function</c> for OLD and <c>entity.other.attribute-name</c> for NEW.
/// </summary>
[TestClass]
public class ScriptCommandKindColorTests
{
	private const string OldScope = "support.function.command.irisscript";
	private const string NewScope = "entity.other.attribute-name.command.irisscript";

	private static readonly IScriptLanguage s_language = new IrisScriptLanguage();

	public static IEnumerable<object[]> ShippedThemes
		=> ThemeProbe.ShippedThemes.Select(static theme => new object[] { theme.Id });

	// The themes that were written for VS Code and carry no rule of IrisScript: what they color is what an imported theme gets.
	public static IEnumerable<object[]> PlainVsCodeThemes
		=> ThemeProbe.ShippedThemes.Where(static theme => !IsOwnTheme(theme)).Select(static theme => new object[] { theme.Id });

	[TestMethod]
	public void TheColorDifference_IsZeroForTheSameColorAndAboutAHundredForBlackAndWhite()
	{
		Assert.AreEqual(0.0, ColorDifference.Between("#336699", "#336699"), 0.0001);
		Assert.AreEqual(100.0, ColorDifference.Between("#000000", "#FFFFFF"), 0.5);
		Assert.AreEqual(ColorDifference.Between("#DCDCAA", "#9CDCFE"), ColorDifference.Between("#9CDCFE", "#DCDCAA"), 0.0001);
		Assert.IsTrue(ColorDifference.Between("#66CDAA", "#00FF7F") > 5.0, "the two greens of the old VS15 scheme are apart");
		Assert.IsTrue(ColorDifference.Between("#000000", "#050505") < 2.0, "two blacks are not apart");
	}

	[DataTestMethod]
	[DynamicData(nameof(ShippedThemes))]
	public void EveryShippedTheme_ColorsANewCommandApartFromAnOldCommand(string id)
	{
		ThemeProbe.ShippedTheme shipped = Find(id);
		string oldColor = Effective(shipped.Theme, "classicCommand");
		string newColor = Effective(shipped.Theme, "ngCommand");
		double difference = ColorDifference.Between(oldColor, newColor);

		Assert.IsTrue(
			difference >= ColorDifference.Visible,
			$"{shipped.Name}: an old command is {oldColor} and a new one is {newColor}, a difference of {difference:0.0} (at least {ColorDifference.Visible:0} is needed).");
	}

	[DataTestMethod]
	[DynamicData(nameof(PlainVsCodeThemes))]
	public void ATheme_WithNoRuleOfIrisScript_StylesBothScopesThroughItsOrdinaryRules(string id)
	{
		ThemeProbe.ShippedTheme shipped = Find(id);
		string root = s_language.Assets.GrammarScopeName.Required();
		ThemeProbe.Look oldLook = ThemeProbe.Scopes(shipped.Theme, [root, OldScope]);
		ThemeProbe.Look newLook = ThemeProbe.Scopes(shipped.Theme, [root, NewScope]);

		Assert.IsNotNull(oldLook.Color, $"{shipped.Name}: no rule styles the scope of an old command.");
		Assert.IsNotNull(newLook.Color, $"{shipped.Name}: no rule styles the scope of a new command.");

		double difference = ColorDifference.Between(oldLook.Color.Required(), newLook.Color.Required());

		Assert.IsTrue(difference >= ColorDifference.Visible, $"{shipped.Name}: {oldLook.Color} and {newLook.Color} differ by {difference:0.0}.");
	}

	// What the editor paints: the style of the semantic token when the theme gives one, the color of the grammar (the scope of a command) when not.
	private static string Effective(ColorTheme theme, string tokenType)
		=> ThemeProbe.Semantic(s_language, theme, tokenType).Color
			?? ThemeProbe.Scopes(theme, [s_language.Assets.GrammarScopeName.Required(), OldScope]).Color
			?? ThemeProbe.GetForeground(theme);

	private static bool IsOwnTheme(ThemeProbe.ShippedTheme theme)
		=> theme.Id.StartsWith("darkui.", StringComparison.Ordinal) || theme.Id.StartsWith("tombide.", StringComparison.Ordinal);

	private static ThemeProbe.ShippedTheme Find(string id)
		=> ThemeProbe.ShippedThemes.Single(theme => theme.Id == id);
}
