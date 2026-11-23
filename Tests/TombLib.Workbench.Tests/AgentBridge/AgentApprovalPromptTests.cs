using Microsoft.Extensions.DependencyInjection;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.Workbench.Wpf.Dialogs;

namespace TombLib.Workbench.Tests.AgentBridge;

[TestClass]
public class AgentApprovalPromptTests
{
    private static readonly AgentApprovalRequest s_request = new("build.run", "Build", "Builds the project.", "claude-code", """{"configuration":"Release"}""");

    [DataTestMethod]
    [DataRow("Allow once", AgentApprovalDecision.AllowOnce)]
    [DataRow("Allow for this session", AgentApprovalDecision.AllowForSession)]
    [DataRow("Refuse", AgentApprovalDecision.Refuse)]
    public void TheButtonTheUserClicksIsTheDecision(string button, AgentApprovalDecision expected)
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new MessageBoxService());

            MessageBoxTestKit.WhenBoxOpens(box => MessageBoxTestKit.Click(box, button));

            Assert.AreEqual(expected, WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None)));
        });
    }

    [TestMethod]
    public void ClosingTheBoxAndPressingEnterRefuse()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new MessageBoxService());
            string? defaultButton = null;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                defaultButton = MessageBoxTestKit.ButtonsOf(box).Single(static button => button.IsDefault).Content?.ToString();
                box.Close();
            });

            Assert.AreEqual(AgentApprovalDecision.Refuse, WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None)), "A closed box is a refusal.");
            Assert.AreEqual("Refuse", defaultButton, "The safe choice is the one Enter answers.");
        });
    }

    [TestMethod]
    public void ACanceledTokenClosesTheBoxAsARefusal()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new MessageBoxService());
            using var source = new CancellationTokenSource();

            MessageBoxTestKit.WhenBoxOpens(_ => source.Cancel());

            Assert.AreEqual(AgentApprovalDecision.Refuse, WpfTestHost.Await(prompt.AskAsync(s_request, source.Token)));
            Assert.AreEqual(0, MessageBoxTestKit.OpenBoxes().Count);
        });
    }

    [TestMethod]
    public void TheQuestionShowsTheCommandItsArgumentsAndTheClientNameAsAClaim()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new MessageBoxService());
            string text = string.Empty;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                text = string.Join(
                    "\n",
                    MessageBoxTestKit.FindDescendants<System.Windows.Controls.TextBlock>(box).Select(static block => block.Text));

                MessageBoxTestKit.Click(box, "Refuse");
            });

            WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None));

            StringAssert.Contains(text, "Build (build.run)");
            StringAssert.Contains(text, "Builds the project.");
            StringAssert.Contains(text, "Release");
            StringAssert.Contains(text, "claude-code");
            StringAssert.Contains(text, "no proof");
        });
    }

    [TestMethod]
    public void TheStudioReplacesTheTexts()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new MessageBoxService())
            {
                Texts = new AgentApprovalTexts { Caption = "Anfrage", AllowOnce = "Einmal", AllowForSession = "Fuer die Sitzung", Refuse = "Ablehnen", FormatMessage = static request => "Ein Agent will " + request.CommandId }
            };

            MessageBoxTestKit.WhenBoxOpens(box => MessageBoxTestKit.Click(box, "Einmal"));

            Assert.AreEqual(AgentApprovalDecision.AllowOnce, WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None)));
        });
    }

    [TestMethod]
    public void TheWpfHalfRegistersThePromptForTheBridge()
    {
        var services = new ServiceCollection();

        services.AddWorkbenchWpf();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.IsInstanceOfType(provider.GetRequiredService<IAgentApprovalPrompt>(), typeof(AgentApprovalPrompt));
        Assert.IsInstanceOfType(provider.GetRequiredService<IMessageBoxService>(), typeof(MessageBoxService));
    }
}
