using DarkUI.WPF;
using Moq;
using System.ComponentModel;
using TombLib.Updates;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Tests.ViewModels;

[TestClass]
public class FileTypesViewModelTests
{
    private FakeService _service = null!;
    private FileTypesViewModel _model = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        var localization = new Mock<ILocalizationService>();

        _ = localization.Setup(x => x.WithKeysFor(It.IsAny<INotifyPropertyChanged>())).Returns(localization.Object);
        _ = localization.Setup(x => x[It.IsAny<string>()]).Returns<string>(key => key);
        _ = localization.Setup(x => x.Format(It.IsAny<string>(), It.IsAny<object[]>())).Returns<string, object[]>((key, args) => key + ":" + string.Join(",", args));

        _service = new FakeService();
        _model = new FileTypesViewModel(_service, localization.Object);
    }

    [TestMethod]
    public void TheProgramsAreNotReadUntilThePageIsShown()
    {
        Assert.AreEqual(0, _service.Reads);
        Assert.AreEqual(0, _model.Items.Count);

        _model.Refresh();

        Assert.AreEqual(1, _service.Reads);
        Assert.AreEqual(5, _model.Items.Count);
    }

    [TestMethod]
    public void OnlyTheTypesThatThisCopyDoesNotOpen_AreTickedAtFirst()
    {
        _service.Statuses[".prj2"] = (ThisCopy: true, Available: true);
        _service.Statuses[".trproj"] = (ThisCopy: false, Available: false);

        _model.Refresh();

        var ticked = _model.Items.Where(item => item.IsSelected).Select(item => item.Extension).ToArray();

        CollectionAssert.AreEqual(new[] { ".prj", ".wad2", ".wad" }, ticked);
    }

    [TestMethod]
    public void ATypeWhoseProgramIsMissing_IsDisabledAndTheTooltipSaysWhy()
    {
        _service.Statuses[".trproj"] = (ThisCopy: false, Available: false);

        _model.Refresh();

        var missing = _model.Items.Single(item => item.Extension == ".trproj");
        var present = _model.Items.Single(item => item.Extension == ".wad2");

        Assert.IsFalse(missing.IsAvailable);
        StringAssert.StartsWith(missing.ToolTipText, "NotInThisCopy");
        Assert.AreEqual(present.TypeName, present.ToolTipText);
    }

    [TestMethod]
    public void UsingThisCopy_RegistersTheTickedTypesAndShowsTheNewState()
    {
        _model.Refresh();
        _model.Items.Single(item => item.Extension == ".wad2").IsSelected = false;

        _model.UseThisCopyCommand.Execute(null);

        CollectionAssert.AreEquivalent(new[] { ".prj2", ".prj", ".wad", ".trproj" }, _service.Registered.ToArray());
        Assert.IsTrue(_model.Items.Single(item => item.Extension == ".prj2").IsThisCopy);
        Assert.IsFalse(_model.Items.Single(item => item.Extension == ".wad2").IsThisCopy);
        Assert.IsTrue(_model.HasResult);
        Assert.AreEqual(StatusSeverity.Success, _model.ResultSeverity);
    }

    [TestMethod]
    public void UsingThisCopy_IsOfferedOnlyWhileATypeIsTicked()
    {
        _model.Refresh();

        Assert.IsTrue(_model.UseThisCopyCommand.CanExecute(null));

        foreach (var item in _model.Items)
            item.IsSelected = false;

        Assert.IsFalse(_model.UseThisCopyCommand.CanExecute(null));
    }

    [TestMethod]
    public void ARefusedType_IsReportedAsAWarningAndStaysTicked()
    {
        _service.Refused.Add(".wad2");
        _model.Refresh();

        _model.UseThisCopyCommand.Execute(null);

        Assert.AreEqual(StatusSeverity.Warning, _model.ResultSeverity);
        Assert.IsTrue(_model.ResultMessage.Contains("Failed:.wad2,no luck", StringComparison.Ordinal), _model.ResultMessage);
        Assert.IsTrue(_model.Items.Single(item => item.Extension == ".wad2").IsSelected);
    }

    [TestMethod]
    public void RefreshingAgain_ClearsTheMessageOfTheLastAction()
    {
        _model.Refresh();
        _model.UseThisCopyCommand.Execute(null);

        _model.Refresh();

        Assert.IsFalse(_model.HasResult);
    }

    // The five types, each opened by another program unless the test says otherwise; a type that is registered becomes this copy's.
    private sealed class FakeService : IFileTypesService
    {
        public Dictionary<string, (bool ThisCopy, bool Available)> Statuses { get; } = new()
        {
            [".prj2"] = (false, true),
            [".prj"] = (false, true),
            [".wad2"] = (false, true),
            [".wad"] = (false, true),
            [".trproj"] = (false, true)
        };

        public HashSet<string> Refused { get; } = [];

        public List<string> Registered { get; } = [];

        public int Reads { get; private set; }

        public IReadOnlyList<SuiteFileTypeStatus> GetStatuses()
        {
            Reads++;

            return
            [
                .. SuiteShellIntegration.FileTypes.Select(type => new SuiteFileTypeStatus(
                    type.Extension,
                    type.Description,
                    type.App,
                    Statuses[type.Extension].ThisCopy ? @"C:\this\" + type.App.ExecutableName : @"C:\other\" + type.App.ExecutableName,
                    Statuses[type.Extension].ThisCopy,
                    Statuses[type.Extension].Available))
            ];
        }

        public IReadOnlyList<SuiteFileTypeOutcome> Register(IEnumerable<string> extensions)
        {
            var outcomes = new List<SuiteFileTypeOutcome>();

            foreach (string extension in extensions)
            {
                if (Refused.Contains(extension))
                {
                    outcomes.Add(new SuiteFileTypeOutcome(extension, SuiteFileTypeResult.Failed, "no luck"));

                    continue;
                }

                Registered.Add(extension);
                Statuses[extension] = (true, true);
                outcomes.Add(new SuiteFileTypeOutcome(extension, SuiteFileTypeResult.Registered));
            }

            return outcomes;
        }
    }
}
