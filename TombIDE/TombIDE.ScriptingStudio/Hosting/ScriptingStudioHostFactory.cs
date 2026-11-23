using Microsoft.Extensions.DependencyInjection;
using System;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// Creates the studio of a project: one DI scope per project, initialised with the project source before anything else resolves.
/// </summary>
/// <param name="rootProvider">The root service provider of the application.</param>
internal sealed class ScriptingStudioHostFactory(IServiceProvider rootProvider) : IScriptingStudioHostFactory
{
	/// <inheritdoc/>
	public IScriptingStudioHost Create(IScriptingStudioProjectSource project)
	{
		ArgumentNullException.ThrowIfNull(project);

		AsyncServiceScope scope = rootProvider.CreateAsyncScope();

		try
		{
			scope.ServiceProvider.GetRequiredService<ProjectScope>().Initialize(project);

			return new ScriptingStudioHost(scope);
		}
		catch
		{
			// Nothing has resolved an asynchronously disposable service yet, so the synchronous dispose is complete.
			scope.Dispose();

			throw;
		}
	}
}
