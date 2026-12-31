using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.MessageBox;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.Workbench.Wpf.Dialogs;

namespace TombLib.Workbench.Tests.Dialogs;

[TestClass]
public class MessageBoxServiceExtensionsTests
{
    [TestMethod]
    public async Task ConfirmAsync_AsksYesNoAndTreatsOnlyYesAsAnAnswer()
    {
        var service = new ScriptedService(MessageBoxOutcome.Yes);

        Assert.IsTrue(await service.ConfirmAsync("Replace?", "Replace"));
        Assert.AreEqual(MessageBoxButtons.YesNo, service.Last.Buttons);
        Assert.AreEqual(MessageBoxIcon.Question, service.Last.Icon);
        Assert.AreEqual(MessageBoxDefaultButton.Button1, service.Last.DefaultButton);

        service.Answer = MessageBoxOutcome.None;

        Assert.IsFalse(await service.ConfirmAsync("Replace?"));

        service.Answer = MessageBoxOutcome.No;

        Assert.IsFalse(await service.ConfirmAsync("Delete?", "Delete", isRisky: true));
        Assert.AreEqual(MessageBoxIcon.Warning, service.Last.Icon);
        Assert.AreEqual(MessageBoxDefaultButton.Button2, service.Last.DefaultButton, "A risky question defaults to No.");
    }

    [TestMethod]
    public async Task TheNoticeHelpersShowOneOkButtonWithTheirIcon()
    {
        var service = new ScriptedService(MessageBoxOutcome.OK);

        await service.ShowInformationAsync("Info");
        Assert.AreEqual(MessageBoxIcon.Information, service.Last.Icon);

        await service.ShowWarningAsync("Warn");
        Assert.AreEqual(MessageBoxIcon.Warning, service.Last.Icon);

        await service.ShowErrorAsync("Fail", "Error");
        Assert.AreEqual(MessageBoxIcon.Error, service.Last.Icon);
        Assert.AreEqual("Error", service.Last.Caption);
        Assert.AreEqual(MessageBoxButtons.OK, service.Last.Buttons);
    }

    [TestMethod]
    public void TheWpfHalfRegistersOneServiceForBothTypes()
    {
        var services = new ServiceCollection();

        services.AddWorkbenchWpf();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.AreSame(provider.GetRequiredService<WorkbenchMessageBoxService>(), provider.GetRequiredService<IMessageBoxService>());
    }

    private sealed record Call(string Message, string? Caption, MessageBoxButtons Buttons, MessageBoxIcon Icon, MessageBoxDefaultButton DefaultButton);

    private sealed class ScriptedService(MessageBoxOutcome answer) : IMessageBoxService
    {
        public MessageBoxOutcome Answer { get; set; } = answer;

        public Call Last { get; private set; } = null!;

        public Task<MessageBoxOutcome> ShowAsync(
            string message,
            string? caption = null,
            MessageBoxButtons buttons = MessageBoxButtons.OK,
            MessageBoxIcon icon = MessageBoxIcon.None,
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
            CancellationToken cancellationToken = default)
        {
            Last = new Call(message, caption, buttons, icon, defaultButton);

            return Task.FromResult(Answer);
        }

        public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
            where TOutcome : struct
            => throw new NotSupportedException();

        public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
