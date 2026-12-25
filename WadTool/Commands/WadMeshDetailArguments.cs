#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;

namespace WadTool.Commands;

/// <summary>A point in the space of a mesh, or a direction.</summary>
/// <param name="X">The X coordinate.</param>
/// <param name="Y">The Y coordinate.</param>
/// <param name="Z">The Z coordinate.</param>
public sealed record PointValue(
    [property: Description("The X coordinate.")] float X,
    [property: Description("The Y coordinate; a larger number is higher.")] float Y,
    [property: Description("The Z coordinate.")] float Z);

/// <summary>A bounding sphere.</summary>
/// <param name="X">The center on X.</param>
/// <param name="Y">The center on Y.</param>
/// <param name="Z">The center on Z.</param>
/// <param name="Radius">The radius.</param>
public sealed record SphereValue(
    [property: Description("The center on X, in world units (1024 per sector) from the origin of the mesh.")] float X,
    [property: Description("The center on Y, in world units.")] float Y,
    [property: Description("The center on Z, in world units.")] float Z,
    [property: Description("The radius, in world units.")] float Radius);

/// <summary>A corner of a face on its texture.</summary>
/// <param name="X">The distance from the left edge.</param>
/// <param name="Y">The distance from the top edge.</param>
public sealed record TextureCorner(
    [property: Description("The distance from the left edge of the texture, in pixels.")] float X,
    [property: Description("The distance from the top edge of the texture, in pixels.")] float Y);

/// <summary>The arguments of <c>mesh.getFaces</c>.</summary>
/// <param name="Id">The object.</param>
/// <param name="Bone">The bone of a moveable.</param>
/// <param name="Skin">Whether the skin of a moveable is meant.</param>
/// <param name="Area">The wad of the object.</param>
/// <param name="Texture">Only the faces with this texture.</param>
/// <param name="BlendMode">Only the faces with this blend mode.</param>
/// <param name="DoubleSided">Only the double-sided, or only the other faces.</param>
/// <param name="Shiny">Only the faces with a sheen, or only the others.</param>
/// <param name="Within">Only the faces inside this box.</param>
/// <param name="Offset">How many matching faces to skip.</param>
/// <param name="Limit">The most faces to answer.</param>
public sealed record GetFacesArguments(
    [property: Description("The moveable or the static that has the mesh.")] WadObjectIdArgument Id,
    [property: Description("For a moveable, the index of the bone whose mesh is read, as object.get lists the bones; leave it out for a static and for the skin.")] int? Bone = null,
    [property: Description("Whether the skin of the moveable is read instead of the mesh of a bone.")] bool Skin = false,
    [property: Description("The wad that holds the object: destination (the default) or source.")] string? Area = null,
    [property: Description("Only the faces that show this texture, by its index in textures.list for the object.")] int? Texture = null,
    [property: Description("Only the faces with this blend mode.")] BlendMode? BlendMode = null,
    [property: Description("Only the double-sided faces (true) or only the others (false).")] bool? DoubleSided = null,
    [property: Description("Only the faces with a shine above 0 (true) or only the others (false).")] bool? Shiny = null,
    [property: Description("Only the faces whose corners all lie in this box, in world units of the mesh.")] BoxValue? Within = null,
    [property: Description("How many matching faces to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its faces.")] int Offset = 0,
    [property: Description("The most faces to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>A face of a mesh.</summary>
/// <param name="Index">The index of the face.</param>
/// <param name="Vertices">The vertices of its corners.</param>
/// <param name="Texture">The index of its texture.</param>
/// <param name="Corners">Its corners on the texture.</param>
/// <param name="DoubleSided">Whether it is drawn from both sides.</param>
/// <param name="BlendMode">Its blend mode.</param>
/// <param name="Shine">Its sheen.</param>
/// <param name="Center">The middle of its corners.</param>
/// <param name="Normal">The direction that it faces.</param>
public sealed record FaceInfo(
    [property: Description("The index of the face, which mesh.setFaces takes.")] int Index,
    [property: Description("The vertices of its corners, three for a triangle and four for a quad.")] IReadOnlyList<int> Vertices,
    [property: Description("The index of its texture in textures.list for the object, or null when it has none.")] int? Texture,
    [property: Description("Its corners on the texture, in the order of the vertices.")] IReadOnlyList<TextureCorner> Corners,
    [property: Description("Whether it is drawn from both sides.")] bool DoubleSided,
    [property: Description("Its blend mode.")] BlendMode BlendMode,
    [property: Description("Its shine, from 0 (none) to 63.")] int Shine,
    [property: Description("The middle of its corners, in world units.")] PointValue Center,
    [property: Description("The direction that it faces, of length 1; zero for a face without an area.")] PointValue Normal);

/// <summary>What <c>mesh.getFaces</c> answers: one page of the faces that match the filters.</summary>
/// <param name="Area">The wad of the object.</param>
/// <param name="Fingerprint">The fingerprint of the mesh.</param>
/// <param name="TexturesFingerprint">The fingerprint of the texture list of the object.</param>
/// <param name="Faces">The faces.</param>
/// <param name="Total">The number of faces of the mesh.</param>
/// <param name="Matches">The number of faces that match.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of matching faces after the page.</param>
public sealed record FacePage(
    [property: Description("The wad of the object: destination or source.")] string Area,
    [property: Description("The fingerprint of the mesh, which the commands that change it take.")] string Fingerprint,
    [property: Description("The fingerprint of textures.list for the object, which the texture indices belong to.")] string TexturesFingerprint,
    [property: Description("The faces of this page, in the order of their indices.")] IReadOnlyList<FaceInfo> Faces,
    [property: Description("The number of faces of the mesh, whatever the filters.")] int Total,
    [property: Description("The number of faces that match the filters, on all pages.")] int Matches,
    [property: Description("The position of the first face of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching faces after this page; ask again with a larger offset to read them.")] int Remaining);

/// <summary>The texture that <c>mesh.setFaces</c> puts on faces: a texture of an object, or an image file.</summary>
/// <param name="From">The object that uses the texture, or <see langword="null"/> for the object that is edited.</param>
/// <param name="Area">The wad of that object.</param>
/// <param name="Index">The index of the texture of the object.</param>
/// <param name="Fingerprint">The fingerprint of the texture list that the index belongs to.</param>
/// <param name="Path">The image file.</param>
/// <param name="Rectangle">The rectangle of the texture, or <see langword="null"/> for all of it.</param>
/// <param name="QuarterTurns">How many quarter turns the rectangle is turned.</param>
/// <param name="Mirror">Whether the rectangle is mirrored.</param>
public sealed record FaceTexture(
    [property: Description("The object whose textures.list the index belongs to; without it the object that is edited.")] WadObjectIdArgument? From = null,
    [property: Description("The wad that holds that object: destination (the default) or source.")] string? Area = null,
    [property: Description("The index of the texture in textures.list for that object. Give either index or path.")] int? Index = null,
    [property: Description("The fingerprint that textures.list answered for that object. With it the command is refused when the textures changed since.")] string? Fingerprint = null,
    [property: Description("The full path of an image to put into the wad (.png, .tga, .bmp, .jpg), at most 2048 by 2048 pixels; magenta (255, 0, 255) becomes transparent.")] string? Path = null,
    [property: Description("The rectangle of the texture that each face shows; without it the whole texture.")] PixelRectangle? Rectangle = null,
    [property: Description("How many quarter turns the rectangle is turned on the face, as Rotate texture turns it; 0 by default.")] int QuarterTurns = 0,
    [property: Description("Whether the rectangle is mirrored on the face, before it is turned.")] bool Mirror = false);

/// <summary>A rectangle of a texture.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public sealed record PixelRectangle(
    [property: Description("The left edge, in pixels from the left of the texture.")] int X,
    [property: Description("The top edge, in pixels from the top of the texture.")] int Y,
    [property: Description("The width, in pixels.")] int Width,
    [property: Description("The height, in pixels.")] int Height);

/// <summary>The arguments of <c>mesh.setFaces</c>.</summary>
/// <param name="Id">The object of the destination wad.</param>
/// <param name="Bone">The bone of a moveable.</param>
/// <param name="Skin">Whether the skin of a moveable is meant.</param>
/// <param name="Faces">The faces.</param>
/// <param name="All">Whether every face is changed.</param>
/// <param name="Texture">The texture.</param>
/// <param name="DoubleSided">Whether the faces are drawn from both sides.</param>
/// <param name="BlendMode">The blend mode.</param>
/// <param name="Shine">The sheen.</param>
/// <param name="Fingerprint">The fingerprint of the mesh.</param>
public sealed record SetFacesArguments(
    [property: Description("The moveable or the static of the destination wad that has the mesh.")] WadObjectIdArgument Id,
    [property: Description("For a moveable, the index of the bone whose mesh is changed; leave it out for a static and for the skin.")] int? Bone = null,
    [property: Description("Whether the skin of the moveable is changed instead of the mesh of a bone.")] bool Skin = false,
    [property: Description("The indices of the faces, as mesh.getFaces gives them. Give either faces or all.")] IReadOnlyList<int>? Faces = null,
    [property: Description("Whether every face of the mesh is changed.")] bool All = false,
    [property: Description("The texture that each of the faces gets; without it they keep theirs. A triangle shows the first three corners of the rectangle.")] FaceTexture? Texture = null,
    [property: Description("Whether the faces are drawn from both sides; without it each keeps its value.")] bool? DoubleSided = null,
    [property: Description("The blend mode: normal and additive in every wad, subtract, exclude, screen and lighten too in those of TR4, TRNG and Tomb Engine, alphaTest and distortion only in those of Tomb Engine. The others are refused. For a half-transparent texture take normal: the compiler blends by the alpha of the texture in Tomb Engine. Without it each face keeps its mode.")] BlendMode? BlendMode = null,
    [property: Description("The shine, from 0 (none) to 63; without it each face keeps its value.")] int? Shine = null,
    [property: Description("The fingerprint that mesh.getFaces answered. With it the command is refused when the mesh changed since, because the indices may name other faces.")] string? Fingerprint = null);

/// <summary>What the commands that change a mesh answer.</summary>
/// <param name="Changed">Whether something changed.</param>
/// <param name="ChangedFaces">The number of faces that changed.</param>
/// <param name="Fingerprint">The new fingerprint of the mesh.</param>
/// <param name="Mesh">The mesh.</param>
public sealed record MeshEditResult(
    [property: Description("Whether something changed; false when the mesh had the values already, and then there is no undo step.")] bool Changed,
    [property: Description("The number of faces that mesh.setFaces changed; 0 for the other commands.")] int ChangedFaces,
    [property: Description("The fingerprint of the mesh after the change, for the next command.")] string Fingerprint,
    [property: Description("The mesh after the change.")] MeshSummary Mesh) : WadEditAnswer;

/// <summary>The arguments of <c>mesh.getVertices</c>.</summary>
/// <param name="Id">The object.</param>
/// <param name="Bone">The bone of a moveable.</param>
/// <param name="Skin">Whether the skin of a moveable is meant.</param>
/// <param name="Area">The wad of the object.</param>
/// <param name="Within">Only the vertices inside this box.</param>
/// <param name="WeightedTo">Only the vertices that this bone moves.</param>
/// <param name="Offset">How many matching vertices to skip.</param>
/// <param name="Limit">The most vertices to answer.</param>
public sealed record GetVerticesArguments(
    [property: Description("The moveable or the static that has the mesh.")] WadObjectIdArgument Id,
    [property: Description("For a moveable, the index of the bone whose mesh is read, as object.get lists the bones; leave it out for a static and for the skin.")] int? Bone = null,
    [property: Description("Whether the skin of the moveable is read instead of the mesh of a bone.")] bool Skin = false,
    [property: Description("The wad that holds the object: destination (the default) or source.")] string? Area = null,
    [property: Description("Only the vertices in this box, in world units of the mesh.")] BoxValue? Within = null,
    [property: Description("Only the vertices that have a weight of this bone.")] int? WeightedTo = null,
    [property: Description("How many matching vertices to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its vertices.")] int Offset = 0,
    [property: Description("The most vertices to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>A shade of a vertex.</summary>
/// <param name="Red">The red channel.</param>
/// <param name="Green">The green channel.</param>
/// <param name="Blue">The blue channel.</param>
public sealed record ShadeValue(
    [property: Description("The red channel, from 0 (dark) to 1 (bright).")] float Red,
    [property: Description("The green channel, from 0 to 1.")] float Green,
    [property: Description("The blue channel, from 0 to 1. The classic games draw the brightness only.")] float Blue);

/// <summary>A bone that moves a vertex.</summary>
/// <param name="Bone">The index of the bone.</param>
/// <param name="Weight">How much the vertex follows it.</param>
public sealed record BoneWeight(
    [property: Description("The index of the bone, as object.get lists the bones.")] int Bone,
    [property: Description("How much the vertex follows the bone, above 0 and at most 1; the weights of a vertex add up to 1.")] float Weight);

/// <summary>A vertex of a mesh.</summary>
/// <param name="Index">The index of the vertex.</param>
/// <param name="Position">Its position.</param>
/// <param name="Normal">Its normal.</param>
/// <param name="Shade">Its shade.</param>
/// <param name="Glow">The strength of its glow effect.</param>
/// <param name="Move">The strength of its move effect.</param>
/// <param name="Weights">The bones that move it.</param>
public sealed record VertexInfo(
    [property: Description("The index of the vertex, which mesh.setVertices takes.")] int Index,
    [property: Description("Its position, in world units from the origin of the mesh.")] PointValue Position,
    [property: Description("Its normal, the direction that it faces for the light, or null when the mesh has none or the wad holds no valid number for it; zero when no face with an area uses the vertex.")] PointValue? Normal,
    [property: Description("Its shade, or null when the mesh has none.")] ShadeValue? Shade,
    [property: Description("The strength of its glow effect, from 0 to 63.")] int Glow,
    [property: Description("The strength of its move effect, from 0 to 63.")] int Move,
    [property: Description("The bones that move it (Tomb Engine); empty when it has no weights.")] IReadOnlyList<BoneWeight> Weights);

/// <summary>What <c>mesh.getVertices</c> answers: one page of the vertices that match the filters.</summary>
/// <param name="Area">The wad of the object.</param>
/// <param name="Fingerprint">The fingerprint of the mesh.</param>
/// <param name="Vertices">The vertices.</param>
/// <param name="Total">The number of vertices of the mesh.</param>
/// <param name="Matches">The number of vertices that match.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of matching vertices after the page.</param>
public sealed record VertexPage(
    [property: Description("The wad of the object: destination or source.")] string Area,
    [property: Description("The fingerprint of the mesh, which the commands that change it take.")] string Fingerprint,
    [property: Description("The vertices of this page, in the order of their indices.")] IReadOnlyList<VertexInfo> Vertices,
    [property: Description("The number of vertices of the mesh, whatever the filters.")] int Total,
    [property: Description("The number of vertices that match the filters, on all pages.")] int Matches,
    [property: Description("The position of the first vertex of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching vertices after this page; ask again with a larger offset to read them.")] int Remaining);

/// <summary>The arguments of <c>mesh.setVertices</c>.</summary>
/// <param name="Id">The object of the destination wad.</param>
/// <param name="Bone">The bone of a moveable.</param>
/// <param name="Skin">Whether the skin of a moveable is meant.</param>
/// <param name="Vertices">The vertices.</param>
/// <param name="All">Whether every vertex is changed.</param>
/// <param name="Shade">The shade.</param>
/// <param name="Glow">The strength of the glow effect.</param>
/// <param name="Move">The strength of the move effect.</param>
/// <param name="Weights">The bones that move the vertices.</param>
/// <param name="Fingerprint">The fingerprint of the mesh.</param>
public sealed record SetVerticesArguments(
    [property: Description("The moveable or the static of the destination wad that has the mesh.")] WadObjectIdArgument Id,
    [property: Description("For a moveable, the index of the bone whose mesh is changed; leave it out for a static and for the skin.")] int? Bone = null,
    [property: Description("Whether the skin of the moveable is changed instead of the mesh of a bone.")] bool Skin = false,
    [property: Description("The indices of the vertices, as mesh.getVertices and the faces of mesh.getFaces give them. Give either vertices or all.")] IReadOnlyList<int>? Vertices = null,
    [property: Description("Whether every vertex of the mesh is changed.")] bool All = false,
    [property: Description("The shade; without it each vertex keeps its own. Only a mesh with the lighting vertexColors shows it.")] ShadeValue? Shade = null,
    [property: Description("The strength of the glow effect, from 0 (none) to 63; without it each vertex keeps its own.")] int? Glow = null,
    [property: Description("The strength of the move effect (the vertex sways), from 0 (none) to 63; without it each vertex keeps its own.")] int? Move = null,
    [property: Description("The bones that move the vertices, one to four, whose weights add up to 1; they replace the weights that the vertices have. Only Tomb Engine uses them, and only for a moveable. Without them the weights stay.")] IReadOnlyList<BoneWeight>? Weights = null,
    [property: Description("The fingerprint that mesh.getVertices or mesh.getFaces answered. With it the command is refused when the mesh changed since, because the indices may name other vertices.")] string? Fingerprint = null);

/// <summary>How <c>mesh.setProperties</c> calculates the normals of a mesh again.</summary>
public enum NormalCalculation
{
    /// <summary>The average of the normals of the faces around a vertex.</summary>
    Average,

    /// <summary>The same average, in which a face counts by its size and its angle at the vertex.</summary>
    Weighted
}

/// <summary>The arguments of <c>mesh.setProperties</c>.</summary>
/// <param name="Id">The object of the destination wad.</param>
/// <param name="Bone">The bone of a moveable.</param>
/// <param name="Skin">Whether the skin of a moveable is meant.</param>
/// <param name="Hidden">Whether the mesh is hidden in the game.</param>
/// <param name="Sphere">The bounding sphere.</param>
/// <param name="FitSphere">Whether the bounding sphere is calculated from the vertices.</param>
/// <param name="Normals">How the normals are calculated again.</param>
/// <param name="ShadesToEffects">Whether the shades of the legacy engines become vertex effects.</param>
/// <param name="Fingerprint">The fingerprint of the mesh.</param>
public sealed record SetMeshPropertiesArguments(
    [property: Description("The moveable or the static of the destination wad that has the mesh.")] WadObjectIdArgument Id,
    [property: Description("For a moveable, the index of the bone whose mesh is changed; leave it out for a static and for the skin.")] int? Bone = null,
    [property: Description("Whether the skin of the moveable is changed instead of the mesh of a bone.")] bool Skin = false,
    [property: Description("Whether the mesh is hidden in the game (Tomb Engine); without it the flag stays.")] bool? Hidden = null,
    [property: Description("The bounding sphere, which the game hits and lights the mesh by; without it the sphere stays.")] SphereValue? Sphere = null,
    [property: Description("Whether the bounding sphere is calculated from the vertices; it cannot be combined with sphere.")] bool FitSphere = false,
    [property: Description("Calculates the normals of the vertices again from the faces: average or weighted (a face counts by its size and angle). Without it the normals stay.")] NormalCalculation? Normals = null,
    [property: Description("Whether the shades that the older engines read as effects become the glow and move effects of the vertices, as Convert legacy shades of the mesh editor does; the shades are reset, and the effects that the vertices had are replaced. A mesh without shades keeps its effects.")] bool ShadesToEffects = false,
    [property: Description("The fingerprint that mesh.getFaces or mesh.getVertices answered. With it the command is refused when the mesh changed since.")] string? Fingerprint = null);

/// <summary>A light that the static editor lights a static with.</summary>
/// <param name="X">The position on X.</param>
/// <param name="Y">The position on Y.</param>
/// <param name="Z">The position on Z.</param>
/// <param name="Radius">How far it shines.</param>
/// <param name="Intensity">How bright it is.</param>
public sealed record StaticLight(
    [property: Description("The position on X, in world units (1024 per sector) from the origin of the static.")] float X,
    [property: Description("The position on Y, in world units; a larger number is higher.")] float Y,
    [property: Description("The position on Z, in world units.")] float Z,
    [property: Description("How far the light shines, from 0 to 256 sectors; 1 for a new light of the static editor.")] float Radius = 1.0f,
    [property: Description("How bright the light is, from -128 to 128; a negative light darkens. 0.5 for a new light of the static editor.")] float Intensity = 0.5f);

/// <summary>The arguments of <c>static.setLights</c>.</summary>
/// <param name="Id">The static of the destination wad.</param>
/// <param name="Lights">The lights.</param>
/// <param name="AmbientLight">The ambient light.</param>
public sealed record SetStaticLightsArguments(
    [property: Description("The static of the destination wad; its mesh must have the lighting vertexColors.")] WadObjectIdArgument Id,
    [property: Description("The lights, at most 64, which replace the ones that the static has; an empty list removes them. object.get answers them in this shape.")] IReadOnlyList<StaticLight> Lights,
    [property: Description("The ambient light that the lights are added to, from 0 (dark) to 255 (bright); without it the value stays.")] int? AmbientLight = null);
