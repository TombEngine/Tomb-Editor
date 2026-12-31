using System.Text;
using TombLib.Scripting.IrisScript.Compilers;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.Tests.IrisScript;

[TestClass]
public class CompilerFileCopyTests
{
	private const string Accented = "Name= café crème, über\r\n";

	private static readonly byte[] s_expected = ScriptEncodings.Windows1252.GetBytes(Accented);

	private static string CreateDirectory()
	{
		string path = Path.Combine(Path.GetTempPath(), "CompilerFileCopyTests_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(path);

		return path;
	}

	private static byte[] Copy(string directory, string fileName, byte[] bytes)
	{
		string source = Path.Combine(directory, fileName);
		string target = Path.Combine(directory, "copy_" + fileName);
		File.WriteAllBytes(source, bytes);

		CompilerFileCopy.CopyTextFormatted(source, target);

		return File.ReadAllBytes(target);
	}

	[TestMethod]
	public void CopyTextFormatted_Windows1252FileWithAccents_KeepsTheAccents()
	{
		string directory = CreateDirectory();

		try
		{
			CollectionAssert.AreEqual(s_expected, Copy(directory, "a.txt", ScriptEncodings.Windows1252.GetBytes(Accented)));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyTextFormatted_Utf8FileWithTheSameLetters_ProducesTheSameWindows1252Copy()
	{
		string directory = CreateDirectory();

		try
		{
			CollectionAssert.AreEqual(s_expected, Copy(directory, "a.txt", new UTF8Encoding(false).GetBytes(Accented)));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyTextFormatted_Utf8FileWithBom_IsDecodedAndCopiedWithoutTheBom()
	{
		string directory = CreateDirectory();

		try
		{
			byte[] bytes = [.. new UTF8Encoding(true).GetPreamble(), .. new UTF8Encoding(false).GetBytes(Accented)];

			CollectionAssert.AreEqual(s_expected, Copy(directory, "a.txt", bytes));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyTextFormatted_Utf16FileWithBom_IsDecodedByItsMark()
	{
		string directory = CreateDirectory();

		try
		{
			byte[] bytes = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Accented)];

			CollectionAssert.AreEqual(s_expected, Copy(directory, "a.txt", bytes));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyTextFormatted_StillAppliesTheCompilerFormatting()
	{
		string directory = CreateDirectory();

		try
		{
			byte[] copy = Copy(directory, "a.txt", ScriptEncodings.Windows1252.GetBytes("Legend =1   \r\nName =  café\t"));

			Assert.AreEqual("Legend=1" + Environment.NewLine + "Name=  café", ScriptEncodings.Windows1252.GetString(copy));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyTextFormatted_CharacterOutsideWindows1252_FailsWithFileLineAndCharacter()
	{
		string directory = CreateDirectory();

		try
		{
			string source = Path.Combine(directory, "script.txt");
			string target = Path.Combine(directory, "copy.txt");
			File.WriteAllText(source, "[Level]\r\nName= Caves\r\nLegend= ab中cd\r\n", new UTF8Encoding(false));

			ScriptEncodingException exception = Assert.ThrowsException<ScriptEncodingException>(() => CompilerFileCopy.CopyTextFormatted(source, target));

			Assert.AreEqual(source, exception.FilePath);
			Assert.AreEqual(3, exception.Line);
			Assert.AreEqual(11, exception.Character);
			Assert.AreEqual("中", exception.Text);
			StringAssert.Contains(exception.Message, "U+4E2D");
			StringAssert.Contains(exception.Message, "script.txt(3,11)");
			Assert.IsFalse(File.Exists(target), "A failed copy must not leave a file that holds a replaced character.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyTextFormatted_OnlyTheFirstBadCharacterIsReported()
	{
		string directory = CreateDirectory();

		try
		{
			string source = Path.Combine(directory, "script.txt");
			File.WriteAllText(source, "ok\r\nЖЗ\r\n", new UTF8Encoding(false));

			ScriptEncodingException exception = Assert.ThrowsException<ScriptEncodingException>(() => CompilerFileCopy.CopyTextFormatted(source, Path.Combine(directory, "copy.txt")));

			Assert.AreEqual(2, exception.Line);
			Assert.AreEqual(1, exception.Character);
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyTextFormatted_NonTextFile_IsCopiedByteForByte()
	{
		string directory = CreateDirectory();

		try
		{
			byte[] bytes = [0x00, 0xFF, 0x81, 0x7F];

			CollectionAssert.AreEqual(bytes, Copy(directory, "data.bin", bytes));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public void ScriptEncodingException_SurrogatePair_IsNamedAsOneCharacter()
	{
		ScriptEncodingException exception = Assert.ThrowsException<ScriptEncodingException>(() => ScriptTextFile.EncodeWindows1252("a\r\nb😀c", "x.txt"));

		Assert.AreEqual(2, exception.Line);
		Assert.AreEqual(2, exception.Character);
		Assert.AreEqual("😀", exception.Text);
		StringAssert.Contains(exception.Message, "U+1F600");
	}

	[TestMethod]
	[DataRow("a\r\nb\r\nX中", 3, 2)]
	[DataRow("a\nb\nX中", 3, 2)]
	[DataRow("a\rb\rX中", 3, 2)]
	[DataRow("中", 1, 1)]
	[DataRow("a\u0081", 1, 2)]
	[DataRow("a\u0085", 1, 2)]
	public void EncodeWindows1252_AnyLineTerminator_CountsLinesAndCharacters(string text, int line, int character)
	{
		ScriptEncodingException exception = Assert.ThrowsException<ScriptEncodingException>(() => ScriptTextFile.EncodeWindows1252(text, "x.txt"));

		Assert.AreEqual(line, exception.Line);
		Assert.AreEqual(character, exception.Character);
	}

	[TestMethod]
	public void EncodeWindows1252_EveryWindows1252Character_RoundTrips()
	{
		string text = ScriptEncodings.Windows1252.GetString(Enumerable.Range(0x20, 0xE0).Select(value => (byte)value).Where(value => value is not (0x81 or 0x8D or 0x8F or 0x90 or 0x9D)).ToArray());

		byte[] bytes = ScriptTextFile.EncodeWindows1252(text, "x.txt");

		Assert.AreEqual(text, ScriptEncodings.Windows1252.GetString(bytes));
	}

	[TestMethod]
	public void Read_InvalidUtf8_FallsBackToWindows1252()
	{
		string directory = CreateDirectory();

		try
		{
			string path = Path.Combine(directory, "a.txt");
			File.WriteAllBytes(path, [0x63, 0x61, 0x66, 0xE9]);

			Assert.AreEqual("café", ScriptTextFile.Read(path));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}
}
