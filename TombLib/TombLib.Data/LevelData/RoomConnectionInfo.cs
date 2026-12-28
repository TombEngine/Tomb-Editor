#nullable enable

namespace TombLib.LevelData;

/// <summary>How a sector is connected to the room behind the portal in its floor or in its ceiling (<see cref="PortalConnections"/>).</summary>
public struct RoomConnectionInfo
{
    /// <summary>Gets the portal, or <see langword="null"/> when there is no connection.</summary>
    public PortalInstance? Portal { get; }

    /// <summary>Gets where the floor and the ceiling of the two rooms meet, whatever the opacity of the portal is.</summary>
    public RoomConnectionType AnyType { get; }

    public RoomConnectionInfo(PortalInstance? portal, RoomConnectionType anyType)
    {
        Portal = portal;
        AnyType = anyType;
    }

    /// <summary>Gets how the sector visually appears regarding portals.</summary>
    public RoomConnectionType VisualType => (Portal?.HasTexturedFaces ?? true) ? RoomConnectionType.NoPortal : AnyType;

    /// <summary>Gets how the sector geometrically behaves regarding portals.</summary>
    public RoomConnectionType TraversableType => (Portal?.IsTraversable ?? false) ? AnyType : RoomConnectionType.NoPortal;

    /// <summary>Gets a value indicating whether only a triangle of the sector can be passed.</summary>
    public bool IsTriangularPortal => !(TraversableType == RoomConnectionType.FullPortal || TraversableType == RoomConnectionType.NoPortal);
}
