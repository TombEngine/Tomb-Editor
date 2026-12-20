using System.Text.Json;
using TombLib.Workbench.AgentBridge.Reference;

namespace TombLib.Workbench.Tests.AgentBridge.Reference;

[TestClass]
public class JsonSchemaOutlineTests
{
    [TestMethod]
    public void EveryFieldAtAnyDepthIsARow_NamedByItsPathThroughObjectsAndArrays()
    {
        IReadOnlyList<SchemaField> fields = Flatten("""
            {"type":"object","properties":{
              "room":{"type":"integer"},
              "area":{"type":["object","null"],"properties":{"x0":{"type":"integer"}}},
              "portals":{"type":"array","items":{"type":"object","properties":{"faces":{"type":"array","items":{"type":"array","items":{"type":"object","properties":{"u":{"type":"number"}}}}}}}}}}
            """);

        CollectionAssert.AreEqual(new[] { "room", "area", "area.x0", "portals", "portals[].faces", "portals[].faces[][].u" }, fields.Select(static field => field.Path).ToArray());
    }

    [TestMethod]
    public void ATypeThatMayBeNull_AnEnumAndAnArray_AreNamedInWords()
    {
        IReadOnlyList<SchemaField> fields = Flatten("""
            {"type":"object","properties":{
              "scriptId":{"type":["integer","null"]},
              "kind":{"enum":["point","spot",null]},
              "tags":{"type":"array","items":{"type":"string"}},
              "rooms":{"type":["array","null"],"items":{"type":["integer","null"]}},
              "free":{}}}
            """);

        Assert.AreEqual("integer or null", Type(fields, "scriptId"));
        Assert.AreEqual("one of: point, spot, null", Type(fields, "kind"));
        Assert.AreEqual("array of string", Type(fields, "tags"));
        Assert.AreEqual("array of (integer or null) or null", Type(fields, "rooms"), "The items may be null, and so may the array.");
        Assert.AreEqual("any", Type(fields, "free"));
    }

    [TestMethod]
    public void TheBoundsOfAValueAndOfAList_AreAddedToItsType()
    {
        IReadOnlyList<SchemaField> fields = Flatten("""
            {"type":"object","properties":{
              "offset":{"type":"integer","minimum":0},
              "count":{"type":"integer","minimum":1,"maximum":50},
              "ids":{"type":"array","items":{"type":"string"},"minItems":1,"maxItems":50},
              "title":{"type":"string","maxLength":100},
              "scale":{"type":"number","maximum":2.5}}}
            """);

        Assert.AreEqual("integer, at least 0", Type(fields, "offset"));
        Assert.AreEqual("integer, 1 to 50", Type(fields, "count"));
        Assert.AreEqual("array of string, 1 to 50 items", Type(fields, "ids"));
        Assert.AreEqual("string, at most 100 characters", Type(fields, "title"));
        Assert.AreEqual("number, at most 2.5", Type(fields, "scale"));
    }

    [TestMethod]
    public void AFieldIsRequiredOnlyByTheObjectThatHoldsIt()
    {
        IReadOnlyList<SchemaField> fields = Flatten("""
            {"type":"object","required":["room"],"properties":{
              "room":{"type":"integer"},
              "area":{"type":"object","required":["x0"],"properties":{"x0":{"type":"integer"},"room":{"type":"integer"}}}}}
            """);

        Assert.IsTrue(Field(fields, "room").IsRequired);
        Assert.IsFalse(Field(fields, "area").IsRequired);
        Assert.IsTrue(Field(fields, "area.x0").IsRequired);
        Assert.IsFalse(Field(fields, "area.room").IsRequired, "The name is required at the top, not in the area.");
    }

    [TestMethod]
    public void ADefaultIsKeptAsJson_ButANullDefaultMeansNone()
    {
        IReadOnlyList<SchemaField> fields = Flatten("""
            {"type":"object","properties":{
              "kind":{"type":"string","default":"frames"},
              "step":{"type":"integer","default":256},
              "seed":{"type":["integer","null"],"default":null},
              "room":{"type":"integer","description":"The slot of the room."}}}
            """);

        Assert.AreEqual("\"frames\"", Field(fields, "kind").Default);
        Assert.AreEqual("256", Field(fields, "step").Default);
        Assert.IsNull(Field(fields, "seed").Default);
        Assert.IsNull(Field(fields, "room").Default);
        Assert.AreEqual("The slot of the room.", Field(fields, "room").Description);
    }

    [TestMethod]
    public void AShapeThatRepeats_IsNamedByThePathItPointsTo_AndNotExpandedAgain()
    {
        IReadOnlyList<SchemaField> fields = Flatten("""
            {"type":"object","properties":{
              "wads":{"type":"array","items":{"type":"object","properties":{"path":{"type":"string"}}}},
              "soundCatalogs":{"type":"array","items":{"$ref":"#/properties/wads/items"}},
              "first":{"$ref":"#/properties/wads/items","description":"The first wad."}}}
            """);

        CollectionAssert.AreEqual(new[] { "wads", "wads[].path", "soundCatalogs", "first" }, fields.Select(static field => field.Path).ToArray());
        Assert.AreEqual("array of (same shape as wads[])", Type(fields, "soundCatalogs"));
        Assert.AreEqual("same shape as wads[]", Type(fields, "first"));
        Assert.AreEqual("The first wad.", Field(fields, "first").Description);
    }

    [TestMethod]
    public void APointerIsReadAsAPath_WithItsEscapes()
    {
        Assert.AreEqual("door.object.area", JsonSchemaOutline.DescribePointer("#/properties/door/properties/object/properties/area"));
        Assert.AreEqual("groups[].triggers[].object", JsonSchemaOutline.DescribePointer("#/properties/groups/items/properties/triggers/items/properties/object"));
        Assert.AreEqual("a/b.c~d", JsonSchemaOutline.DescribePointer("#/properties/a~1b/properties/c~0d"));
        Assert.AreEqual("the top level", JsonSchemaOutline.DescribePointer("#"));
    }

    [TestMethod]
    public void ASchemaWithoutPropertiesHasNoRows()
    {
        Assert.AreEqual(0, Flatten("""{"type":"object","additionalProperties":false}""").Count);
        Assert.AreEqual(0, Flatten("""{"type":"string"}""").Count);
    }

    private static IReadOnlyList<SchemaField> Flatten(string schema)
    {
        using var document = JsonDocument.Parse(schema);

        return JsonSchemaOutline.Flatten(document.RootElement);
    }

    private static SchemaField Field(IReadOnlyList<SchemaField> fields, string path)
        => fields.Single(field => field.Path == path);

    private static string Type(IReadOnlyList<SchemaField> fields, string path)
        => Field(fields, path).Type;
}
