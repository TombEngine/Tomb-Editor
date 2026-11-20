using Moq;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.LocalPaths;

namespace TombEditor.Tests.ScriptingStudio;

/// <summary>
/// Gives a loose provider mock the empty snapshots a real provider answers for a document it has not heard of.
/// </summary>
internal static class LanguageServerFeatureProviderMockExtensions
{
	public static Mock<ILanguageServerFeatureProvider> WithEmptySnapshots(this Mock<ILanguageServerFeatureProvider> provider)
	{
		provider.Setup(value => value.GetDiagnostics(It.IsAny<DocumentUri>())).Returns(DiagnosticsSnapshot.Empty);
		provider.Setup(value => value.GetSemanticTokens(It.IsAny<DocumentUri>())).Returns(SemanticTokensSnapshot.Empty);

		return provider;
	}
}
