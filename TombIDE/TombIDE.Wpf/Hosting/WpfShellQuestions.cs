using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using System.Threading.Tasks;
using TombIDE.Presentation.Localization;
using TombIDE.Presentation.Shell;
using TombLib.Workbench.Dialogs;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The questions of the shell with their own answers (<see cref="IShellQuestions"/>) in the message box of the Toolkit that the Scripting Studio uses, with the buttons of the answers: Enter
/// takes the first one, Escape the one that cancels.
/// </summary>
public sealed class WpfShellQuestions : IShellQuestions
{
	private readonly IMessageBoxService _messages;
	private readonly ILocalizer _text;

	/// <summary>
	/// Creates the questions.
	/// </summary>
	/// <param name="messages">The message box.</param>
	/// <param name="text">The texts.</param>
	public WpfShellQuestions(IMessageBoxService messages, ILocalizer text)
	{
		_messages = messages;
		_text = text;
	}

	/// <inheritdoc/>
	public Task<VsCodeMissingChoice> AskVsCodeMissingAsync()
		=> _messages.ShowAsync(
			_text["Shell.VsCode.Missing.Text"],
			_text["Shell.VsCode.Missing.Title"],
			MessageBoxIcon.Question,
			[
				new MessageBoxButton<VsCodeMissingChoice>(_text["Shell.VsCode.Missing.Download"], VsCodeMissingChoice.Download),
				new MessageBoxButton<VsCodeMissingChoice>(_text["Shell.VsCode.Missing.Browse"], VsCodeMissingChoice.Browse),
				new MessageBoxButton<VsCodeMissingChoice>(_text["Shell.VsCode.Missing.Cancel"], VsCodeMissingChoice.Cancel, ModalButtonRoles.Default | ModalButtonRoles.Cancel)
			]);

	/// <inheritdoc/>
	public Task<LuaExtensionChoice> AskInstallLuaExtensionAsync()
		=> _messages.ShowAsync(
			_text["Shell.VsCode.Lua.Text"],
			_text["Shell.VsCode.Lua.Title"],
			MessageBoxIcon.Question,
			[
				new MessageBoxButton<LuaExtensionChoice>(_text["Shell.VsCode.Lua.Install"], LuaExtensionChoice.Install),
				new MessageBoxButton<LuaExtensionChoice>(_text["Shell.VsCode.Lua.NotNow"], LuaExtensionChoice.NotNow, ModalButtonRoles.Default | ModalButtonRoles.Cancel),
				new MessageBoxButton<LuaExtensionChoice>(_text["Shell.VsCode.Lua.Never"], LuaExtensionChoice.DontAskAgain)
			]);

	/// <inheritdoc/>
	public Task<ProjectChangedChoice> AskProjectChangedAsync(string projectName, string projectFile)
		=> _messages.ShowAsync(
			_text.Format("Shell.Reload.Message", projectName) + "\n\n" + projectFile + "\n\n" + _text["Shell.Reload.Question"],
			_text["Shell.Reload.Title"],
			MessageBoxIcon.Question,
			[
				new MessageBoxButton<ProjectChangedChoice>(_text["Shell.Reload.Reload"], ProjectChangedChoice.Reload, ModalButtonRoles.Default),
				new MessageBoxButton<ProjectChangedChoice>(_text["Shell.Reload.Keep"], ProjectChangedChoice.KeepMine),
				new MessageBoxButton<ProjectChangedChoice>(_text["Shell.Reload.NotNow"], ProjectChangedChoice.NotNow, ModalButtonRoles.Cancel)
			]);
}
