using System.Numerics;
using System.Reflection;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Undo;

/// <summary>The undo step of a changed property brings back every value of the object that a command can change, and its redo the new ones.</summary>
[TestClass]
[DoNotParallelize]
public class ObjectPropertyUndoTests
{
    [TestMethod]
    public void TheColorOfARoomSprite_ComesBack()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        var sprite = new SpriteInstance { Sequence = 3, Frame = 1, Color = new Vector3(1.0f, 0.5f, 0.25f) };

        editor.SelectedRoom.AddObject(editor.Level, sprite);
        editor.UndoManager.PushObjectPropertyChanged(sprite);
        sprite.Color = new Vector3(0.1f, 0.2f, 0.3f);

        editor.UndoManager.Undo();

        Assert.AreEqual(new Vector3(1.0f, 0.5f, 0.25f), sprite.Color);

        editor.UndoManager.Redo();

        Assert.AreEqual(new Vector3(0.1f, 0.2f, 0.3f), sprite.Color);
    }

    [TestMethod]
    [DataRow(typeof(MoveableInstance), "WadObjectId Ocb Invisible ClearBody CodeBits Color")]
    [DataRow(typeof(StaticInstance), "WadObjectId Ocb Color")]
    [DataRow(typeof(SpriteInstance), "Sequence Frame Color")]
    [DataRow(typeof(FlybyCameraInstance), "Sequence Number Timer Flags Speed Fov Roll RotationX RotationY DofDistance DofRange DofStrength DofMode")]
    [DataRow(typeof(LightInstance), "Color Type Quality Intensity InnerRange OuterRange InnerAngle OuterAngle RotationX RotationY Enabled "
        + "IsObstructedByRoomGeometry IsDynamicallyUsed IsStaticallyUsed IsUsedForImportedGeometry CastDynamicShadows")]
    [DataRow(typeof(ImportedGeometryInstance), "Color Scale LightingModel SharpEdges Hidden UseAlphaTestInsteadOfAlphaBlend")]
    [DataRow(typeof(SinkInstance), "Strength")]
    [DataRow(typeof(SoundSourceInstance), "SoundId")]
    public void EveryValueOfAnObject_ComesBackAndGoesAgain(Type type, string propertyNames)
    {
        string[] properties = propertyNames.Split(' ');

        using Editor editor = UndoTestSupport.CreateEditor();
        PositionBasedObjectInstance instance = type == typeof(LightInstance) ? new LightInstance(LightType.Point)
            : type == typeof(FlybyCameraInstance) ? new FlybyCameraInstance(null)
            : (PositionBasedObjectInstance)Activator.CreateInstance(type)!;

        editor.SelectedRoom.AddObject(editor.Level, instance);

        object?[] before = Read(instance, properties);

        editor.UndoManager.PushObjectPropertyChanged(instance);

        foreach (PropertyInfo property in properties.Select(name => PropertyOf(instance, name)))
            property.SetValue(instance, OtherThan(property.GetValue(instance)));

        object?[] after = Read(instance, properties);

        for (int i = 0; i < properties.Length; i++)
            Assert.AreNotEqual(before[i], after[i], properties[i]);

        editor.UndoManager.Undo();
        CollectionAssert.AreEqual(before, Read(instance, properties));

        editor.UndoManager.Redo();
        CollectionAssert.AreEqual(after, Read(instance, properties));
    }

    private static object?[] Read(object instance, string[] properties)
        => [.. properties.Select(name => PropertyOf(instance, name).GetValue(instance))];

    private static PropertyInfo PropertyOf(object instance, string name)
        => instance.GetType().GetProperty(name) ?? throw new ArgumentException("There is no property " + name + ".", nameof(name));

    private static object OtherThan(object? value) => value switch
    {
        bool flag => !flag,
        byte number => (byte)(number + 1),
        short number => (short)(number + 1),
        ushort number => (ushort)(number + 1),
        int number => number + 1,
        float number => number + 0.25f,
        Vector3 color => color * 0.5f,
        WadMoveableId id => new WadMoveableId(id.TypeId + 1),
        WadStaticId id => new WadStaticId(id.TypeId + 1),
        Enum choice => Enum.GetValues(choice.GetType()).Cast<object>().First(other => !other.Equals(choice)),
        _ => throw new ArgumentException("No other value is known for " + value + ".", nameof(value))
    };
}
