using System.Linq;
using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

/// <summary>The scanners of the scripts of the games: <see cref="Json5Scanner"/> and <see cref="LuaScanner"/>.</summary>
[TestClass]
public class ScriptScannerTests
{
    [TestMethod]
    public void Json5_KeepsTheValuesAndTheirPlaces()
    {
        const string text = "{ // a comment\n  fog_start: 12, 'color': [0, 0.5, 1.0,], /* another */ \"name\": 'a\\'b', }";
        Json5Node root = Json5Scanner.Parse(text)!;

        CollectionAssert.AreEqual(new[] { "fog_start", "color", "name" }, root.Members.Select(member => member.Name).ToArray());
        Assert.AreEqual("12", root.Find("fog_start")!.Value.Text);
        CollectionAssert.AreEqual(new[] { "0", "0.5", "1.0" }, root.Find("color")!.Value.Items.Select(item => item.Text).ToArray());

        Json5Node name = root.Find("name")!.Value;
        Assert.AreEqual("a'b", name.Text);
        Assert.AreEqual("'a\\'b'", text[name.Start..name.End]);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("{ a: 1")]
    [DataRow("{ a 1 }")]
    [DataRow("[ 'a")]
    public void Json5_GivesNothingForATextThatIsNoValue(string text)
        => Assert.IsNull(Json5Scanner.Parse(text));

    [TestMethod]
    public void Lua_GivesTheTokensWithoutTheComments()
    {
        const string text = "level.fog = Fog.new(12.5) -- a comment\n--[[ level.fog\n]] x = [[long]] y = 'C:\\\\a'";
        LuaToken[] tokens = [.. LuaScanner.Scan(text)];

        CollectionAssert.AreEqual(
            new[] { "level", ".", "fog", "=", "Fog", ".", "new", "(", "12.5", ")", "x", "=", "", "y", "=", "C:\\a" },
            tokens.Select(token => token.Text).ToArray());

        Assert.AreEqual(LuaTokenKind.Other, tokens[8].Kind);
        Assert.AreEqual(LuaTokenKind.String, tokens[^1].Kind);
        Assert.AreEqual("C:\\\\a", text[tokens[^1].Start..tokens[^1].End]);
    }
}
