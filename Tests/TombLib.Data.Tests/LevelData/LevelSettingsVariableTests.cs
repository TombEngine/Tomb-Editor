#nullable enable

using System.IO;
using TombLib.LevelData;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// The variables in the paths of a level, whose values can hold variables themselves.
/// </summary>
[TestClass]
public class LevelSettingsVariableTests
{
    [TestMethod]
    [DataRow(VariableType.GameDirectory)]
    [DataRow(VariableType.ScriptDirectory)]
    public void AGameFolderThatNamesItselfOrTheScriptFolder_KeepsTheVariable(VariableType variable)
    {
        string name = LevelSettings.VariableCreate(variable);
        var settings = new LevelSettings { LevelFilePath = Path.Combine(Path.GetTempPath(), "Level.prj2"), GameDirectory = name };

        StringAssert.Contains(settings.GetVariable(VariableType.GameDirectory), name);
        StringAssert.EndsWith(settings.GetVariable(VariableType.ScriptDirectory), "Scripts");
        StringAssert.Contains(settings.MakeAbsolute(settings.GameDirectory), name);
    }

    [TestMethod]
    public void TheScriptFolderIsInTheGameFolder()
    {
        string folder = Path.GetTempPath();
        var settings = new LevelSettings { LevelFilePath = Path.Combine(folder, "Level.prj2"), GameDirectory = LevelSettings.VariableCreate(VariableType.LevelDirectory) + Path.DirectorySeparatorChar + "game" };

        Assert.AreEqual(Path.Combine(folder, "game", "Scripts", "a.lua"), settings.MakeAbsolute(LevelSettings.VariableCreate(VariableType.ScriptDirectory) + Path.DirectorySeparatorChar + "a.lua"));
    }
}
