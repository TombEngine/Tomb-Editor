using System.Collections;
using System.Numerics;
using TombLib.LevelData;

namespace TombLib.Data.Tests.LevelData;

[TestClass]
public class RoomPropertiesTests
{
    [TestMethod]
    public void CopyFrom_TakesOverEveryValue_AndSharesNoList()
    {
        var source = new RoomProperties();
        var copy = new RoomProperties();

        foreach (var property in typeof(RoomProperties).GetProperties())
        {
            object? before = property.GetValue(source);

            property.SetValue(source, before switch
            {
                bool flag => !flag,
                byte number => (byte)(number + 1),
                Vector3 light => light + Vector3.One,
                Enum choice => Enum.GetValues(choice.GetType()).Cast<object>().Last(),
                List<string> => new List<string> { "dark" },
                _ => throw new AssertFailedException($"The test has no other value for {property.Name}.")
            });

            Assert.AreNotEqual(before, property.GetValue(source), property.Name);
        }

        copy.CopyFrom(source);

        foreach (var property in typeof(RoomProperties).GetProperties())
        {
            if (property.GetValue(source) is IList list)
                CollectionAssert.AreEqual(list, (IList?)property.GetValue(copy), property.Name);
            else
                Assert.AreEqual(property.GetValue(source), property.GetValue(copy), property.Name);
        }

        Assert.AreNotSame(source.Tags, copy.Tags);
    }
}
