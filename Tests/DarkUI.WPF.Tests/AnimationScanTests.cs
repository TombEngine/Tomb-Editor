using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The UI must not feel different after the modernization (plan, section 3.10): no new storyboard, animation, visual transition or popup
/// animation, and no color fade. State changes are instant trigger setters. The scan counts every animation construct in the XAML and
/// the C# of the product against the allow-list of the plan, so an existing animation stays exactly as it is and a new one fails.
/// </summary>
[TestClass]
public class AnimationScanTests
{
    // Every construct that starts, describes or times an animation: the animation and key frame classes of WPF by their type names, the storyboard
    // and the state manager, the easing functions, and the calls that start an animation. The domain word "animation" of WadTool (the animations of a
    // level object) and the key frames of the flyby timeline are not matched. A match is counted once per occurrence, in code without comments.
    private static readonly Regex s_construct = new(
        @"\b(?:Storyboard|BeginStoryboard|VisualTransition|VisualStateManager|ApplyAnimationClock|BeginAnimation|AnimationTimeline|EasingFunction|"
        + @"(?:Double|Color|Thickness|Point|Object|Int32|Single|Boolean|String|Rect|Size|Vector|Byte|Decimal|Matrix|Int16|Int64|Char|Rotation3D|Quaternion|Vector3D|Point3D)Animation(?:UsingKeyFrames|UsingPath)?|"
        + @"(?:Discrete|Linear|Spline|Easing)(?:Double|Color|Thickness|Point|Object|Int32|Single|Boolean|String|Rect|Size|Vector|Byte|Decimal|Matrix|Int16|Int64|Char)KeyFrame|"
        + @"(?:Quadratic|Cubic|Exponential|Elastic|Bounce|Back|Circle|Power|Sine|Quartic|Quintic)Ease)\b",
        RegexOptions.Compiled);

    private static readonly Regex s_popupAnimation = new(@"\bPopupAnimation\b(?<rest>[^<>\r\n]{0,24})", RegexOptions.Compiled);

    /// <summary>
    /// The animations that exist today, from section 3.10 of the plan: path and the number of animation constructs in that file (every opening
    /// and closing tag and every property path counts). A change of
    /// the number fails, so an animation can neither be added to an allowed file nor removed without the plan and this list.
    /// </summary>
    private static readonly Dictionary<string, (int Constructs, string What)> Allowed = new(StringComparer.Ordinal)
    {
        ["DarkUI/DarkUI.WPF/Styles/ProgressBar.xaml"] = (36, "1: the indeterminate progress bar, a scale and origin key-frame storyboard repeated forever (two templates)"),
        ["TombEditor/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml.cs"] = (15, "2: the tile chosen for placement scales to 1.08 and fades to 0.4 over 0.25 s; RestoreLastAnimation clears it"),
        ["TombIDE/TombIDE.Wpf/Views/SidebarView.xaml"] = (11, "7: the Script tile pulses once (an accent overlay fades in and out over 1.2 s) when the studio has new content, as the tab of the WinForms TombIDE faded (round 4, F58, decision 93); skipped when Windows has client area animation off")
    };

    /// <summary>
    /// Popups that keep a <c>PopupAnimation</c> other than <c>None</c>, as they are: <c>path</c> with the number of places. WPF animates a
    /// popup only when <c>AllowsTransparency</c> is true, and both of these popups say false, so the slide is dormant (plan, section 3.10, 4).
    /// </summary>
    private static readonly Dictionary<string, int> AllowedPopupAnimations = new(StringComparer.Ordinal)
    {
        ["DarkUI/DarkUI.WPF/Styles/ComboBox.xaml"] = 1,
        ["DarkUI/DarkUI.WPF/Styles/SearchableComboBox.xaml"] = 1
    };

    [TestMethod]
    public void EveryAnimationConstruct_IsOnTheAllowList_WithTheSameCount()
    {
        var found = new SortedDictionary<string, int>(StringComparer.Ordinal);

        foreach (SourceFile file in AnimationSources())
        {
            int count = s_construct.Matches(file.Code).Count;

            if (count > 0)
                found[file.RelativePath] = count;
        }

        var problems = new List<string>();

        foreach ((string path, int count) in found)
        {
            if (!Allowed.TryGetValue(path, out (int Constructs, string What) allowed))
                problems.Add($"{path} has {count} animation construct(s). The UI gets no new animation, fade or transition (plan, section 3.10): use trigger setters.");
            else if (allowed.Constructs != count)
                problems.Add($"{path} has {count} animation construct(s) and the allow-list says {allowed.Constructs} ({allowed.What}).");
        }

        foreach (string path in Allowed.Keys.Where(path => !found.ContainsKey(path)))
            problems.Add($"{path} is on the allow-list but has no animation any more: remove it from Allowed, and from section 3.10 of the plan.");

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void NoPopup_AnimatesUnlessItsAnimationIsOnTheAllowList_AndATransparentPopupSetsNone()
    {
        var found = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var problems = new List<string>();

        foreach (SourceFile file in AnimationSources())
        {
            foreach (Match match in s_popupAnimation.Matches(file.Code))
            {
                // A value of None is the way to switch the animation off: the menus set it while they suspend popup animation.
                if (match.Groups["rest"].Value.Contains("None", StringComparison.Ordinal))
                    continue;

                found[file.RelativePath] = found.GetValueOrDefault(file.RelativePath) + 1;
            }

            if (file.IsXaml)
                CheckTransparentPopups(file, problems);
        }

        foreach ((string path, int count) in found)
        {
            if (!AllowedPopupAnimations.TryGetValue(path, out int allowed))
                problems.Add($"{path} sets a PopupAnimation other than None in {count} place(s). Popups do not animate (plan, section 3.10).");
            else if (allowed != count)
                problems.Add($"{path} sets a PopupAnimation other than None in {count} place(s) and the allow-list says {allowed}.");
        }

        foreach (string path in AllowedPopupAnimations.Keys.Where(path => !found.ContainsKey(path)))
            problems.Add($"{path} is on the popup allow-list but sets no PopupAnimation any more: remove it from AllowedPopupAnimations.");

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void TheScan_ReadsTheFoldersOfThePlan_AndSeesTheAnimationsThatExist()
    {
        string[] roots = [.. AnimationSources().Select(static file => file.RelativePath.Split('/')[0]).Distinct(StringComparer.Ordinal)];

        foreach (string root in new[] { "DarkUI", "TombLib", "TombIDE", "TombEditor", "WadTool", "SoundTool" })
            Assert.IsTrue(roots.Contains(root), $"The scan does not read {root}.");

        Assert.IsTrue(AnimationSources().Any(file => file.RelativePath == "DarkUI/DarkUI.WPF/Styles/ProgressBar.xaml" && s_construct.IsMatch(file.Code)), "The scan does not see the progress bar animation.");
        Assert.IsTrue(AnimationSources().Any(file => file.RelativePath == "TombEditor/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml.cs" && s_construct.IsMatch(file.Code)), "The scan does not see the placement animation.");
    }

    // A popup that is transparent would animate: WPF plays PopupAnimation only when AllowsTransparency is true. So a popup that turns transparency
    // on must set the animation to None in the same element, or the dormant slide of the combo boxes would wake up.
    private static void CheckTransparentPopups(SourceFile file, List<string> problems)
    {
        XElement root = XDocument.Parse(file.Code, LoadOptions.SetLineInfo).Root ?? throw new InvalidDataException($"{file.RelativePath} has no root element.");

        foreach (XElement popup in root.DescendantsAndSelf().Where(static element => element.Name.LocalName == "Popup"))
        {
            bool transparent = string.Equals(popup.Attribute("AllowsTransparency")?.Value, "True", StringComparison.OrdinalIgnoreCase);
            string animation = popup.Attribute("PopupAnimation")?.Value ?? "None";

            if (transparent && !string.Equals(animation, "None", StringComparison.Ordinal))
                problems.Add($"{file.RelativePath}:{((System.Xml.IXmlLineInfo)popup).LineNumber}: a transparent Popup has PopupAnimation {animation}. Set PopupAnimation=\"None\" in the same element.");
        }
    }

    // The folders of the plan: DarkUI.WPF, the Workbench and TombLib.WPF, the studio, Tomb Editor, WadTool and SoundTool. The WinForms DarkUI has no
    // XAML, and the tools of the repository draw no UI.
    private static IEnumerable<SourceFile> AnimationSources()
        => SourceScanner.FilesBelow("DarkUI/DarkUI.WPF", "TombLib", "TombIDE", "TombEditor", "WadTool", "SoundTool");
}
