using TombIDE.Core.Game;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// A change of the splash settings keeps what it does not give, and refuses a value that the controls of the Game page would not set instead of bringing it into range.
/// </summary>
[TestClass]
public class SplashSettingsChangeTests
{
	private static readonly SplashColor s_red = new(255, 0, 0);

	[TestMethod]
	public void TheValuesThatAreGivenChange_AndTheOthersStay()
	{
		SplashSettings before = SplashSettings.Default;
		SplashSettings after = new SplashSettingsChange(
			WindowAccent: SplashAccent.None,
			TopBar: new SplashBarChange(Flow: SplashGradientFlow.LeftToRight, EndAlpha: 0),
			FontColor: s_red,
			DisplayTimeMilliseconds: 2500).ApplyTo(before);

		Assert.AreEqual(SplashAccent.None, after.WindowAccent);
		Assert.AreEqual(before.TopBar with { Flow = SplashGradientFlow.LeftToRight, EndAlpha = 0 }, after.TopBar);
		Assert.AreEqual(before.BottomBar, after.BottomBar, "A bar that the change does not name stays.");
		Assert.AreEqual(s_red, after.FontColor);
		Assert.AreEqual(2500, after.DisplayTimeMilliseconds);
		Assert.AreEqual(before, new SplashSettingsChange().ApplyTo(before), "An empty change changes nothing.");
	}

	[TestMethod]
	public void OnlyAChangeOfABarValueChangesTheBars()
	{
		Assert.IsFalse(new SplashSettingsChange(FontColor: s_red).ChangesBars);
		Assert.IsFalse(new SplashSettingsChange(TopBar: new SplashBarChange()).ChangesBars, "A bar without values changes nothing.");
		Assert.IsTrue(new SplashSettingsChange(BottomBar: new SplashBarChange(StartAlpha: 5)).ChangesBars);
	}

	[TestMethod]
	public void AValueOutsideTheRangeOfItsControlIsRefused()
	{
		SplashSettings settings = SplashSettings.Default;

		_ = Assert.ThrowsException<ArgumentException>(() => new SplashSettingsChange(DisplayTimeMilliseconds: SplashSettings.MinDisplayTime - 1).ApplyTo(settings));
		_ = Assert.ThrowsException<ArgumentException>(() => new SplashSettingsChange(DisplayTimeMilliseconds: SplashSettings.MaxDisplayTime + 1).ApplyTo(settings));
		_ = Assert.ThrowsException<ArgumentException>(() => new SplashSettingsChange(TopBar: new SplashBarChange(StartAlpha: 256)).ApplyTo(settings));
		_ = Assert.ThrowsException<ArgumentException>(() => new SplashSettingsChange(BottomBar: new SplashBarChange(EndAlpha: -1)).ApplyTo(settings));
		_ = Assert.ThrowsException<ArgumentException>(() => new SplashSettingsChange(TopBar: new SplashBarChange(Flow: (SplashGradientFlow)42)).ApplyTo(settings));

		Assert.AreEqual(SplashSettings.MaxDisplayTime, new SplashSettingsChange(DisplayTimeMilliseconds: SplashSettings.MaxDisplayTime).ApplyTo(settings).DisplayTimeMilliseconds, "The ends of a range are in it.");
	}

	[TestMethod]
	public void AnAccentIsOneThatThePageOffersOrTheOneThatTheFileHas()
	{
		SplashSettings blur = SplashSettings.Default with { WindowAccent = SplashAccent.AcrylicBlur };
		SplashSettings gradient = SplashSettings.Default with { WindowAccent = SplashAccent.Gradient };

		_ = Assert.ThrowsException<ArgumentException>(() => new SplashSettingsChange(WindowAccent: SplashAccent.Gradient).ApplyTo(blur), "The page does not offer the gradient.");

		Assert.AreEqual(SplashAccent.Gradient, new SplashSettingsChange(WindowAccent: SplashAccent.Gradient).ApplyTo(gradient).WindowAccent, "The page keeps the accent of the file in its list.");
		Assert.AreEqual(SplashAccent.None, new SplashSettingsChange(WindowAccent: SplashAccent.None).ApplyTo(gradient).WindowAccent);
		CollectionAssert.AreEqual(new[] { SplashAccent.None, SplashAccent.AcrylicBlur, SplashAccent.Gradient }, SplashSettingsChange.AllowedAccents(SplashAccent.Gradient).ToArray());
	}
}
