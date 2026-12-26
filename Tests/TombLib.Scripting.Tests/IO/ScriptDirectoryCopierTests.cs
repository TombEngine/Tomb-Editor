using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.Tests.IO;

/// <summary>
/// Direct tests for <see cref="ScriptDirectoryCopier"/> path mapping, backup
/// skipping, callback routing, and target clearing.
/// </summary>
[TestClass]
public class ScriptDirectoryCopierTests
{
	[TestMethod]
	public void CopyScriptDirectory_FlatFiles_AreCopiedToTarget()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(source);
			File.WriteAllText(Path.Combine(source, "a.txt"), "A");
			File.WriteAllText(Path.Combine(source, "b.txt"), "B");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.AreEqual("A", File.ReadAllText(Path.Combine(target, "a.txt")));
			Assert.AreEqual("B", File.ReadAllText(Path.Combine(target, "b.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_NestedDirectories_PreserveRelativeLayout()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(Path.Combine(source, "sub", "inner"));
			File.WriteAllText(Path.Combine(source, "sub", "inner", "c.txt"), "C");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, "sub", "inner", "c.txt")));
			Assert.AreEqual("C", File.ReadAllText(Path.Combine(target, "sub", "inner", "c.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_NestedFolderMatchingSourceName_DoesNotDoubleReplace()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "scripts");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(Path.Combine(source, "scripts"));
			File.WriteAllText(Path.Combine(source, "scripts", "foo.txt"), "F");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, "scripts", "foo.txt")));
			Assert.IsFalse(File.Exists(Path.Combine(target, "target", "foo.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_BackupFiles_AreSkipped()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(source);
			File.WriteAllText(Path.Combine(source, "data.txt"), "D");
			File.WriteAllText(Path.Combine(source, "data.txt.backup"), "backup");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, "data.txt")));
			Assert.IsFalse(File.Exists(Path.Combine(target, "data.txt.backup")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_CopyFileCallback_ReceivesMappedPaths()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(Path.Combine(source, "sub"));
			File.WriteAllText(Path.Combine(source, "root.txt"), "R");
			File.WriteAllText(Path.Combine(source, "sub", "nested.txt"), "N");

			var pairs = new List<(string Source, string Target)>();
			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false,
				(sourcePath, targetPath) => pairs.Add((sourcePath, targetPath)));

			Assert.AreEqual(2, pairs.Count);
			Assert.IsTrue(pairs.Any(pair => pair.Target == Path.Combine(target, "root.txt")));
			Assert.IsTrue(pairs.Any(pair => pair.Target == Path.Combine(target, "sub", "nested.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_ClearTarget_RemovesExistingContents()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(source);
			Directory.CreateDirectory(target);
			File.WriteAllText(Path.Combine(source, "new.txt"), "new");
			File.WriteAllText(Path.Combine(target, "stale.txt"), "stale");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: true);

			Assert.IsTrue(File.Exists(Path.Combine(target, "new.txt")));
			Assert.IsFalse(File.Exists(Path.Combine(target, "stale.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_NoClearTarget_KeepsExistingContents()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(source);
			Directory.CreateDirectory(target);
			File.WriteAllText(Path.Combine(source, "new.txt"), "new");
			File.WriteAllText(Path.Combine(target, "kept.txt"), "kept");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, "new.txt")));
			Assert.IsTrue(File.Exists(Path.Combine(target, "kept.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_ScriptFolderThatIsTheProjectRoot_IsCopiedWithoutTheStateFolder()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			// The script folder is the project root: it holds the scripts and the machine-local .tide state folder.
			string source = Path.Combine(baseDirectory, "project");
			string target = Path.Combine(baseDirectory, "staging");
			Directory.CreateDirectory(Path.Combine(source, ".tide", "state", "deep"));
			Directory.CreateDirectory(Path.Combine(source, "Includes"));
			File.WriteAllText(Path.Combine(source, "script.txt"), "S");
			File.WriteAllText(Path.Combine(source, "Includes", "inc.txt"), "I");
			File.WriteAllText(Path.Combine(source, ".tide", "settings.json"), "{}");
			File.WriteAllText(Path.Combine(source, ".tide", "state", "tabs.json"), "[]");
			File.WriteAllText(Path.Combine(source, ".tide", "state", "deep", "x.json"), "[]");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: true);

			Assert.AreEqual("S", File.ReadAllText(Path.Combine(target, "script.txt")));
			Assert.AreEqual("I", File.ReadAllText(Path.Combine(target, "Includes", "inc.txt")));
			Assert.IsFalse(Directory.Exists(Path.Combine(target, ".tide")), "The .tide folder must not be created in the staging folder.");
			Assert.AreEqual(2, Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length);
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	[DataRow(".tide")]
	[DataRow(".TIDE")]
	[DataRow(".Tide")]
	public void CopyScriptDirectory_StateFolderInAnyCase_IsSkipped(string folderName)
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(Path.Combine(source, folderName));
			File.WriteAllText(Path.Combine(source, folderName, "state.json"), "{}");
			File.WriteAllText(Path.Combine(source, "script.txt"), "S");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, "script.txt")));
			Assert.IsFalse(Directory.Exists(Path.Combine(target, folderName)));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_NestedStateFolder_IsSkipped()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(Path.Combine(source, "Scripts", ".tide"));
			File.WriteAllText(Path.Combine(source, "Scripts", ".tide", "state.json"), "{}");
			File.WriteAllText(Path.Combine(source, "Scripts", "a.txt"), "A");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, "Scripts", "a.txt")));
			Assert.IsFalse(Directory.Exists(Path.Combine(target, "Scripts", ".tide")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_NamesThatOnlyLookLikeTheStateFolder_AreCopied()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(Path.Combine(source, ".tidex"));
			Directory.CreateDirectory(Path.Combine(source, "tide"));
			File.WriteAllText(Path.Combine(source, ".tidex", "a.txt"), "1");
			File.WriteAllText(Path.Combine(source, "tide", "b.txt"), "2");
			File.WriteAllText(Path.Combine(source, ".tide.txt"), "3");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, ".tidex", "a.txt")));
			Assert.IsTrue(File.Exists(Path.Combine(target, "tide", "b.txt")));
			Assert.IsTrue(File.Exists(Path.Combine(target, ".tide.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_SourceUnderAFolderNamedTide_IsCopiedCompletely()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			// A project stored below a folder that is named .tide keeps all its files: only segments below the source count.
			string source = Path.Combine(baseDirectory, ".tide", "project");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(source);
			File.WriteAllText(Path.Combine(source, "script.txt"), "S");

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false);

			Assert.IsTrue(File.Exists(Path.Combine(target, "script.txt")));
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	[TestMethod]
	public void CopyScriptDirectory_StateFolderFiles_NeverReachTheCopyCallback()
	{
		string baseDirectory = CreateTempDirectory();

		try
		{
			string source = Path.Combine(baseDirectory, "source");
			string target = Path.Combine(baseDirectory, "target");
			Directory.CreateDirectory(Path.Combine(source, ".tide"));
			File.WriteAllText(Path.Combine(source, ".tide", "settings.json"), "{}");
			File.WriteAllText(Path.Combine(source, "script.txt"), "S");
			var copied = new List<string>();

			ScriptDirectoryCopier.CopyScriptDirectory(source, target, clearTarget: false, (from, to) =>
			{
				copied.Add(Path.GetFileName(from));
				File.Copy(from, to, true);
			});

			CollectionAssert.AreEqual(new[] { "script.txt" }, copied);
		}
		finally
		{
			Directory.Delete(baseDirectory, recursive: true);
		}
	}

	private static string CreateTempDirectory()
	{
		string path = Path.Combine(Path.GetTempPath(), "ScriptDirectoryCopierTests_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(path);
		return path;
	}
}
