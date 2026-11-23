using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using TombLib.Scripting.IrisScript.Diagnostics;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Syntaxes;

namespace TombLib.Scripting.Tests.IrisScript.Diagnostics;

/// <summary>
/// Direct tests for <see cref="IrisScriptDiagnosticsProvider"/> covering invalid sections,
/// wrong-section commands, continuation markers, argument counts, empty
/// arguments, and NG strings.
/// </summary>
[TestClass]
public class IrisScriptDiagnosticsProviderTests
{
	private readonly IrisScriptDiagnosticsProvider _diagnosticsProvider;

	public IrisScriptDiagnosticsProviderTests()
	{
		var lineService = new IrisScriptLineService();
		var mnemonicCatalogService = new IrisScriptMnemonicCatalogService();
		var syntaxCatalogService = new IrisScriptSyntaxCatalogService();
		var commandService = new IrisScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);

		_diagnosticsProvider = new IrisScriptDiagnosticsProvider(lineService, commandService, syntaxCatalogService);
	}

	[TestMethod]
	public void GetDiagnostics_EmptyContent_ReturnsNoDiagnostics()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), string.Empty));

		Assert.AreEqual(0, diagnostics.Count);
	}

	[TestMethod]
	public void GetDiagnostics_InvalidSectionName_ReturnsSectionDiagnostic()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Bogus]"));

		Assert.AreEqual(1, diagnostics.Count);
		StringAssert.Contains(diagnostics[0].Message, "Invalid section name");
	}

	[TestMethod]
	public void GetDiagnostics_ValidSectionHeader_ReturnsNoDiagnostics()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Level]"));

		Assert.AreEqual(0, diagnostics.Count);
	}

	[TestMethod]
	public void GetDiagnostics_UnknownCommand_ReturnsCommandDiagnostic()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Level]\nBogus= 1"));

		Assert.AreEqual(1, diagnostics.Count);
		StringAssert.Contains(diagnostics[0].Message, "Invalid command");
	}

	[TestMethod]
	public void GetDiagnostics_WrongSectionCommand_ReturnsSectionDiagnostic()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Options]\nLegend= 42"));

		Assert.AreEqual(1, diagnostics.Count);
		StringAssert.Contains(diagnostics[0].Message, "wrong section");
	}

	[TestMethod]
	public void GetDiagnostics_ValidCommandInLevelSection_ReturnsNoDiagnostics()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Level]\nLegend= 42"));

		Assert.AreEqual(0, diagnostics.Count);
	}

	[TestMethod]
	public void GetDiagnostics_InvalidArgumentCount_ReturnsArgumentCountDiagnostic()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Level]\nName= Level1, extra"));

		Assert.AreEqual(1, diagnostics.Count);
		StringAssert.Contains(diagnostics[0].Message, "Invalid argument count");
	}

	[TestMethod]
	public void GetDiagnostics_EmptyArgument_ReturnsEmptyArgumentDiagnostic()
	{
		// AddEffect accepts array arguments, so the empty middle argument is detected
		// instead of being rejected as an argument-count mismatch.
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Level]\nAddEffect= 1, , 2"));

		Assert.AreEqual(1, diagnostics.Count);
		StringAssert.Contains(diagnostics[0].Message, "Empty arguments");
	}

	[TestMethod]
	public void GetDiagnostics_NGStringWithoutIndex_ReturnsNgStringDiagnostic()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[ExtraNG]\nnotAnIndexedString"));

		Assert.AreEqual(1, diagnostics.Count);
		StringAssert.Contains(diagnostics[0].Message, "NG string must start with an index");
	}

	[TestMethod]
	public void GetDiagnostics_ValidNGString_ReturnsNoDiagnostics()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[ExtraNG]\n0: First String"));

		Assert.AreEqual(0, diagnostics.Count);
	}

	[TestMethod]
	public void GetDiagnostics_MultipleMisplacedContinuationMarkers_ReturnsDiagnostic()
	{
		IReadOnlyList<Diagnostic> diagnostics = _diagnosticsProvider.GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("test"), "[Level]\nName= Level1 > >"));

		Assert.AreEqual(1, diagnostics.Count);
		StringAssert.Contains(diagnostics[0].Message, "Misplaced");
	}
}
