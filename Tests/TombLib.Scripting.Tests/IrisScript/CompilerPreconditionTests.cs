using System;
using TombLib.Scripting.IrisScript.Compilers;

namespace TombLib.Scripting.Tests;

// Phase 1 compiler-precondition tests: prove the compiler guards throw specific exception types
// with useful messages without launching an external compiler.
[TestClass]
public class CompilerPreconditionTests
{
	[TestMethod]
	public void NGCompiler_ThrowIfLibrariesNotRegistered_ThrowsInvalidOperationException()
	{
		InvalidOperationException exception = Assert.ThrowsException<InvalidOperationException>(
			() => NGCompiler.ThrowIfLibrariesNotRegistered(librariesRegistered: false));

		Assert.IsTrue(exception.Message.Contains("required libraries", StringComparison.OrdinalIgnoreCase));
	}

	[TestMethod]
	public void NGCompiler_ThrowIfLibrariesNotRegistered_RegisteredDoesNotThrow()
	{
		NGCompiler.ThrowIfLibrariesNotRegistered(librariesRegistered: true);
	}
}
