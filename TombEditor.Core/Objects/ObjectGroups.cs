using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>The rule for the objects that the user selects together.</summary>
public static class ObjectGroups
{
    /// <summary>Adds an object to the selected ones, or takes it out when it is one of them.</summary>
    /// <param name="selected">The selected object or group, or <see langword="null"/> for none.</param>
    /// <param name="instance">The object, which is no group.</param>
    /// <returns>
    /// What is selected then: a new group, the object that is left alone, or <see langword="null"/>. An object without a position, such as a trigger, is not selected together with others: the
    /// added object takes its place.
    /// </returns>
    public static PositionBasedObjectInstance? Toggle(ObjectInstance? selected, PositionBasedObjectInstance instance)
    {
        if (selected is not PositionBasedObjectInstance positioned)
            return instance;

        ObjectGroup group = positioned is ObjectGroup existing ? new(existing) : new(positioned);

        group.AddOrRemove(instance);

        return group.Count() > 1 ? group : group.FirstOrDefault();
    }
}
