using System.Collections.Specialized;
using System.Windows;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The contributor slot of <see cref="ThemeManager"/> (R9, slice A2): one function that every apply path calls after the palette is built and before
/// it is swapped in, so a key that it adds is part of the single replace of the theme.
/// </summary>
[TestClass]
public class ThemeContributorTests
{
    private const string Key = "ContributorProbeBrush";

    [TestMethod]
    public void TheContributor_RunsInEveryApplyPath_WithTheAppliedDefinition_AndItsKeyResolvesAfterEach()
    {
        DarkUiTestHost.Run(() =>
        {
            var seen = new List<ThemeDefinition>();

            try
            {
                ThemeManager.SetContributor((definition, dictionary) =>
                {
                    seen.Add(definition);
                    dictionary[Key] = new SolidColorBrush(definition.Colors["Color_Control_Background"]);
                });

                ThemeManager.Apply(Theme.Light);
                AssertProbe(ThemeDefinition.FromBuiltIn(Theme.Light));

                var resolved = ThemeResolver.Resolve("Probe", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color>());

                ThemeManager.Apply(resolved);
                AssertProbe(resolved);

                ThemeManager.Reapply();
                AssertProbe(resolved);

                ThemeManager.Apply(Theme.Dark);
                ThemeManager.Reapply();
                AssertProbe(ThemeManager.Current);

                Assert.AreEqual(5, seen.Count);
                Assert.AreEqual("Light", seen[0].Name);
                Assert.AreSame(resolved, seen[1]);
                Assert.AreSame(resolved, seen[2]);
                Assert.AreEqual("Dark", seen[3].Name);
                Assert.AreEqual("Dark", seen[4].Name);
            }
            finally
            {
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void EveryApplyPath_ReplacesTheMergedDictionaryExactlyOnce_WithAContributor()
    {
        DarkUiTestHost.Run(() =>
        {
            var merged = Application.Current.Resources.MergedDictionaries;
            var changes = new List<NotifyCollectionChangedAction>();

            void OnChanged(object? sender, NotifyCollectionChangedEventArgs e)
                => changes.Add(e.Action);

            var notifier = (INotifyCollectionChanged)merged;

            try
            {
                ThemeManager.SetContributor((_, dictionary) => dictionary[Key] = Brushes.Red);
                notifier.CollectionChanged += OnChanged;

                ThemeManager.Apply(Theme.Black);
                ThemeManager.Apply(ThemeResolver.Resolve("Probe", VsCodeThemeKind.Light, new Dictionary<string, Color>(), new Dictionary<string, Color>()));
                ThemeManager.Reapply();

                CollectionAssert.AreEqual(
                    new[] { NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Replace },
                    changes);
            }
            finally
            {
                notifier.CollectionChanged -= OnChanged;
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void SetContributorNull_RemovesIt()
    {
        DarkUiTestHost.Run(() =>
        {
            int calls = 0;

            try
            {
                ThemeManager.SetContributor((_, dictionary) =>
                {
                    calls++;
                    dictionary[Key] = Brushes.Red;
                });

                ThemeManager.Apply(Theme.Dark);

                Assert.AreEqual(1, calls);

                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Light);
                ThemeManager.Reapply();

                Assert.AreEqual(1, calls);
                Assert.IsNull(Application.Current.TryFindResource(Key), "The key of the removed contributor is still resolved.");
            }
            finally
            {
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void AContributorThatThrows_LeavesThePreviousThemeApplied()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeManager.Apply(Theme.Light);
                ThemeManager.SetContributor((_, _) => throw new InvalidOperationException("probe"));

                Assert.ThrowsException<InvalidOperationException>(() => ThemeManager.Apply(Theme.Black));

                Assert.AreEqual("Light", ThemeManager.Current.Name);
                Assert.AreEqual(Theme.Light, Defaults.CurrentTheme);
            }
            finally
            {
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private static void AssertProbe(ThemeDefinition expected)
    {
        var brush = Application.Current.TryFindResource(Key) as SolidColorBrush;

        Assert.IsNotNull(brush, "The contributed key does not resolve.");
        Assert.AreEqual(expected.Colors["Color_Control_Background"], brush.Color);
    }
}
