namespace TombEditor.Viewport;

/// <summary>A display option of the 3D view that changes what is seen in it.</summary>
public enum ViewOption
{
    /// <summary>Every room of the level is drawn.</summary>
    AllRooms,

    /// <summary>The rooms behind the portals of the selected room are drawn.</summary>
    Portals,

    /// <summary>Hidden rooms are drawn faded.</summary>
    HiddenRoomsFaded,

    /// <summary>Moveables are drawn.</summary>
    Moveables,

    /// <summary>Static meshes are drawn.</summary>
    Statics,

    /// <summary>Imported geometry is drawn.</summary>
    ImportedGeometry,

    /// <summary>The pointer picks nothing of the imported geometry.</summary>
    ImportedGeometryNotPicked,

    /// <summary>Lights, cameras, sinks, sound sources and the other objects without a mesh are drawn.</summary>
    OtherObjects,

    /// <summary>Ghost blocks are drawn.</summary>
    GhostBlocks,

    /// <summary>Volumes are drawn.</summary>
    Volumes,

    /// <summary>The horizon is drawn.</summary>
    Horizon,

    /// <summary>The lighting is drawn on white in place of the textures.</summary>
    LightingOnWhite,

    /// <summary>The transparent parts of textures are left out.</summary>
    TransparentFacesHidden,

    /// <summary>Slopes that Lara slides on are marked with their direction.</summary>
    SlideDirections,

    /// <summary>Illegal slopes are marked.</summary>
    IllegalSlopes,

    /// <summary>Cracks between rooms are marked.</summary>
    SeamCracks
}

/// <summary>Which camera the 3D view shows the level with.</summary>
public enum ViewCameraMode
{
    /// <summary>The camera that turns around a point.</summary>
    Orbit,

    /// <summary>The camera of the fly mode.</summary>
    Fly,

    /// <summary>The preview of a camera of the level.</summary>
    Preview
}
