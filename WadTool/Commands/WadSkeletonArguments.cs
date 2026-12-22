#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Wad;

namespace WadTool.Commands;

/// <summary>What <c>skeleton.setBones</c> writes on a bone; what is left out stays.</summary>
/// <param name="Bone">The index of the bone.</param>
/// <param name="Name">The name.</param>
/// <param name="Link">How the bone links to the bones before it.</param>
/// <param name="OffsetX">The offset from the parent bone on X.</param>
/// <param name="OffsetY">The offset from the parent bone on Y.</param>
/// <param name="OffsetZ">The offset from the parent bone on Z.</param>
public sealed record BoneValues(
    [property: Description("The index of the bone, as object.get lists the bones; bone 0 is the root.")] int Bone,
    [property: Description("The name of the bone; without it the name stays.")] string? Name = null,
    [property: Description("How the bone finds its parent: notUseStack (the bone before it), push (the bone before it, which is remembered), pop (the bone that was remembered last, which is forgotten) or read (the same, but it stays remembered). The root has none. An edit that would leave a pop or read with nothing remembered is refused. Without it the link stays.")] WadLinkOpcode? Link = null,
    [property: Description("The offset from the parent bone on X, a whole number of world units (1024 per sector) from -32768 to 32767; without it the offset stays.")] int? OffsetX = null,
    [property: Description("The offset from the parent bone on Y, in world units; a larger number is higher.")] int? OffsetY = null,
    [property: Description("The offset from the parent bone on Z, in world units.")] int? OffsetZ = null);

/// <summary>The arguments of <c>skeleton.setBones</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Bones">The bones to change.</param>
/// <param name="Fingerprint">The fingerprint of the bones.</param>
public sealed record SetBonesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The bones to change, each once, with the values to write.")] IReadOnlyList<BoneValues> Bones,
    [property: Description("The bonesFingerprint that object.get answered. With it the command is refused when the bones changed since.")] string? Fingerprint = null);

/// <summary>A mesh that a new bone gets a copy of.</summary>
/// <param name="Id">The object.</param>
/// <param name="Bone">The bone of a moveable.</param>
/// <param name="Area">The wad of the object.</param>
public sealed record MeshSource(
    [property: Description("The moveable or the static that has the mesh.")] WadObjectIdArgument Id,
    [property: Description("For a moveable, the index of the bone whose mesh is copied; leave it out for a static.")] int? Bone = null,
    [property: Description("The wad that holds the object: destination (the default) or source.")] string? Area = null);

/// <summary>The arguments of <c>skeleton.addBone</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="After">The index of the bone that the new one follows.</param>
/// <param name="Name">The name of the new bone.</param>
/// <param name="Link">How the new bone links to the bones before it.</param>
/// <param name="OffsetX">The offset from the parent bone on X.</param>
/// <param name="OffsetY">The offset from the parent bone on Y.</param>
/// <param name="OffsetZ">The offset from the parent bone on Z.</param>
/// <param name="Mesh">The mesh that the bone gets a copy of.</param>
/// <param name="Fingerprint">The fingerprint of the bones.</param>
public sealed record AddBoneArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the bone that the new one follows in the list; the new bone gets the index after it and the bones behind it move up by one.")] int After,
    [property: Description("The name of the new bone; without it a name made from its mesh.")] string? Name = null,
    [property: Description("How the new bone finds its parent, as skeleton.setBones takes it; notUseStack (the bone before it) without it. A bone behind it with the link notUseStack or push becomes its child.")] WadLinkOpcode? Link = null,
    [property: Description("The offset from the parent bone on X, a whole number of world units from -32768 to 32767; 0 without it.")] int? OffsetX = null,
    [property: Description("The offset from the parent bone on Y, in world units; a larger number is higher.")] int? OffsetY = null,
    [property: Description("The offset from the parent bone on Z, in world units.")] int? OffsetZ = null,
    [property: Description("The mesh that the new bone gets a copy of; without it a small placeholder cube. Replace the mesh with mesh.import to use a file.")] MeshSource? Mesh = null,
    [property: Description("The bonesFingerprint that object.get answered. With it the command is refused when the bones changed since.")] string? Fingerprint = null);

/// <summary>The arguments of <c>skeleton.removeBone</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Bone">The index of the bone.</param>
/// <param name="Fingerprint">The fingerprint of the bones.</param>
public sealed record RemoveBoneArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the bone to remove, with its mesh; not 0, the root. The bones behind it move down by one.")] int Bone,
    [property: Description("The bonesFingerprint that object.get answered. With it the command is refused when the bones changed since.")] string? Fingerprint = null);

/// <summary>The arguments of <c>skeleton.moveBone</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Bone">The index of the bone.</param>
/// <param name="To">The index that it gets.</param>
/// <param name="Fingerprint">The fingerprint of the bones.</param>
public sealed record MoveBoneArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the bone to move; not 0, the root.")] int Bone,
    [property: Description("The index that the bone gets; not 0. The bones between the two places move by one.")] int To,
    [property: Description("The bonesFingerprint that object.get answered. With it the command is refused when the bones changed since.")] string? Fingerprint = null);
