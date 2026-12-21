#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using TestSupport;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.Options;

namespace WadTool.Tests;

[TestClass]
[DoNotParallelize]
public class OptionsLocalizationTests
{
    [TestMethod]
    public void EnglishOptionsSchemaResolvesAllVisibleLabels()
    {
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));
        StaUiThread.Run(() =>
        {
            using var workspace = new TestWorkspace();
            var tool = new WadToolClass(new Configuration(), workspace.Workspace);
            using var themes = ThemingTestHost.Create();
            var localization = new LocalizationService();
            var viewModel = new OptionsWindowViewModel(tool, localizationService: localization, themes: themes);

            Assert.AreEqual("Options", localization["Title"]);
            Assert.AreEqual("Search:", localization["Search"]);
            Assert.AreEqual("Set page to default", localization["ResetPageToDefaults"]);
            string[] expectedTabs = ["General", "Gizmo", "File types"];
            string[] actualTabs = [.. viewModel.Tabs.Select(tab => tab.Header)];
            CollectionAssert.AreEqual(expectedTabs, actualTabs);

            var groups = viewModel.Tabs.SelectMany(tab => tab.Groups);
            var labels = groups.Select(group => group.Header).Concat(groups.SelectMany(group => group.Items).Select(item => item.Label));
            foreach (var label in labels)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(label));
                Assert.IsFalse(label.Contains('_'), $"An Options label uses an untranslated resource key: {label}");
            }

            viewModel.OnClosed();
        });
    }
}
