using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Diagnostics;
using TombLib.Scripting.ClassicScript.Hover;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Navigation;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Signatures;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TombLib.Scripting.UI.ClassicScript;
using TombLib.Scripting.UI.Completion;

namespace TombLib.Tests;

// Phase 1 completion-fault tests: prove a faulted completion-decision task is observed and
// logged instead of escaping the event boundary as an unobserved task exception.
[TestClass]
public class ClassicScriptCompletionFaultTests
{
	private static ClassicScriptLanguageServices CreateLanguageServices()
	{
		var lineService = new ClassicScriptLineService();
		var mnemonicCatalogService = new ClassicScriptMnemonicCatalogService();
		var syntaxCatalogService = new ClassicScriptSyntaxCatalogService();
		var commandService = new ClassicScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);
		var indexService = new ClassicScriptIndexService(commandService, lineService, mnemonicCatalogService);
		var diagnosticsProvider = new ClassicScriptDiagnosticsProvider(lineService, commandService, syntaxCatalogService);

		return new ClassicScriptLanguageServices(
			new ClassicScriptDefinitionProvider(commandService),
			new ClassicScriptHoverProvider(lineService, commandService, mnemonicCatalogService),
			new ClassicScriptSignatureHelpProvider(commandService),
			diagnosticsProvider,
			lineService,
			commandService,
			indexService);
	}

	[TestMethod]
	public void QueueCompletionDecision_FaultedDecisionTask_DoesNotEscapeException()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new ClassicScriptEditor(new Version(1, 0), CreateLanguageServices())
			{
				Text = "Rain=ENABLED"
			};
			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				var faultedTask = Task.FromException<CompletionSessionDirective>(new InvalidOperationException("completion provider failed"));

				WPFTestHelper.InvokeInstanceMethod(
					editor,
					"QueueCompletionDecision",
					[typeof(Task<CompletionSessionDirective>)],
					faultedTask);

				// The completion controller observes the fault and logs it, so pumping the dispatcher must not rethrow.
				WPFTestHelper.PumpDispatcher(editor.Dispatcher, System.Windows.Threading.DispatcherPriority.Background);

				// The editor remains usable after the faulted decision.
				Assert.AreEqual("Rain=ENABLED", editor.Text);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}
}
