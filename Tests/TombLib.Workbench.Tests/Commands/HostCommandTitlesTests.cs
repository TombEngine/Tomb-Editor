using System.ComponentModel;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Commands;

namespace TombLib.Workbench.Tests.Commands;

[TestClass]
public class HostCommandTitlesTests
{
    [TestMethod]
    public void TheTitleIsTheContextTitleWhenThereIsOne_AndFollowsTheStateNotice()
    {
        using var host = new CommandHost(new CommandHostOptions { Dispatcher = InlineUiDispatcher.Instance });
        string? next = null;

        host.Register(
            "test",
            [
                CommandDescriptor.CreateWithoutResult("edit.undo", CommandKind.Action, (_, _) => Task.CompletedTask).WithTitle("Undo").WithContextTitle(() => next is null ? null : "Undo " + next),
                CommandDescriptor.CreateWithoutResult("file.open", CommandKind.Action, (_, _) => Task.CompletedTask).WithTitle("Open")
            ]);

        using var titles = new HostCommandTitles(host);
        int notices = 0;

        titles.PropertyChanged += (_, e) => notices += e.PropertyName == "Item[]" ? 1 : 0;

        Assert.AreEqual("Undo", titles["edit.undo"], "Without a context the plain title shows.");
        Assert.AreEqual("Open", titles["file.open"]);
        Assert.AreEqual("no.such", titles["no.such"], "An unknown command shows its id.");

        next = "Edit volume";
        host.RaiseCommandStateChanged("edit.undo");

        Assert.AreEqual(1, notices);
        Assert.AreEqual("Undo Edit volume", titles["edit.undo"]);
    }

    [TestMethod]
    public void TheTitlesAreReadAgainWhenTheLanguageChanges_AndNotAfterTheDispose()
    {
        using var host = new CommandHost(new CommandHostOptions { Dispatcher = InlineUiDispatcher.Instance });
        var language = new FakeLanguage();
        var titles = new HostCommandTitles(host, language);
        int notices = 0;

        titles.PropertyChanged += (_, e) => notices += e.PropertyName == "Item[]" ? 1 : 0;

        language.Raise();

        Assert.AreEqual(1, notices);

        titles.Dispose();
        language.Raise();
        host.RaiseCommandStateChanged();

        Assert.AreEqual(1, notices, "A disposed instance follows nothing.");
    }

    private sealed class FakeLanguage : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Raise()
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
