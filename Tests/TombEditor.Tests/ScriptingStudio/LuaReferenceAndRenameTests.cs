using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using ICSharpCode.AvalonEdit.Document;
using Moq;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.TextFiles;
using System.IO;
using TombIDE.ScriptingStudio.Lua;
using TombIDE.ScriptingStudio.TextEditing;
using TombIDE.ScriptingStudio.Workspace;
using TombLib.Scripting.Lua;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;
using TombLib.Scripting.UI.Editing;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class LuaReferenceAndRenameTests
{
	[TestMethod]
	public void ReferenceSearch_GroupsLocationsAndUsesOpenEditorPreview()
	{
		StaTestHelper.RunInSta(() =>
		{
			string rootPath = Path.Combine(Path.GetTempPath(), "TombEditor-LuaReferences-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(rootPath);
			string firstFilePath = Path.Combine(rootPath, "first.lua");
			string secondFilePath = Path.Combine(rootPath, "nested", "second.lua");
			Directory.CreateDirectory(Path.GetDirectoryName(secondFilePath)!);
			File.WriteAllText(firstFilePath, "local first = 1\n");
			File.WriteAllText(secondFilePath, "local second = 2\n");

			try
			{
				var editor = new LuaEditor(new Version(1, 0))
				{
					FilePath = firstFilePath,
					Text = "local first = 1\nreturn first"
				};
				var textEditorHost = new Mock<ITextEditorHost>();
				textEditorHost
					.Setup(host => host.GetOpenEditors(It.IsAny<string>()))
					.Returns((string filePath) => filePath.Equals(firstFilePath, StringComparison.OrdinalIgnoreCase)
						? [editor]
						: []);
				var referencesProvider = new Mock<IReferenceProvider>();
				referencesProvider.As<ILanguageServerCapabilitiesSource>().SetupGet(provider => provider.Capabilities).Returns(new LanguageServerFeatureProviderCapabilities { SupportsReferences = true });
				referencesProvider
					.Setup(provider => provider.GetReferencesAsync(It.IsAny<ReferenceRequest>(), It.IsAny<CancellationToken>()))
					.ReturnsAsync([
						new ReferenceLocation(DocumentUri.FromLocalPath(secondFilePath), new TextPositionRange(new TextPosition(0, 6), new TextPosition(0, 12))),
						new ReferenceLocation(DocumentUri.FromLocalPath(firstFilePath), new TextPositionRange(new TextPosition(1, 7), new TextPosition(1, 12))),
						new ReferenceLocation(DocumentUri.FromLocalPath(firstFilePath), new TextPositionRange(new TextPosition(0, 6), new TextPosition(0, 11)))
					]);

				var service = new LuaReferenceSearchService(textEditorHost.Object, referencesProvider.Object, rootPath);
				IReadOnlyList<TombLib.Scripting.UI.Presentation.TextReferenceGroup> groups =
					service.FindReferencesAsync(editor, CancellationToken.None).GetAwaiter().GetResult();

				Assert.AreEqual(2, groups.Count);
				Assert.AreEqual("first.lua", groups[0].DisplayPath);
				Assert.AreEqual(2, groups[0].Count);
				Assert.AreEqual("local first = 1", groups[0].Items[0].PreviewText);
				Assert.AreEqual("nested" + Path.DirectorySeparatorChar + "second.lua", groups[1].DisplayPath);
				editor.Dispose();
			}
			finally
			{
				Directory.Delete(rootPath, recursive: true);
			}
		});
	}

	[TestMethod]
	public void ReferenceSearch_UsesCanonicalSnapshotForClosedFilePreview()
		=> StaTestHelper.RunInSta(() =>
		{
			string rootPath = Path.Combine(Path.GetTempPath(), "TombEditor-LuaReferences-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(rootPath);
			string filePath = Path.Combine(rootPath, "closed.lua");
			File.WriteAllText(filePath, "stale disk text\n");

			try
			{
				using var editor = new LuaEditor(new Version(1, 0))
				{
					FilePath = Path.Combine(rootPath, "request.lua"),
					Text = "return true"
				};
				var textEditorHost = new Mock<ITextEditorHost>();
				textEditorHost
					.Setup(host => host.GetOpenEditors(filePath))
					.Returns([]);
				var referencesProvider = new Mock<IReferenceProvider>();
				referencesProvider.As<ILanguageServerCapabilitiesSource>().SetupGet(provider => provider.Capabilities).Returns(new LanguageServerFeatureProviderCapabilities { SupportsReferences = true });
				referencesProvider
					.Setup(provider => provider.GetReferencesAsync(It.IsAny<ReferenceRequest>(), It.IsAny<CancellationToken>()))
					.ReturnsAsync([new ReferenceLocation(DocumentUri.FromLocalPath(filePath), new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 6)))]);

				DocumentSnapshot snapshot = new(
					new DocumentKey(Guid.NewGuid()),
					DocumentUri.FromLocalPath(Path.GetFullPath(filePath)),
					filePath,
					1,
					1,
					false,
					new StringTextSnapshot("canonical workspace text\n"),
					new TextFileFormat(TextEncoding.Utf8, false, LineTerminatorStyle.Lf),
					FileStamp.Missing);
				var documentManager = new TestDocumentBridge(snapshot);

				var service = new LuaReferenceSearchService(
					textEditorHost.Object,
					referencesProvider.Object,
					rootPath,
					documentManager);
				IReadOnlyList<TombLib.Scripting.UI.Presentation.TextReferenceGroup> groups =
					service.FindReferencesAsync(editor, CancellationToken.None).GetAwaiter().GetResult();

				Assert.AreEqual("canonical workspace text", groups[0].Items[0].PreviewText);
				Assert.AreEqual(1, documentManager.OpenCount);
			}
			finally
			{
				Directory.Delete(rootPath, recursive: true);
			}
		});

	[TestMethod]
	public void WorkspaceCommandService_RenameForwardsRequestToLanguageServerProvider()
	{
		StaTestHelper.RunInSta(() =>
		{
			var editor = new LuaEditor(new Version(1, 0))
			{
				FilePath = @"C:\Scripts\test.lua",
				Text = "local value = 1"
			};
			var textEditorHost = new Mock<ITextEditorHost>();
			var editProvider = new Mock<IRenameProvider>();
			editProvider.As<ILanguageServerCapabilitiesSource>().SetupGet(provider => provider.Capabilities).Returns(new LanguageServerFeatureProviderCapabilities { SupportsRename = true });
			editProvider
				.Setup(provider => provider.GetRenameEditsAsync(It.IsAny<RenameRequest>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync((WorkspaceEdit?)null);

			var service = new TextWorkspaceCommandService(new TextWorkspaceEditApplier(textEditorHost.Object), editProvider.Object);
			TextWorkspaceCommandResult result = service.RenameSymbolAsync(editor, 0, 6, "renamed").GetAwaiter().GetResult();

			Assert.AreEqual(TextWorkspaceCommandStatus.NoChanges, result.Status);
			editProvider.Verify(provider => provider.GetRenameEditsAsync(
				It.Is<RenameRequest>(request =>
					request.DocumentUri == DocumentUri.FromLocalPath(editor.FilePath)
					&& request.DocumentText == editor.Text
					&& request.SymbolOffset == 6
					&& request.NewName == "renamed"),
				It.IsAny<CancellationToken>()), Times.Once);
			editor.Dispose();
		});
	}

	private sealed class TestDocumentBridge(DocumentSnapshot snapshot) : IDocumentViewCoordinator
	{
		private readonly DocumentSnapshot _snapshot = snapshot;

		public int OpenCount { get; private set; }

		public Task<DocumentViewCoordinatorOpenResult> OpenAsync(
			string? filePath,
			DocumentOpenOptions? options,
			CancellationToken cancellationToken = default)
		{
			OpenCount++;
			return Task.FromResult(new DocumentViewCoordinatorOpenResult(
				DocumentViewCoordinatorOpenOutcome.AlreadyOpen,
				_snapshot));
		}

		public IDocumentReader Documents => throw new NotSupportedException();

		public Task<DocumentViewCoordinatorOpenResult> OpenWithViewAsync(
			string? filePath,
			DocumentOpenOptions? options,
			IDocumentView view,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentMutationResult>> ReplaceAsync(DocumentReplaceRequest request, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorUnblockedResult<DocumentMutationResult>> DiscardAsync(DocumentDiscardRequest request, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorUnblockedResult<DocumentRenameResult>> RenameAsync(
			DocumentRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorUnblockedResult<DocumentSaveAsResult>> SaveAsAsync(
			DocumentSaveAsRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentDeleteResult>> DeleteAsync(
			DocumentDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorFolderResult<DocumentFolderRenameResult>> RenameFolderAsync(
			DocumentFolderRenameRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorFolderResult<DocumentFolderDeleteResult>> DeleteFolderAsync(
			DocumentFolderDeleteRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentCommitResult>> CommitAsync(
			DocumentCommitRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentReloadResult>> ReloadAsync(
			DocumentReloadRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult>> ResolveExternalConflictAsync(
			DocumentConflictResolutionRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorPublicationResult> PublishPendingEditsAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
			=> Task.FromResult(new DocumentViewCoordinatorPublicationResult(DocumentViewSynchronizationResult.Synchronized));

		public event EventHandler<AttachedDocumentChangedEventArgs>? AttachedDocumentChanged { add { } remove { } }

		public IReadOnlyList<DocumentSnapshot> AttachedDocuments => [];

		public IReadOnlyList<IDocumentView> GetAttachedViews(DocumentUri? documentUri)
			=> throw new NotSupportedException();

		public bool IsViewAttached(IDocumentView view)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorDocumentResult<DocumentReleaseResult>> ReleaseAsync(
			DocumentReleaseRequest request,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorOpenResult> AttachViewAsync(DocumentUri documentUri, IDocumentView view, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public Task<DocumentViewCoordinatorOpenResult> CreateUntitledWithViewAsync(string initialText, DocumentOpenOptions? options, IDocumentView view, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();

		public void DetachView(IDocumentView view) { }

		public Task StopAsync() => Task.CompletedTask;

		public ValueTask DisposeAsync() => ValueTask.CompletedTask;
	}
}