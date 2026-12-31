using TombLib.LevelData;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The movement profile that a level is judged by: the engine defaults can be used, a profile whose values do not fit together is reported with the values that
/// clash, and the games without crawling drop the crawl height of any profile.
/// </summary>
[TestClass]
public class MovementProfileTests
{
    [TestMethod]
    public void TheDefaultProfileHasNoProblem_AndAMeasuredGrabGapIsFine()
    {
        Assert.AreEqual(0, MovementProfile.Default.FindProblems().Count);
        Assert.AreEqual(0, (MovementProfile.Default with { GrabGap = 3.15f }).FindProblems().Count);
    }

    [TestMethod]
    [DataRow("climb", "climb height")]
    [DataRow("crawl", "crawl height")]
    [DataRow("gaps", "landing gap")]
    [DataRow("rises", "jump landing rise")]
    [DataRow("negative", "safe drop height")]
    [DataRow("step", "step height")]
    [DataRow("far", "grab gap")]
    [DataRow("nan", "landing gap")]
    [DataRow("rope", "rope gap")]
    [DataRow("pole", "pole gap")]
    public void AProfileWhoseValuesDoNotFit_IsReportedByTheValueThatClashes(string clash, string named)
    {
        MovementProfile profile = clash switch
        {
            "climb" => MovementProfile.Default with { StepHeight = 512, ClimbHeight = 256 },
            "crawl" => MovementProfile.Default with { CrawlHeight = 800, Headroom = 762 },
            "gaps" => MovementProfile.Default with { LandingGap = 3.5f, GrabGap = 3.0f },
            "rises" => MovementProfile.Default with { JumpLandingRise = 768, JumpGrabRise = 512 },
            "negative" => MovementProfile.Default with { SafeDropHeight = -1 },
            "step" => MovementProfile.Default with { StepHeight = 0 },
            "far" => MovementProfile.Default with { GrabGap = MovementProfile.MaxGap + 1.0f },
            "rope" => MovementProfile.Default with { RopeGap = -1.0f },
            "pole" => MovementProfile.Default with { PoleGap = MovementProfile.MaxGap + 1.0f },
            _ => MovementProfile.Default with { LandingGap = float.NaN }
        };

        IReadOnlyList<string> problems = profile.FindProblems();

        Assert.AreEqual(1, problems.Count, string.Join(Environment.NewLine, problems));
        StringAssert.Contains(problems[0], named);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false)]
    [DataRow(TRVersion.Game.TR2X, false)]
    [DataRow(TRVersion.Game.TR3, true)]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void AGameWithoutCrawlingDropsTheCrawlHeight_AndKeepsEveryOtherValueOfTheLevel(TRVersion.Game game, bool crawls)
    {
        MovementProfile level = MovementProfile.Default with { CrawlHeight = 512, GrabGap = 2.5f };
        MovementProfile used = level.ForGame(game);

        Assert.AreEqual(crawls, used.CanCrawl);
        Assert.AreEqual(crawls ? 512 : 0, used.CrawlHeight);
        Assert.AreEqual(2.5f, used.GrabGap, "The setting of the level is kept.");
        Assert.AreEqual(crawls ? used.CrawlHeight : used.Headroom, used.LeastHeight);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, null, false)]
    [DataRow(TRVersion.Game.TR2, true, false)]
    [DataRow(TRVersion.Game.TR1X, null, false)]
    [DataRow(TRVersion.Game.TR1X, true, true)]
    [DataRow(TRVersion.Game.TR3, null, true)]
    [DataRow(TRVersion.Game.TR3, false, false)]
    public void TheBuilderDecidesTheCrawling_WhereTheEngineHasIt(TRVersion.Game game, bool? choice, bool crawls)
    {
        var settings = new LevelSettings { GameVersion = game, LaraCanCrawl = choice };

        Assert.AreEqual(crawls, MovementProfile.Of(settings).CanCrawl);
        Assert.AreEqual(choice is null, MovementProfile.IsDefaultOf(settings));
        Assert.AreEqual(MovementProfile.Default, settings.MovementProfile, "The crawl height is kept for when Lara crawls again.");

        settings.MovementProfile = MovementProfile.Default with { CrawlHeight = 0 };

        Assert.IsFalse(MovementProfile.Of(settings).CanCrawl, "A crawl height of 0 means that Lara never crawls.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 0)]
    [DataRow(TRVersion.Game.TR2, 0)]
    [DataRow(TRVersion.Game.TR2X, 0)]
    [DataRow(TRVersion.Game.TR3, 1)]
    [DataRow(TRVersion.Game.TombEngine, 1)]
    public void ACrawlHeightAboveTheHeadroom_IsAProblemOnlyForAGameThatCrawls(TRVersion.Game game, int count)
    {
        MovementProfile level = MovementProfile.Default with { Headroom = 384 };

        IReadOnlyList<string> problems = level.ForGame(game).FindProblems();

        Assert.AreEqual(count, problems.Count, string.Join(Environment.NewLine, problems));

        if (count > 0)
            StringAssert.Contains(problems[0], "crawl height");
    }
}
