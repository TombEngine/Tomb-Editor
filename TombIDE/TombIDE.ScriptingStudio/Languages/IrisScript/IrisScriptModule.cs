using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Documents.Views.Synchronization;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.Languages;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// The studio's module for IrisScript (plan 2.5, T13, T17, T47e): TR4 and TRNG project scripts, and any other engine that binds the language.
/// </summary>
/// <remarks>
/// <para>
/// The module builds the language with the hosts that only the application has (the dispatcher and the open buffers of the project-wide analysis, the
/// translated labels), registers the commands, the settings page and the section separators once, and for each binding wires the documents and the
/// project diagnostics: the open documents of the binding go to its language service, which tells each word its meaning (a command of the classic
/// script from one that TRNG added, a constant, an unknown word), and the IrisScript source analyzes the whole project after each change settles
/// (a change of an editor, a save, a file changed on disk), whichever compiler builds, and so the squiggles and the Problems list follow what is typed.
/// </para>
/// <para>
/// The language files open in the string table editor (the custom editor of the language, <see cref="StringTableEditorFactory"/>), a second view of the
/// same document that the text editor shows for "View Code".
/// </para>
/// </remarks>
internal sealed class IrisScriptModule(IrisScriptLabels labels, IUiDispatcher dispatcher, DocumentAccess access, IServiceProvider services, ILoggerFactory loggers)
	: IStudioLanguageModule
{
	/// <summary>
	/// How long the text of a document must rest before the language service reads it again: short enough for the colors to follow an edit within the 300 ms
	/// that the owner asked for (the editor publishes an edit about 100 ms after it, and the parse takes a few more), long enough that a burst of keystrokes reparses the text once.
	/// </summary>
	internal static readonly TimeSpan DefaultSettleDelay = TimeSpan.FromMilliseconds(120);

	/// <inheritdoc/>
	public ScriptLanguageId LanguageId => IrisScriptIds.Language;

	/// <inheritdoc/>
	public IScriptLanguage Language { get; } = new IrisScriptLanguage(new IrisScriptLanguageHost(dispatcher, access.GetOpenBuffers, () => IrisScriptSettings.ReadFormatOptions(services.GetRequiredService<ISettings>())), labels);

	/// <inheritdoc/>
	public IDisposable Register(StudioModuleContext context)
	{
		return DisposableList.Create(registrations =>
		{
			_ = registrations.Add(context.Settings.Register(IrisScriptSettings.All));
			_ = registrations.Add(context.Editors.Register(ActivatorUtilities.CreateInstance<StringTableEditorFactory>(services)));

			// The context menu of the text editor (parity inventory 1c): after cut, copy, paste, the comments and the bookmark, the two commands of the language.
			_ = registrations.Add(context.EditorMenus.Add(IrisScriptIds.Language, [IrisScriptCommandIds.TypeFirstAvailableId, IrisScriptCommandIds.NewInclude]));
			_ = registrations.Add(context.Commands.Register("studio.irisScript", ActivatorUtilities.CreateInstance<IrisScriptCommands>(services).Create()));
			_ = registrations.Add(new SectionSeparators(services.GetRequiredService<DocumentSession>(), services.GetRequiredService<ISettings>(), loggers.CreateLogger<SectionSeparators>()));
		});
	}

	/// <inheritdoc/>
	public IDisposable Activate(ActiveBinding binding)
	{
		var documents = services.GetRequiredService<DocumentSession>();
		LanguageFeatures features = binding.GetFeatures().Features;

		return DisposableList.Create(registrations =>
		{
			// The semantic tokens of the language service tell a command of the classic script from one that TRNG added, so they need the text of every
			// open document of the binding: the editor does not report it by itself, and without it the two kinds of command look alike (F100).
			if (features.DocumentSynchronization is { } target)
			{
				var bindings = services.GetRequiredService<LanguageBindingRegistry>();

				// Each edit reparses the whole text, so the reports of a burst of keystrokes are held until the typing pauses.
				var settled = registrations.Add(new DebouncedSynchronizationTarget(target, dispatcher, services.GetService<IrisScriptSyncOptions>()?.SettleDelay ?? DefaultSettleDelay));

				_ = registrations.Add(new DocumentSynchronizer(documents.Coordinator, settled, uri => uri.LocalPath is { } path && ReferenceEquals(bindings.FindBinding(path), binding)));
			}

			// A binding whose feature set has no project analysis (a test language, or a build without the compiler source) has nothing to feed.
			if (features.DiagnosticsSource is NgScripterDiagnosticsSource source)
				_ = registrations.Add(new ProjectDiagnosticsWiring(source, documents, services.GetRequiredService<ProblemsService>(), services.GetRequiredService<ILocalizationService>().Format("~TombIDE.Problems.Source.Project", binding.Language.DisplayName)));
		});
	}

	/// <summary>
	/// Tells the project analysis of a binding about every change that can alter its result, and starts it once when the project opens.
	/// </summary>
	private sealed class ProjectDiagnosticsWiring : IDisposable
	{
		private readonly NgScripterDiagnosticsSource _source;
		private readonly DocumentSession _documents;
		private readonly ProblemsService _problems;
		private readonly string _problemSource;

		public ProjectDiagnosticsWiring(NgScripterDiagnosticsSource source, DocumentSession documents, ProblemsService problems, string problemSource)
		{
			_problemSource = problemSource;
			_source = source;
			_documents = documents;
			_problems = problems;

			source.ProjectProblemsChanged += HandleProjectProblemsChanged;

			documents.Coordinator.AttachedDocumentChanged += HandleDocumentChanged;
			documents.Saved += HandleSaved;

			// The warm-up run: the problems of the whole project exist before the first file is opened.
			source.HandleProjectChanged();
		}

		public void Dispose()
		{
			_documents.Coordinator.AttachedDocumentChanged -= HandleDocumentChanged;
			_documents.Saved -= HandleSaved;
			_source.ProjectProblemsChanged -= HandleProjectProblemsChanged;
			_problems.SetProblems(_problemSource, []);
		}

		// The problems that belong to no line (the engine folder is missing, the analysis stopped at the first error) have their own list.
		private void HandleProjectProblemsChanged(object? sender, EventArgs e)
			=> _problems.SetProblems(_problemSource, _source.ProjectProblems);

		private void HandleDocumentChanged(object? sender, AttachedDocumentChangedEventArgs e)
			=> _source.HandleProjectChanged();

		private void HandleSaved(object? sender, DocumentSavedEventArgs e)
			=> _source.HandleProjectChanged();
	}
}
