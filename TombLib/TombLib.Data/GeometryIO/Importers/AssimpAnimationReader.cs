#nullable enable

using Assimp;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.GeometryIO.Importers;

/// <summary>Reads the animations of a 3D file in which each mesh is a part of the body: the movement of the first mesh, and how each one turns.</summary>
/// <param name="scene">The file as Assimp read it.</param>
/// <param name="settings">The order of the meshes, and how the movement is turned.</param>
internal sealed class AssimpAnimationReader(Scene scene, IOGeometrySettings settings)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Reads all animations that fit the meshes. Why one is left out is in the log.</summary>
    /// <returns>The animations in the order of the file.</returns>
    public IEnumerable<IOAnimation> Read()
    {
        List<string> meshNames = CollectMeshNodeNames(scene.RootNode, []);

        if (settings.SortByName)
            meshNames = meshNames.OrderBy(static name => name, new CustomComparer<string>(NaturalComparer.Do)).ToList();

        // There should be meshes, and as many as there are names for them.
        int animatedMeshCount = CountAnimatedMeshes(meshNames);

        if (animatedMeshCount <= 0 || animatedMeshCount != meshNames.Count)
        {
            s_logger.Warn("Actual number of meshes doesn't correspond to mesh list. Animations won't be imported.");
            yield break;
        }

        for (int i = 0; i < scene.AnimationCount; i++)
        {
            if (ReadAnimation(scene.Animations[i], i, meshNames) is { } animation)
                yield return animation;
        }
    }

    private static List<string> CollectMeshNodeNames(Node node, List<string> names)
    {
        if (node.HasMeshes && !names.Contains(node.Name))
            names.Add(node.Name);

        foreach (Node child in node.Children)
            CollectMeshNodeNames(child, names);

        return names;
    }

    // A mesh with several materials is several meshes for Assimp. The channels with the name of a mesh tell how many there are then.
    private int CountAnimatedMeshes(List<string> meshNames)
        => scene.MeshCount == meshNames.Count
            ? scene.MeshCount
            : scene.Animations.Max(animation => animation.NodeAnimationChannels.Count(channel => meshNames.Contains(channel.NodeName)));

    private IOAnimation? ReadAnimation(Animation source, int number, List<string> meshNames)
    {
        // Only movements of nodes over a time can become key frames.
        if (!source.HasNodeAnimations || source.DurationInTicks <= 0)
        {
            s_logger.Warn("Anim " + number + " isn't a valid type of animation for TR formats.");
            return null;
        }

        (int frameCount, double lastTime) = MeasureKeys(source);
        double framesPerTick = (frameCount - 1) / source.DurationInTicks;

        if (framesPerTick * lastTime >= frameCount)
        {
            s_logger.Warn("Anim " + number + " has frames outside of time limits and won't be imported.");
            return null;
        }

        var animation = new IOAnimation(string.IsNullOrEmpty(source.Name) ? "Imported animation " + number : source.Name, meshNames.Count);

        for (int i = 0; i < frameCount; i++)
        {
            var frame = new IOFrame();
            frame.Angles.AddRange(new Vector3[meshNames.Count]);
            animation.Frames.Add(frame);
        }

        // Several nodes can stand for one mesh, for example in FBX files. Their movements are added up.
        foreach (NodeAnimationChannel channel in source.NodeAnimationChannels)
        {
            if (FindMeshOfChannel(channel, number, meshNames) is not { } mesh)
                continue;

            string channelText = "Anim " + number + " channel " + channel.NodeName;

            // Only the first mesh moves; the others hang on it.
            if (mesh == 0 && channel.HasPositionKeys)
            {
                foreach (VectorKey key in channel.PositionKeys)
                {
                    if (FindFrame(animation, key.Time * framesPerTick, channelText) is { } frame)
                        frame.Offset += TurnAxes(key.Value);
                }
            }

            if (channel.HasRotationKeys)
            {
                foreach (QuaternionKey key in channel.RotationKeys)
                {
                    if (FindFrame(animation, key.Time * framesPerTick, channelText) is { } frame)
                        frame.Angles[mesh] += ToAngles(key.Value);
                }
            }
        }

        return animation;
    }

    // The channel with the most keys tells how many frames there are.
    private static (int FrameCount, double LastTime) MeasureKeys(Animation animation)
    {
        int frameCount = 0;
        double lastTime = 0.0;

        foreach (NodeAnimationChannel channel in animation.NodeAnimationChannels)
        {
            if (channel.HasPositionKeys)
                Measure(channel.PositionKeyCount, channel.PositionKeys.Max(static key => key.Time));

            if (channel.HasRotationKeys)
                Measure(channel.RotationKeyCount, channel.RotationKeys.Max(static key => key.Time));
        }

        return (frameCount, lastTime);

        void Measure(int keyCount, double time)
        {
            frameCount = Math.Max(frameCount, keyCount);
            lastTime = Math.Max(lastTime, time);
        }
    }

    private static int? FindMeshOfChannel(NodeAnimationChannel channel, int number, List<string> meshNames)
    {
        IReadOnlyList<int> meshes = FindMeshesOfChannel(meshNames, channel.NodeName);

        if (meshes.Count == 1)
            return meshes[0];

        if (meshes.Count == 0)
        {
            s_logger.Warn("Anim " + number + " channel " + channel.NodeName + " has no corresponding mesh in meshtree and will be ignored");
        }
        else
        {
            s_logger.Warn("Anim " + number + " channel " + channel.NodeName + " fits several meshes in meshtree (" +
                string.Join(", ", meshes.Select(index => meshNames[index])) + ") and will be ignored");
        }

        return null;
    }

    /// <summary>
    /// Finds the meshes that the node of an animation channel can stand for: the one with its name, or else those whose name is a word in it, or else a part of it, because some files
    /// put a prefix or a suffix on their nodes (<c>Head_$AssimpFbx$_Rotation</c>).
    /// </summary>
    /// <returns>The indices of the meshes. Only a single one is certain.</returns>
    internal static IReadOnlyList<int> FindMeshesOfChannel(IReadOnlyList<string> meshNames, string nodeName)
    {
        for (int i = 0; i < meshNames.Count; i++)
        {
            if (meshNames[i] == nodeName)
                return [i];
        }

        foreach (bool asWord in new[] { true, false })
        {
            var fits = Enumerable.Range(0, meshNames.Count).Where(i => HoldsName(nodeName, meshNames[i], asWord)).ToList();

            // "Arm" is also a word in "Left_Arm_Rotation", so a name inside another one that fits does not count.
            if (fits.Count > 0)
                return fits.Where(i => !fits.Any(other => other != i && meshNames[other].Contains(meshNames[i], StringComparison.Ordinal))).ToList();
        }

        return [];
    }

    private static bool HoldsName(string nodeName, string name, bool asWord)
    {
        if (name.Length == 0)
            return false;

        // A number has to be there as a whole even in a part: "Bone_1" is not in "Bone_10".
        bool IsCut(char inName, char beside)
            => asWord ? char.IsLetterOrDigit(inName) && char.IsLetterOrDigit(beside) : char.IsDigit(inName) && char.IsDigit(beside);

        for (int start = nodeName.IndexOf(name, StringComparison.Ordinal); start >= 0; start = nodeName.IndexOf(name, start + 1, StringComparison.Ordinal))
        {
            int end = start + name.Length;

            if ((start == 0 || !IsCut(name[0], nodeName[start - 1])) && (end == nodeName.Length || !IsCut(name[^1], nodeName[end])))
                return true;
        }

        return false;
    }

    private static IOFrame? FindFrame(IOAnimation animation, double time, string channelText)
    {
        var index = (int)Math.Round(time, MidpointRounding.AwayFromZero);

        if (index < animation.Frames.Count)
            return animation.Frames[index];

        s_logger.Warn(channelText + " has a key outside of time limits and will be ignored.");
        return null;
    }

    private Vector3 TurnAxes(Vector3 offset)
    {
        if (settings.SwapXY)
            (offset.X, offset.Y) = (offset.Y, offset.X);

        if (settings.SwapXZ)
            (offset.X, offset.Z) = (offset.Z, offset.X);

        if (settings.SwapYZ)
            (offset.Y, offset.Z) = (offset.Z, offset.Y);

        return new Vector3(settings.FlipX ? -offset.X : offset.X, settings.FlipY ? -offset.Y : offset.Y, settings.FlipZ ? -offset.Z : offset.Z);
    }

    // This is similar to the conversion of TRViewer.
    private static Vector3 ToAngles(System.Numerics.Quaternion rotation)
    {
        var turned = System.Numerics.Quaternion.Identity * new System.Numerics.Quaternion(rotation.X, rotation.Z, rotation.Y, -rotation.W);
        Vector3 eulers = MathC.QuaternionToEuler(turned);

        return MathC.NormalizeAngle(new Vector3(eulers.X * 180.0f / (float)Math.PI, eulers.Y * 180.0f / (float)Math.PI, eulers.Z * 180.0f / (float)Math.PI));
    }
}
