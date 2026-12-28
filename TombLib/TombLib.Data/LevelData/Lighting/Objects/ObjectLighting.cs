#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The way in which a game lights its objects with the lights of the rooms.</summary>
public abstract class ObjectLighting
{
    /// <summary>
    /// Gets a value indicating whether the game also lights static meshes that are lit by normals and not merged. Without it the lights of the rooms do nothing for a static mesh.
    /// </summary>
    public virtual bool LightsStaticMeshes => false;

    /// <summary>Gets through how many portals a light reaches the objects of other rooms.</summary>
    public virtual int PortalsToNeighbors => 0;

    /// <summary>Picks the lights that light an object. An object looks the same while they, the ambient light and the object itself are the same.</summary>
    /// <param name="lights">The lights of the room in their order, with the fog bulbs, followed by those of its neighbors.</param>
    /// <param name="place">Where the object is.</param>
    /// <returns>The lights, with what the game reads of them.</returns>
    public abstract GameLight[] Choose(IReadOnlyList<GameLight> lights, in ObjectPlace place);

    /// <summary>Gives the light of one mesh of an object.</summary>
    /// <param name="ambientLight">The ambient light of the room.</param>
    /// <param name="chosen">The lights that light the object (<see cref="Choose"/>).</param>
    /// <param name="place">Where the object is.</param>
    /// <param name="meshOrigin">The origin of the mesh in the level.</param>
    public abstract IMeshLight OfMesh(Vector3 ambientLight, IReadOnlyList<GameLight> chosen, in ObjectPlace place, Vector3 meshOrigin);
}
