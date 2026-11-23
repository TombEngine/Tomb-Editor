using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.ClassicScript;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript;

/// <summary>
/// Gives each ClassicScript editor view a <see cref="SectionSeparatorRenderer"/> while the setting is known, and keeps it in step with the setting.
/// </summary>
internal sealed class SectionSeparators : IDisposable
{
	private readonly DocumentSession _documents;
	private readonly ISettings _settings;
	private readonly ILogger _logger;
	private readonly Dictionary<TombLib.Scripting.Wpf.Editor.ScriptEditorView, SectionSeparatorRenderer> _renderers = [];
	private readonly IDisposable _subscription;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="SectionSeparators"/> class, and gives the views that are open already their renderer.
	/// </summary>
	/// <param name="documents">The documents of the project.</param>
	/// <param name="settings">The settings.</param>
	/// <param name="logger">The logger.</param>
	public SectionSeparators(DocumentSession documents, ISettings settings, ILogger logger)
	{
		_documents = documents;
		_settings = settings;
		_logger = logger;

		_subscription = settings.Subscribe(ClassicScriptSettings.SectionSeparators, enabled => _ = Apply(enabled));

		documents.ViewOpened += HandleViewOpened;
		documents.ViewClosing += HandleViewClosing;

		foreach (TombLib.Scripting.Wpf.Editor.ScriptEditorView view in documents.Views)
			Attach(view);
	}

	/// <summary>
	/// Gets the renderer of a view.
	/// </summary>
	/// <param name="view">The editor view.</param>
	/// <returns>The renderer, or <see langword="null"/> when the view is no ClassicScript view.</returns>
	public SectionSeparatorRenderer? RendererOf(TombLib.Scripting.Wpf.Editor.ScriptEditorView view)
		=> _renderers.GetValueOrDefault(view);

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ViewOpened -= HandleViewOpened;
		_documents.ViewClosing -= HandleViewClosing;
		_subscription.Dispose();

		foreach (SectionSeparatorRenderer renderer in _renderers.Values)
			renderer.Dispose();

		_renderers.Clear();
	}

	private bool Apply(bool enabled)
	{
		foreach (SectionSeparatorRenderer renderer in _renderers.Values)
			renderer.IsEnabled = enabled;

		return enabled;
	}

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
		=> Attach(e.View);

	private void HandleViewClosing(object? sender, DocumentViewEventArgs e)
	{
		if (_renderers.Remove(e.View, out SectionSeparatorRenderer? renderer))
			renderer.Dispose();
	}

	private void Attach(TombLib.Scripting.Wpf.Editor.ScriptEditorView view)
	{
		if (view.ScriptLanguage.Id != ClassicScriptIds.Language || _renderers.ContainsKey(view))
			return;

		_renderers[view] = new SectionSeparatorRenderer(view, _settings.Get(ClassicScriptSettings.SectionSeparators), _logger);
	}
}
