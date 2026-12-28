using System.IO;
using System.Linq;
using System.Numerics;
using IrisScript;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Fog;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using IrisScriptDialect = TombLib.Scripting.IrisScript.IrisScriptDialect;

namespace TombLib.Tests.LevelData.Lighting;

/// <summary>The fog of a level in a <c>script.dat</c> that the script compiler of TombIDE makes (<see cref="LevelFogReader"/>), with the rules of the help of TRNG.</summary>
[TestClass]
public sealed class CompiledScriptFogTests
{
    [TestMethod]
    [DataRow("", "", 12, 20, null, DisplayName = "Nothing")]
    [DataRow("", "FogRange= 5, 15", 5, 15, null, DisplayName = "FogRange")]
    [DataRow("", "FogRange= -4, 9", -4, 9, null, DisplayName = "FogRange that begins behind the camera")]
    [DataRow("", "LevelFarView= 15", 12, 15, null, DisplayName = "LevelFarView below 20")]
    [DataRow("", "LevelFarView= 30", 12, 20, null, DisplayName = "LevelFarView above 20 without WorldFarView is ignored")]
    [DataRow("WorldFarView= 40", "LevelFarView= 30", 12, 30, null, DisplayName = "Both far views")]
    [DataRow("WorldFarView= 25", "LevelFarView= 30", 12, 25, null, DisplayName = "LevelFarView above WorldFarView is ignored")]
    [DataRow("WorldFarView= 40", "", 12, 40, null, DisplayName = "WorldFarView alone")]
    [DataRow("WorldFarView= 40", "LevelFarView= 30\r\nFogRange= 6, 18", 6, 18, null, DisplayName = "FogRange goes before the far views")]
    [DataRow("", "LevelFarView= 8", 8, 8, null, DisplayName = "A far view before the start of the fog")]
    [DataRow("", "ForceVolumetricFX= ENABLED", 12, 20, true, DisplayName = "Volumetric FX forced on")]
    [DataRow("", "ForceVolumetricFX= DISABLED\r\nFogRange= 3, 8", 3, 8, false, DisplayName = "Volumetric FX forced off")]
    public void TheScriptOfTrng(string options, string level, float start, float end, bool? forcesBulbs)
    {
        foreach ((string fog, Vector3? color) in new[] { ("", (Vector3?)null), ("FOG= 255, 128, 0", new Vector3(1.0f, 128.0f / 255.0f, 0.0f)) })
        {
            LevelFog found = Compile(IrisScriptDialect.Trng, TRVersion.Game.TRNG, options, fog + "\r\n" + level);

            Assert.AreEqual(LevelFogSource.Script, found.Source);
            Assert.AreEqual(color, found.Color);
            Assert.AreEqual((start, end), found.Range);
            Assert.AreEqual(forcesBulbs, found.ForcesBulbs);
        }
    }

    [TestMethod]
    public void TheScriptOfTr4()
    {
        Assert.AreEqual(new LevelFog { Source = LevelFogSource.Script }, Compile(IrisScriptDialect.Tr4, TRVersion.Game.TR4, "", ""));
        Assert.AreEqual(new LevelFog { Source = LevelFogSource.Script, Color = new Vector3(10.0f, 20.0f, 30.0f) / 255.0f }, Compile(IrisScriptDialect.Tr4, TRVersion.Game.TR4, "", "FOG= 10, 20, 30"));
    }

    [TestMethod]
    public void EachLevelHasItsOwnFog()
    {
        Assert.AreEqual((2.0f, 4.0f), Compile(IrisScriptDialect.Trng, TRVersion.Game.TRNG, "", "FogRange= 1, 3", "title").Range);
        Assert.AreEqual((1.0f, 3.0f), Compile(IrisScriptDialect.Trng, TRVersion.Game.TRNG, "", "FogRange= 1, 3", "FIRST").Range);
        Assert.AreEqual((7.0f, 9.0f), Compile(IrisScriptDialect.Trng, TRVersion.Game.TRNG, "", "FogRange= 1, 3", "second").Range);
        Assert.AreEqual(LevelFogSource.NoLevel, Compile(IrisScriptDialect.Trng, TRVersion.Game.TRNG, "", "", "third").Source);
    }

    [TestMethod]
    [DataRow("SnowBurnA")]
    [DataRow("Cave v1.2")]
    public void TheNameOfALevelCanHaveADot(string name)
        => Assert.AreEqual((1.0f, 3.0f), Compile(IrisScriptDialect.Trng, TRVersion.Game.TRNG, "", "FogRange= 1, 3", name, first: name).Range);

    // The first level gets the given lines. The title and the second one have a fog of their own, so that a mix-up shows.
    private static LevelFog Compile(IrisScriptDialect dialect, TRVersion.Game version, string options, string level, string name = "first", string first = "first")
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();

        try
        {
            string engine = Path.Combine(folder.FullName, "Engine");
            string scripts = Path.Combine(engine, "Script");
            bool isTrng = dialect == IrisScriptDialect.Trng;

            Directory.CreateDirectory(scripts);
            File.WriteAllText(Path.Combine(engine, "Objects.h"), string.Empty);
            File.WriteAllText(Path.Combine(scripts, "English.txt"), "[Strings]\r\nFirst Level\r\nSecond Level\r\n\r\n[PSXStrings]\r\nPSX Text\r\n\r\n[PCStrings]\r\nPC Text\r\n");
            File.WriteAllText(Path.Combine(scripts, "script.txt"), $"""
                [Language]
                File= 0,English.txt

                [Options]
                LoadSave= ENABLED
                {options}

                [Title]
                FOG= 1, 2, 3
                {(isTrng ? "FogRange= 2, 4" : string.Empty)}
                LoadCamera= 0,0,0,0,0,0,0
                Level= data\title,0

                [Level]
                Name= First Level
                Horizon= ENABLED
                Layer1= 128,96,64,7
                {level}
                LensFlare= 1,2,3,4,5,6
                Mirror= 4,$ff00
                UVRotate= 3
                LoadCamera= 0,0,0,0,0,0,0
                Puzzle= 1,First Level,0,0,0,0,0,0
                Level= data\{first},1

                [Level]
                Name= Second Level
                FOG= 7, 8, 9
                {(isTrng ? "FogRange= 7, 9" : string.Empty)}
                LoadCamera= 0,0,0,0,0,0,0
                Level= data\second,1
                """.Replace("\r\n", "\n").Replace("\n", "\r\n"));

            IrisScriptCompilerOptions compilerOptions = NgScripterOptionsBuilder.Create(engine, scripts, null, System.AppContext.BaseDirectory, new IrisScriptOptions { Dialect = dialect });
            CompileResult result = new IrisScriptCompiler().Compile(compilerOptions);

            Assert.IsTrue(result.Success, string.Join("\n", result.Diagnostics.Where(static diagnostic => diagnostic.IsError)));
            return LevelFogReader.Read(new LevelFogQuery(EngineSpec.Of(version).Fog, engine, engine, Path.Combine(engine, "data", name + ".tr4")));
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
