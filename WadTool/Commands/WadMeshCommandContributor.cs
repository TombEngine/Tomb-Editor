#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>
/// Gives the command host the commands that do what the skeleton editor, the mesh editor and the lights of the static editor do, by id and without a dialog: the bones of a moveable, the
/// faces and the vertices of one mesh, and the lights of a static.
/// </summary>
/// <remarks>The rules of <see cref="WadContentCommandContributor"/> hold here too. Moving vertices is left to the mesh editor and to <c>mesh.import</c>.</remarks>
/// <param name="workspace">The open wads, which tell whether a change still has to be saved.</param>
/// <param name="content">Finds the objects of the open wads.</param>
/// <param name="meshes">Changes the skeletons, the meshes and the lights.</param>
/// <param name="text">The texts of the titles, categories and descriptions.</param>
public sealed class WadMeshCommandContributor(IWadWorkspace workspace, WadContentService content, WadMeshService meshes, ILocalizationService text) : ICommandContributor
{
    /// <inheritdoc />
    public string Contributor => "wadtool.meshes";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        // The skeleton, which object.get reads.
        yield return Create<SetBonesArguments, ObjectDetails>(WadToolCommandIds.SkeletonSetBones, CommandKind.Action, "SkeletonSetBones", "CategoryObject", SetBones);
        yield return Create<AddBoneArguments, ObjectDetails>(WadToolCommandIds.SkeletonAddBone, CommandKind.Action, "SkeletonAddBone", "CategoryObject", AddBone);
        yield return Create<RemoveBoneArguments, ObjectDetails>(WadToolCommandIds.SkeletonRemoveBone, CommandKind.Action, "SkeletonRemoveBone", "CategoryObject", RemoveBone);
        yield return Create<MoveBoneArguments, ObjectDetails>(WadToolCommandIds.SkeletonMoveBone, CommandKind.Action, "SkeletonMoveBone", "CategoryObject", MoveBone);
        yield return Create<SetStaticLightsArguments, ObjectDetails>(WadToolCommandIds.StaticSetLights, CommandKind.Action, "StaticSetLights", "CategoryObject", SetLights);

        // The parts of a mesh.
        yield return Create<GetFacesArguments, FacePage>(WadToolCommandIds.MeshGetFaces, CommandKind.Query, "MeshGetFaces", "CategoryMesh", GetFaces);
        yield return Create<GetVerticesArguments, VertexPage>(WadToolCommandIds.MeshGetVertices, CommandKind.Query, "MeshGetVertices", "CategoryMesh", GetVertices);
        yield return Create<SetFacesArguments, MeshEditResult>(WadToolCommandIds.MeshSetFaces, CommandKind.Action, "MeshSetFaces", "CategoryMesh", SetFaces);
        yield return Create<SetVerticesArguments, MeshEditResult>(WadToolCommandIds.MeshSetVertices, CommandKind.Action, "MeshSetVertices", "CategoryMesh", SetVertices);
        yield return Create<SetMeshPropertiesArguments, MeshEditResult>(WadToolCommandIds.MeshSetProperties, CommandKind.Action, "MeshSetProperties", "CategoryMesh", SetProperties);
    }

    private ObjectDetails SetBones(SetBonesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var changes = WadAnswers.Required(arguments.Bones, "bones").Select(static bone => ToChange(WadAnswers.Required(bone, "bones")));

        _ = meshes.SetBones(id, [.. changes], arguments.Fingerprint);

        return Describe(id);
    }

    private ObjectDetails AddBone(AddBoneArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var values = new BoneChange(arguments.After + 1, arguments.Name, arguments.Link, arguments.OffsetX, arguments.OffsetY, arguments.OffsetZ);
        (WadArea, MeshTarget)? mesh = arguments.Mesh is { } source ? (WadAnswers.ParseArea(source.Area), new MeshTarget(WadAnswers.ToId(source.Id, "mesh.id"), source.Bone, false)) : null;

        meshes.AddBone(id, arguments.After, values, mesh, arguments.Fingerprint);

        return Describe(id);
    }

    private ObjectDetails RemoveBone(RemoveBoneArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        meshes.RemoveBone(id, arguments.Bone, arguments.Fingerprint);

        return Describe(id);
    }

    private ObjectDetails MoveBone(MoveBoneArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        _ = meshes.MoveBone(id, arguments.Bone, arguments.To, arguments.Fingerprint);

        return Describe(id);
    }

    private ObjectDetails SetLights(SetStaticLightsArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var lights = WadAnswers.Required(arguments.Lights, "lights").Select(static light => ToLight(WadAnswers.Required(light, "lights")));

        _ = meshes.SetLights(id, [.. lights], arguments.AmbientLight);

        return Describe(id);
    }

    private FacePage GetFaces(GetFacesArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);
        var target = Target(arguments.Id, arguments.Bone, arguments.Skin);

        return WadMeshAnswers.DescribeFaces(area, content.RequireObject(area, target.Id), meshes.GetMesh(area, target), arguments);
    }

    private VertexPage GetVertices(GetVerticesArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);

        return WadMeshAnswers.DescribeVertices(area, meshes.GetMesh(area, Target(arguments.Id, arguments.Bone, arguments.Skin)), arguments);
    }

    private MeshEditResult SetFaces(SetFacesArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Bone, arguments.Skin);
        var faces = Chosen(arguments.Faces, arguments.All, "faces");
        var texture = arguments.Texture is null ? null : ToChoice(arguments.Texture, target.Id);
        int changed = meshes.SetFaces(target, faces, texture, new FaceChange(null, arguments.DoubleSided, arguments.BlendMode, arguments.Shine), arguments.Fingerprint);

        return Describe(target, changed > 0, changed);
    }

    private MeshEditResult SetVertices(SetVerticesArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Bone, arguments.Skin);
        var vertices = Chosen(arguments.Vertices, arguments.All, "vertices");
        var weights = arguments.Weights?.Select(static weight => (WadAnswers.Required(weight, "weights").Bone, weight.Weight)).ToArray();
        var change = new VertexChange(arguments.Shade is { } shade ? new(shade.Red, shade.Green, shade.Blue) : null, arguments.Glow, arguments.Move, weights);

        return Describe(target, meshes.SetVertices(target, vertices, change, arguments.Fingerprint));
    }

    private MeshEditResult SetProperties(SetMeshPropertiesArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Bone, arguments.Skin);
        BoundingSphere? sphere = arguments.Sphere is { } value ? new BoundingSphere(new(value.X, value.Y, value.Z), value.Radius) : null;
        bool? weighted = arguments.Normals is null ? null : arguments.Normals == NormalCalculation.Weighted;

        return Describe(target, meshes.SetProperties(target, new MeshChange(arguments.Hidden, sphere, arguments.FitSphere, weighted, arguments.ShadesToEffects), arguments.Fingerprint));
    }

    private ObjectDetails Describe(IWadObjectId id)
        => WadAnswers.Describe(content.RequireWad(WadArea.Destination), WadArea.Destination, content.RequireObject(WadArea.Destination, id));

    private MeshEditResult Describe(MeshTarget target, bool changed, int changedFaces = 0)
    {
        var mesh = meshes.GetMesh(WadArea.Destination, target);

        return new MeshEditResult(changed, changedFaces, WadMeshEdits.Fingerprint(mesh), WadAnswers.DescribeMesh(mesh));
    }

    private static MeshTarget Target(WadObjectIdArgument id, int? bone, bool skin)
        => new(WadAnswers.ToId(id), bone, skin);

    private static BoneChange ToChange(BoneValues bone)
        => new(bone.Bone, bone.Name, bone.Link, bone.OffsetX, bone.OffsetY, bone.OffsetZ);

    private static WadLight ToLight(StaticLight light)
        => new(new(light.X, light.Y, light.Z), light.Radius, light.Intensity);

    private static TextureChoice ToChoice(FaceTexture texture, IWadObjectId edited)
    {
        RectangleInt2? pixels = texture.Rectangle is { } rectangle ? WadAnswers.ToPixels(rectangle) : null;

        return new TextureChoice(
            WadAnswers.ParseArea(texture.Area),
            texture.From is null ? edited : WadAnswers.ToId(texture.From, "texture.from"),
            texture.Index,
            texture.Fingerprint,
            texture.Path,
            pixels,
            texture.QuarterTurns,
            texture.Mirror);
    }

    // The caller must say that it means the whole mesh: a list that it forgot would change every face.
    private static IReadOnlyList<int>? Chosen(IReadOnlyList<int>? indices, bool all, string name)
    {
        if (all == (indices is not null))
            throw new ArgumentException("Give either " + name + " or all.");

        return all ? null : indices;
    }

    private CommandDescriptor Create<TArguments, TResult>(string id, CommandKind kind, string titleKey, string categoryKey, Func<TArguments, TResult> run)
        => WadAnswers.CreateCommand(text, workspace, id, kind, titleKey, categoryKey, run);
}
