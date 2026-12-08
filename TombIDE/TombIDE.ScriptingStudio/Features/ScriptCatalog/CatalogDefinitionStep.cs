using Nickelony.CodeKit.LanguageFeatures.Hover;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Gives the editors of a language that a catalog serves the definition of its items (<see cref="CatalogDefinitionProvider"/>), so F12 and Ctrl+click show the entry of the
/// Script Catalog for a command or a constant.
/// </summary>
internal sealed class CatalogDefinitionStep(DocumentSession documents, ScriptCatalogViewModel catalog, ReferenceDescriptionService descriptions) : IStudioStartupStep, IDisposable
{
	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Services;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		documents.FeaturesDecorator = Decorate;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> documents.FeaturesDecorator = null;

	private LanguageFeatures Decorate(ActiveBinding binding, LanguageFeatures features)
	{
		if (features.Hover is not { } hover || !descriptions.HasCatalogFor(binding))
			return features;

		return features with { Definitions = new CatalogDefinitionProvider(features.Definitions, hover, descriptions, catalog) };
	}
}
