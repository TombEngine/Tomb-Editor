#nullable enable

namespace TombEditor.Commands.Seams;

/// <summary>The ids of the Queries that check the room geometry for seams and cracks. Each one reads the level and changes nothing.</summary>
public static class SeamCommandIds
{
    /// <summary>Lists the T-junctions of the room geometry (<see cref="SeamListArguments"/>, answering <see cref="SeamListResult"/>).</summary>
    public const string List = "seams.list";
}
