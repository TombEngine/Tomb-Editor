using System.Reflection;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Instances;

/// <summary>
/// The default scale and size that Reset scale restores (<see cref="IScaleable.DefaultScale"/>, <see cref="ISizeable.DefaultSize"/>) are the scale and size that a new object has,
/// so a reset object looks as it did when it was placed.
/// </summary>
[TestClass]
public class ScaleDefaultsTests
{
    [TestMethod]
    public void ANewScaleableObjectHasItsDefaultScale()
    {
        Type[] types = PlaceableTypesOf(typeof(IScaleable));

        Assert.IsTrue(types.Contains(typeof(SphereVolumeInstance)), "The sphere volume is scaleable.");

        foreach (Type type in types)
        {
            var instance = (IScaleable?)Activator.CreateInstance(type);

            Assert.IsNotNull(instance, type.Name);

            Assert.AreEqual(instance.Scale, instance.DefaultScale, type.Name);
        }
    }

    [TestMethod]
    public void ANewSizeableObjectHasItsDefaultSize()
    {
        Type[] types = PlaceableTypesOf(typeof(ISizeable));

        Assert.IsTrue(types.Contains(typeof(BoxVolumeInstance)), "The box volume is sizeable.");

        foreach (Type type in types)
        {
            var instance = (ISizeable?)Activator.CreateInstance(type);

            Assert.IsNotNull(instance, type.Name);

            Assert.AreEqual(instance.Size, instance.DefaultSize, type.Name);
        }
    }

    // The object types of the level model that implement the interface and that the editor creates with their parameterless constructor.
    private static Type[] PlaceableTypesOf(Type contract)
        => [.. typeof(ObjectInstance).Assembly.GetTypes().Where(type => contract.IsAssignableFrom(type) && type.IsClass && !type.IsAbstract && type.GetConstructor(BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes) is not null)];
}
