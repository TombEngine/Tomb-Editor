using TombLib.NG;

namespace TombLib.Data.Tests.NG;

/// <summary>
/// The line of a trigger in a TRNG script, as the trigger window exports it and as people have it in their <c>TriggerGroup</c> commands.
/// </summary>
[TestClass]
public sealed class ScriptTriggerLineTests
{
    [TestMethod]
    [DataRow("$2000,96,$0305")]
    [DataRow(" $2000 , 96 , 773 ")]
    [DataRow("8192, $60, $305")]
    [DataRow("TGROUP_ELSE + $2000, 96, $0305")]
    [DataRow("tgroup_else+$2000, 96, $0305")]
    [DataRow("$2000 + TGROUP_ELSE + TGROUP_SINGLE_SHOT, 96, $0305")]
    [DataRow("TGROUP_NOT + TGROUP_USE_FOUND_ITEM_INDEX + $2000, 96, $0305")]
    [DataRow("$40 + $2000, 96, $0305")]
    [DataRow("$2040, 96, $0305")]
    [DataRow("+ $2000, 96, $0305")]
    [DataRow("TGROUP_ELSE + $2000, 96, $0305, >")]
    [DataRow("TGROUP_ELSE + $2000, 96, $0305   ; Lara. Disarm Lara, in a way")]
    [DataRow("$2000, 96, $0305, > ; and on")]
    [DataRow(", $2000, 96, $0305,")]
    [DataRow("; $2000,96,$0305")]
    [DataRow("$2000, +96, +773")]
    public void AFlagOfTheGroup_IsNoPartOfTheTrigger(string text)
    {
        Assert.IsTrue(ScriptTriggerLine.TryParse(text, out ScriptTriggerLine line));
        Assert.AreEqual(new ScriptTriggerLine(null, 0x2000, 96, 0x0305), line);
    }

    [TestMethod]
    [DataRow("$0C9000,12,$0021", 12, 0x9000)]
    [DataRow("TGROUP_OR + $0C9000, 12, $0021", 12, 0x9000)]
    [DataRow("$0C8020 + TGROUP_ELSE, 12, $0021", 12, 0x8000)]
    public void TheNumberOfAPlugin_StandsBeforeTheType(string text, int plugin, int type)
    {
        Assert.IsTrue(ScriptTriggerLine.TryParse(text, out ScriptTriggerLine line));
        Assert.AreEqual(new ScriptTriggerLine((ushort)plugin, (ushort)type, 12, 0x21), line);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(";")]
    [DataRow("$2000")]
    [DataRow("$2000, 96")]
    [DataRow("$2000, 96, $0, $2000, 97, $0", DisplayName = "Two triggers")]
    [DataRow("$2000, 96, ")]
    [DataRow("$2000, 96, $12345")]
    [DataRow("$2000, -1, 0")]
    [DataRow("ELSE + $2000, 96, 0")]
    [DataRow("$2G00, 96, 0")]
    [DataRow("$XY2000, 96, 0")]
    [DataRow("$012000 + $012000, 96, 0")]
    public void AnythingElse_IsNoTrigger(string text)
        => Assert.IsFalse(ScriptTriggerLine.TryParse(text, out _));
}
