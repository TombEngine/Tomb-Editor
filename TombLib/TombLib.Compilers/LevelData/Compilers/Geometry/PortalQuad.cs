#nullable enable

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// One compiled portal of a room: four corners and a normal, as the engines read them. X and Z are world units from the corner of the room, Y is the
/// world height with Y pointing down. The normal points into the room that owns the portal. The engines draw the room beyond only when the portal faces the
/// camera (the sign of the dot product of the normal and the vector between the camera and the first corner) and clip it to the screen rectangle of the
/// four corners.
/// </summary>
/// <param name="Vertices">The four corners, in the order the engines read them.</param>
/// <param name="Normal">The normal, as short as whole numbers allow.</param>
internal readonly record struct PortalQuad(VectorInt3[] Vertices, VectorInt3 Normal);
