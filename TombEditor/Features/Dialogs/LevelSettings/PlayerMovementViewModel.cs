#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.WPF.Services.Abstract;
using LevelSettingsData = TombLib.LevelData.LevelSettings;

namespace TombEditor.Features.Dialogs.LevelSettings;

/// <summary>
/// The "Reachability limits" page of the level settings: the movement limits of Lara that the editor judges the level by
/// (<see cref="LevelSettingsData.MovementProfile"/>), as number rows, and whether she crawls (<see cref="LevelSettingsData.LaraCanCrawl"/>), with a reset to the defaults. It edits the settings that the window edits, so Apply and OK
/// store it with the other settings, as one undo step.
/// </summary>
public partial class PlayerMovementViewModel : ObservableObject
{
    private static readonly string[] s_values =
    [
        nameof(StepHeight), nameof(ClimbHeight), nameof(CanCrawl), nameof(CrawlHeight), nameof(Headroom), nameof(SwimHeight), nameof(SafeDropHeight), nameof(WaterExitHeight),
        nameof(LandingGap), nameof(GrabGap), nameof(JumpLandingRise), nameof(JumpGrabRise), nameof(RopeGap), nameof(PoleGap)
    ];

    private readonly LevelSettingsData _settings;
    private readonly ILocalizationService _text;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerMovementViewModel"/> class.
    /// </summary>
    /// <param name="settings">The settings that the window edits.</param>
    /// <param name="text">The texts of the level settings window.</param>
    public PlayerMovementViewModel(LevelSettingsData settings, ILocalizationService text)
    {
        _settings = settings;
        _text = text;
    }

    /// <summary>Gets the highest value of a height row, in world units.</summary>
    public static double MaxHeight
        => MovementProfile.MaxHeight;

    /// <summary>Gets the longest value of a gap row, in sectors.</summary>
    public static double MaxGap
        => MovementProfile.MaxGap;

    /// <summary>Gets or sets the highest step that Lara walks, in world units.</summary>
    public double StepHeight
    {
        get => Profile.StepHeight;
        set => Change(Profile with { StepHeight = Units(value) });
    }

    /// <summary>Gets or sets the highest ledge that Lara climbs, in world units.</summary>
    public double ClimbHeight
    {
        get => Profile.ClimbHeight;
        set => Change(Profile with { ClimbHeight = Units(value) });
    }

    /// <summary>Gets or sets the least room that Lara crawls through, in world units; 0 for no crawling.</summary>
    public double CrawlHeight
    {
        get => Profile.CrawlHeight;
        set => Change(Profile with { CrawlHeight = Units(value) });
    }

    /// <summary>Gets or sets the least room that Lara stands in, in world units.</summary>
    public double Headroom
    {
        get => Profile.Headroom;
        set => Change(Profile with { Headroom = Units(value) });
    }

    /// <summary>Gets or sets the least room in water that Lara swims through, in world units.</summary>
    public double SwimHeight
    {
        get => Profile.SwimHeight;
        set => Change(Profile with { SwimHeight = Units(value) });
    }

    /// <summary>Gets or sets the longest fall that does not hurt Lara, in world units.</summary>
    public double SafeDropHeight
    {
        get => Profile.SafeDropHeight;
        set => Change(Profile with { SafeDropHeight = Units(value) });
    }

    /// <summary>Gets or sets the highest floor above the water that Lara climbs out onto, in world units.</summary>
    public double WaterExitHeight
    {
        get => Profile.WaterExitHeight;
        set => Change(Profile with { WaterExitHeight = Units(value) });
    }

    /// <summary>Gets or sets the longest gap that a running jump lands across, in sectors.</summary>
    public double LandingGap
    {
        get => Profile.LandingGap;
        set => Change(Profile with { LandingGap = (float)value });
    }

    /// <summary>Gets or sets the longest gap that a running jump clears with a grab, in sectors.</summary>
    public double GrabGap
    {
        get => Profile.GrabGap;
        set => Change(Profile with { GrabGap = (float)value });
    }

    /// <summary>Gets or sets how much higher a floor may be for a running jump to land on it, in world units.</summary>
    public double JumpLandingRise
    {
        get => Profile.JumpLandingRise;
        set => Change(Profile with { JumpLandingRise = Units(value) });
    }

    /// <summary>Gets or sets how much higher an edge may be for a running jump to grab it, in world units.</summary>
    public double JumpGrabRise
    {
        get => Profile.JumpGrabRise;
        set => Change(Profile with { JumpGrabRise = Units(value) });
    }

    /// <summary>Gets or sets how far from a rope an edge may be for Lara to swing there, in sectors.</summary>
    public double RopeGap
    {
        get => Profile.RopeGap;
        set => Change(Profile with { RopeGap = (float)value });
    }

    /// <summary>Gets or sets how far from a pole an edge may be for Lara to jump there, in sectors.</summary>
    public double PoleGap
    {
        get => Profile.PoleGap;
        set => Change(Profile with { PoleGap = (float)value });
    }

    /// <summary>Gets whether the engine has ropes and poles, so that their rows are shown.</summary>
    public bool HasRopesAndPoles
        => _settings.Engine.Lara.HasRopesAndPoles;

    /// <summary>
    /// Gets how high Lara jumps and which ceilings she hits, as her animations give it (<see cref="LaraJump"/>): numbers to read, not settings.
    /// </summary>
    public string JumpHeights
    {
        get
        {
            LaraJump up = LaraJump.Up;
            LaraJump forward = LaraJump.Running;

            return _text.Format("JumpHeights", Clicks(up.Rise), (up.Rise + LaraJump.ReachHeightUp) / Level.FullClickHeight, Clicks(up.ClearCeiling), Clicks(forward.Rise), Clicks(forward.ClearCeiling));
        }
    }

    /// <summary>Gets whether the engine lets Lara crawl, so that the builder can decide it for the level.</summary>
    public bool HasCrawling
        => _settings.Engine.Lara.CanCrawl;

    /// <summary>
    /// Gets or sets whether the level is judged with Lara crawling; the crawl row is off without it. A crawl height of 0 means that she never crawls, so switching it on puts the default
    /// height in its place.
    /// </summary>
    public bool CanCrawl
    {
        get => MovementProfile.Of(_settings).CanCrawl;
        set
        {
            if (!HasCrawling || value == CanCrawl)
                return;

            MovementProfile profile = value && !Profile.CanCrawl ? Profile with { CrawlHeight = MovementProfile.Default.CrawlHeight } : Profile;

            Change(profile, _settings.Engine.Lara.ChoiceOf(value));
        }
    }

    /// <summary>Gets whether the values do not fit together, which <see cref="Problems"/> explains.</summary>
    public bool HasProblems
        => FindProblems().Count > 0;

    /// <summary>Gets what keeps the values from fitting together, or an empty text.</summary>
    public string Problems
    {
        get
        {
            IReadOnlyList<string> problems = FindProblems();

            return problems.Count == 0 ? string.Empty : _text.Format("MovementProblems", string.Join(" ", problems));
        }
    }

    /// <summary>Gets whether the values are the defaults, when the reset has nothing to do.</summary>
    public bool IsDefault
        => MovementProfile.IsDefaultOf(_settings);

    private MovementProfile Profile
        => _settings.MovementProfile;

    /// <summary>Tells the rows that the game version changed, which turns the crawl row on or off and the crawl height into a problem or not.</summary>
    public void NotifyGameVersionChanged()
    {
        OnPropertyChanged(nameof(HasCrawling));
        OnPropertyChanged(nameof(HasRopesAndPoles));
        OnPropertyChanged(nameof(CanCrawl));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(Problems));
    }

    // The values as the engine uses them: a level that is judged without crawling ignores the crawl height, so it is no problem there.
    private IReadOnlyList<string> FindProblems()
        => MovementProfile.Of(_settings).FindProblems();

    [RelayCommand]
    private void Reset()
        => Change(MovementProfile.Default, null);

    private static int Units(double value)
        => (int)Math.Round(value);

    private static string Clicks(int units)
        => (units / (double)Level.FullClickHeight).ToString("0.0");

    // Every row is told, so the reset and a value that the number box rounded both show what the settings hold.
    private void Change(MovementProfile profile)
        => Change(profile, _settings.LaraCanCrawl);

    private void Change(MovementProfile profile, bool? crawls)
    {
        if (profile == Profile && crawls == _settings.LaraCanCrawl)
            return;

        _settings.MovementProfile = profile;
        _settings.LaraCanCrawl = crawls;

        foreach (string name in s_values)
            OnPropertyChanged(name);

        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(Problems));
        OnPropertyChanged(nameof(IsDefault));
    }
}
