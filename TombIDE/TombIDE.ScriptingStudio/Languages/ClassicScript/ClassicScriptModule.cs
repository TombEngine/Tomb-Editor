using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Languages.ClassicScript.StringTable;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.Languages;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript;

/// <summary>
/// The studio's module for ClassicScript (plan 2.5, T13, T17, T47e): TR4 and TRNG project scripts, and any other engine that binds the language.
/// </summary>
/// <remarks>
/// <para>
/// The module builds the language with the hosts that only the application has (the dispatcher and the open buffers of the project-wide analysis, the
/// translated labels), registers the commands, the settings page and the section separators once, and for each binding wires the project diagnostics:
/// the NG_Scripter.NET source analyses the whole project after each change settles (a change of an editor, a save, a file changed on disk), whichever
/// compiler builds, and so the squiggles and the Problems list follow what is typed. The TR4 dialect has the regex diagnostics of the language and
/// nothing to wire.
/// </para>
/// <para>
/// The language files open in the string table editor (the custom editor of the language, <see cref="StringTableEditorFactory"/>), a second view of the
/// same document that the text editor shows for "View Code".
/// </para>
/// </remarks>
internal sealed class ClassicScriptModule(ClassicScriptLabels labels, IUiDispatcher dispatcher, DocumentAccess access, IServiceProvider services, ILoggerFactory loggers)
	: IStudioLanguageModule
{
	/// <inheritdoc/>
	public ScriptLanguageId LanguageId => ClassicScriptIds.Language;

	/// <inheritdoc/>
	public IScriptLanguage Language { get; } = new ClassicScriptLanguage(new ClassicScriptLanguageHost(dispatcher, access.GetOpenBuffers, () => ClassicScriptSettings.ReadFormatOptions(services.GetRequiredService<ISettings>())), labels);

	/// <inheritdoc/>
	public IDisposable Register(StudioModuleContext context)
	{
		return DisposableList.Create(registrations =>
		{
			_ = registrations.Add(context.Settings.Register(ClassicScriptSettings.All));
			_ = registrations.Add(context.Editors.Register(ActivatorUtilities.CreateInstance<StringTableEditorFactory>(services)));

			// The context menu of the text editor (parity inventory 1c): after cut, copy, paste, the comments and the bookmark, the two commands of the language.
			_ = registrations.Add(context.EditorMenus.Add(ClassicScriptIds.Language, [ClassicScriptCommandIds.TypeFirstAvailableId, ClassicScriptCommandIds.NewInclude]));
			_ = registrations.Add(context.Commands.Register("studio.classicScript", ActivatorUtilities.CreateInstance<ClassicScriptCommands>(services).Create()));
			_ = registrations.Add(new SectionSeparators(services.GetRequiredService<DocumentSession>(), services.GetRequiredService<ISettings>(), loggers.CreateLogger<SectionSeparators>()));
		});
	}

	/// <inheritdoc/>
	public IDisposable Activate(ActiveBinding binding)
	{
		// Only the TRNG dialect has the project analysis; the TR4 dialect answers per document and has no source to feed.
		if (binding.GetFeatures().Features.DiagnosticsSource is not NgScripterDiagnosticsSource source)
			return new DisposableList();

		return new ProjectDiagnosticsWiring(source, services.GetRequiredService<DocumentSession>(), services.GetRequiredService<ProblemsService>(), services.GetRequiredService<ILocalizationService>().Format("~TombIDE.Problems.Source.Project", binding.Language.DisplayName));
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
