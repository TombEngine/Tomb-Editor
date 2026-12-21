using System.Reflection;
using System.Runtime.CompilerServices;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.Objects;

/// <summary>
/// The answer of <c>objects.get</c> (<see cref="ObjectDetailsResult"/>) compares by its values, its lists item by item, so the answer of an edit equals what <c>objects.get</c> reads after it.
/// </summary>
[TestClass]
public class ObjectDetailsResultTests
{
    [TestMethod]
    public void TheSameObjectReadTwiceIsEqual_AndADifferentItemOfAListMakesTheAnswersDiffer()
    {
        ObjectDetailsResult first = Read(luaValue: "1", triggerCodeBits: 31);
        ObjectDetailsResult again = Read(luaValue: "1", triggerCodeBits: 31);

        Assert.AreNotSame(first.TriggeredBy, again.TriggeredBy);
        Assert.AreNotSame(first.Item?.LuaProperties, again.Item?.LuaProperties);
        Assert.AreEqual(first, again);
        Assert.AreEqual(first.GetHashCode(), again.GetHashCode());

        Assert.AreNotEqual(first, Read(luaValue: "2", triggerCodeBits: 31), "A Lua property differs.");
        Assert.AreNotEqual(first, Read(luaValue: "1", triggerCodeBits: 1), "A trigger differs.");
    }

    [TestMethod]
    public void EveryMemberOfTheAnswerAndOfTheItemDetailsTakesPartInTheComparison()
    {
        // The two records compare by Equals methods of their own, so a member added later must be added there too: a copy with any one member changed must differ.
        ObjectDetailsResult answer = Read(luaValue: "1", triggerCodeBits: 31);

        AssertEveryMemberCounts(answer);
        AssertEveryMemberCounts(answer.Item!);
    }

    // Builds, for each parameter of the primary constructor of the record, a copy of the value with that member alone changed, and checks that the copy does not equal the value.
    private static void AssertEveryMemberCounts<T>(T value) where T : class
    {
        ConstructorInfo constructor = typeof(T).GetConstructors().MaxBy(static candidate => candidate.GetParameters().Length)!;
        ParameterInfo[] parameters = constructor.GetParameters();
        object?[] members = [.. parameters.Select(parameter => typeof(T).GetProperty(parameter.Name!)!.GetValue(value))];

        for (int i = 0; i < parameters.Length; i++)
        {
            object?[] changed = [.. members];
            changed[i] = Different(members[i], parameters[i].ParameterType);

            var copy = (T)constructor.Invoke(changed);
            Assert.IsFalse(value.Equals(copy), $"{typeof(T).Name}.{parameters[i].Name} is left out of the comparison.");
        }
    }

    // A value of the type that differs from the given one: null for a value that is set, a value for a null, an empty list for a list with items.
    private static object? Different(object? value, Type type)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            Assert.IsTrue(value is System.Collections.ICollection { Count: > 0 }, $"The list of type {type} needs an item in the fixture.");
            return Array.CreateInstance(type.GetGenericArguments()[0], 0);
        }

        if (Nullable.GetUnderlyingType(type) is { } underlying)
            return value is null ? Activator.CreateInstance(underlying) : null;

        if (!type.IsValueType)
            return value is null ? RuntimeHelpers.GetUninitializedObject(type) : null;

        return value switch
        {
            uint number => number + 1,
            short number => (short)(number + 1),
            int number => number + 1,
            bool flag => !flag,
            _ => throw new AssertFailedException($"No different value for a member of type {type}; extend the test.")
        };
    }

    // A door with a Lua property and a switch that points at it, each list made anew, as each read of the object makes them.
    private static ObjectDetailsResult Read(string luaValue, int triggerCodeBits)
    {
        var door = new ObjectSummary(0, 3, "moveable", "Door", null, null, 12, "door_main", false);
        var item = new ItemDetails(10, "DOOR_TYPE1", 7, true, false, 3, [new LuaPropertyValue("speed", luaValue)], null);
        var trigger = new TriggerDetails(TriggerType.Switch, TriggerTargetType.Object, null, null, null, null, false, triggerCodeBits);
        TriggerEntry[] triggeredBy = [new TriggerEntry(new ObjectSummary(0, 5, "trigger", "Switch trigger", null, null, null, null, false), "objects-0", trigger)];

        return new ObjectDetailsResult(door, "objects-0", "state-0", null, null, null, null, item, null, null, null, null, null, null, null, null, null, null, null, null, triggeredBy);
    }
}
