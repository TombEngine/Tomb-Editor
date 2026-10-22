using System.Threading;
using System.Threading.Tasks;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Navigation;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Types;

namespace TombLib.Scripting.ClassicScript.Navigation;

/// <summary>
/// Resolves definition locations for ClassicScript objects.
/// </summary>
public sealed class ClassicScriptDefinitionProvider : IDefinitionProvider
{
	private readonly IClassicScriptCommandService _commandService;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptDefinitionProvider"/> class.
	/// </summary>
	/// <param name="commandService">The command service used to locate objects.</param>
	public ClassicScriptDefinitionProvider(IClassicScriptCommandService commandService)
		=> _commandService = commandService;

	/// <inheritdoc/>
	public Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetDefinition(request));
	}

	/// <summary>
	/// Gets the definition location for the given request.
	/// </summary>
	/// <param name="request">The definition request.</param>
	/// <returns>The definition location, or <c>null</c> when the object cannot be located.</returns>
	public DefinitionLocation? GetDefinition(DefinitionRequest request)
	{
		if (request.Discriminator is not ClassicScriptObjectDiscriminator discriminator || string.IsNullOrWhiteSpace(request.SymbolName))
			return null;

		var source = new StringTextSnapshot(request.DocumentText);
		int? lineNumber = _commandService.FindDocumentLineOfObject(source, request.SymbolName, discriminator.ObjectType);

		if (lineNumber is null)
			return null;

		// The finder reports a one-based line; the location record uses zero-based positions.
		var lineStart = new TextPosition(lineNumber.Value - 1, 0);

		return new DefinitionLocation(new TextPositionRange(lineStart, lineStart));
	}
}
