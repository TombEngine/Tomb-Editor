namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// Several edits of an extension that are one step outside of a command (<see cref="ExtensionRuns.RunGroupAsync"/>).
/// </summary>
[TestClass]
public sealed class ExtensionGroupTests
{
    private readonly ExtensionRuns _runs = new();
    private readonly object _file = new();

    [TestMethod]
    public async Task TheWork_IsInOneRunThroughEveryAwait_AndNothingElseIs()
    {
        var goOn = new TaskCompletionSource();
        ExtensionRun? before = null;
        ExtensionRun? after = null;

        Task group = _runs.RunGroupAsync("Paint", "test.a", _file, async () =>
        {
            before = _runs.Current;
            await goOn.Task;
            await Task.Run(() => after = _runs.Current);
        });

        Assert.IsNull(_runs.Current, "What the user does meanwhile.");
        goOn.SetResult();
        await group;
        Assert.AreEqual(("Paint", "test.a", true, false), (before!.Title, before.ExtensionId, before.IsGroup, before.IsReadOnly));
        Assert.AreSame(before, after);
    }

    [TestMethod]
    public async Task WorkThatThrows_EndsTheGroup_AndSoDoesWorkThatLeavesSomethingBehind()
    {
        var goOn = new TaskCompletionSource();
        Task<ExtensionRun?>? left = null;

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => _runs.RunGroupAsync("Paint", "test.a", _file, () =>
        {
            left = ReadLaterAsync();
            throw new InvalidOperationException();
        }));

        goOn.SetResult();
        Assert.IsNull(await left!);

        async Task<ExtensionRun?> ReadLaterAsync()
        {
            await goOn.Task;

            return _runs.Current;
        }
    }

    [TestMethod]
    public async Task InsideOfACommand_TheWorkBelongsToTheCommand()
    {
        using ExtensionRun command = _runs.BeginCommand("Build");
        ExtensionRun? inside = null;

        await _runs.RunGroupAsync("Paint", "test.a", _file, () =>
        {
            inside = _runs.Current;

            return Task.CompletedTask;
        });

        Assert.AreSame(command, inside);
        Assert.AreSame(command, _runs.Current);
        Assert.IsTrue(command.CanChange(new object()));
    }

    [TestMethod]
    public Task AGroup_ChangesOnlyTheFileThatWasOpenWhenItBegan()
        => _runs.RunGroupAsync("Paint", "test.a", _file, () =>
        {
            Assert.IsTrue(_runs.Current!.CanChange(_file));
            Assert.IsFalse(_runs.Current.CanChange(new object()));

            return Task.CompletedTask;
        });

    [TestMethod]
    public Task AGroupThatBeganWithoutAFile_ChangesNone()
        => _runs.RunGroupAsync("Paint", "test.a", null, () =>
        {
            Assert.IsFalse(_runs.Current!.CanChange(new object()));

            return Task.CompletedTask;
        });

    [TestMethod]
    public async Task AGroupNeedsATitle()
        => await Assert.ThrowsExceptionAsync<ArgumentException>(() => _runs.RunGroupAsync(" ", "test.a", _file, static () => Task.CompletedTask));
}
