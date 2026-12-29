using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Numbers a text by what it holds, so a text that was read earlier can be told from the one that is there now, whether the file was open in between or not.
/// </summary>
internal static class TextRevision
{
	/// <summary>
	/// Gets the number of a text.
	/// </summary>
	/// <param name="text">The whole text.</param>
	/// <returns>The number, which is the same for the same text only.</returns>
	public static long Of(string text)
		=> BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(MemoryMarshal.AsBytes(text.AsSpan())));
}
