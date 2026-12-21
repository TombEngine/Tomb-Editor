#nullable enable

using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace TombLib.Wad.AnimationFiles;

/// <summary>What <see cref="TrwAnimationReader.Read"/> reads from a TRW file.</summary>
/// <param name="Animation">The animation, with its parameters, key frames, state changes and commands.</param>
/// <param name="StateChangesDropped">Whether the block of the state changes could not be read, so the animation has none.</param>
public sealed record TrwAnimation(WadAnimation Animation, bool StateChangesDropped);

/// <summary>
/// Reads one animation from a TRW file, the animation format of WadMerger (version 190, file type 5).
/// </summary>
/// <remarks>
/// WadMerger stores the next animation of the animation and of each dispatch as an offset from the index of the animation itself, so the reader takes the index that the animation will have.
/// Its velocities are a speed and an acceleration in 16.16 fixed point, which become a start and an end velocity, and it has no end frame, which the reader computes from the key frames.
/// </remarks>
public static class TrwAnimationReader
{
    /// <summary>The only version of WadMerger whose animations are read; the rarer version 170 is a raw copy of wad data.</summary>
    public const int SupportedVersion = 190;

    /// <summary>The file type of an animation.</summary>
    public const int AnimationFileType = 5;

    // WadMerger divides a full turn into 1024 steps.
    private const float DegreesPerStep = 360.0f / 1024.0f;

    // The fractional part of the fixed point velocities.
    private const float FixedPointOne = 65536.0f;

    /// <summary>Reads the animation of a TRW file.</summary>
    /// <param name="stream">The file, which stays open.</param>
    /// <param name="index">The index that the animation will have in its moveable, which the relative next animations of the file are added to.</param>
    /// <returns>The animation.</returns>
    /// <exception cref="InvalidDataException">The file is not an animation of the version that is read, or it has no key frames.</exception>
    /// <exception cref="EndOfStreamException">The file ends before its key frames do.</exception>
    public static TrwAnimation Read(Stream stream, int index)
    {
        var result = new WadAnimation();
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        int version = reader.ReadInt32();
        int fileType = reader.ReadInt32();

        if (version != SupportedVersion)
            throw new InvalidDataException("The file is not a TRW animation that can be read: its version is " + version + ", and only version " + SupportedVersion + " is read.");

        if (fileType != AnimationFileType)
            throw new InvalidDataException("The file is not a TRW animation: its file type is " + fileType + ", not " + AnimationFileType + ".");

        reader.ReadBytes(4);
        result.FrameRate = reader.ReadByte();
        reader.ReadBytes(1);

        result.StateId = reader.ReadUInt16();
        int speed = reader.ReadInt32();
        int acceleration = reader.ReadInt32();
        int lateralSpeed = reader.ReadInt32();
        int lateralAcceleration = reader.ReadInt32();

        reader.ReadBytes(4);

        short nextAnimation = reader.ReadInt16();
        result.NextFrame = reader.ReadUInt16();
        ushort stateChangeCount = reader.ReadUInt16();

        reader.ReadBytes(6);
        result.NextAnimation = ToAbsolute(index, nextAnimation);
        reader.ReadBytes(4);

        ReadCommands(reader, result);
        reader.ReadBytes(8);
        ReadKeyFrames(reader, result);

        bool dropped = !TryReadStateChanges(reader, result, stateChangeCount, index);

        SetVelocities(result, speed, acceleration, lateralSpeed, lateralAcceleration);

        // WadMerger has no end frame: the animation ends with its last key frame.
        result.EndFrame = (ushort)(result.GetRealNumberOfFrames() - 1);

        return new TrwAnimation(result, dropped);
    }

    private static void ReadCommands(BinaryReader reader, WadAnimation animation)
    {
        ushort count = reader.ReadUInt16();

        for (int i = 0; i < count; i++)
        {
            animation.AnimCommands.Add(new WadAnimCommand
            {
                Type = (WadAnimCommandType)reader.ReadUInt16(),
                Parameter1 = reader.ReadInt16(),
                Parameter2 = reader.ReadInt16(),
                Parameter3 = reader.ReadInt16()
            });
        }
    }

    private static void ReadKeyFrames(BinaryReader reader, WadAnimation animation)
    {
        uint count = reader.ReadUInt32();

        if (count == 0)
            throw new InvalidDataException("The TRW file has no key frames.");

        for (int i = 0; i < count; i++)
        {
            var frame = new WadKeyFrame();

            // The vertical axis of WadMerger points down.
            short minX = reader.ReadInt16();
            short maxX = reader.ReadInt16();
            int minY = -reader.ReadInt16();
            int maxY = -reader.ReadInt16();
            short minZ = reader.ReadInt16();
            short maxZ = reader.ReadInt16();

            frame.BoundingBox = new BoundingBox(new Vector3(minX, minY, minZ), new Vector3(maxX, maxY, maxZ));

            short offsetX = reader.ReadInt16();
            int offsetY = -reader.ReadInt16();
            short offsetZ = reader.ReadInt16();

            frame.Offset = new Vector3(offsetX, offsetY, offsetZ);

            ushort boneCount = reader.ReadUInt16();

            for (int j = 0; j < boneCount; j++)
            {
                float x = -reader.ReadInt16() * DegreesPerStep;
                float y = reader.ReadInt16() * DegreesPerStep;
                float z = -reader.ReadInt16() * DegreesPerStep;

                frame.Angles.Add(new WadKeyFrameRotation { Rotations = new Vector3(x, y, z) });
            }

            animation.KeyFrames.Add(frame);
        }
    }

    // The block of the state changes carries padding of the program that wrote it, which is not always what is expected; an animation without its state changes is still worth importing.
    private static bool TryReadStateChanges(BinaryReader reader, WadAnimation animation, int count, int index)
    {
        try
        {
            for (int i = 0; i < count; i++)
            {
                var stateChange = new WadStateChange { StateId = reader.ReadUInt16() };
                ushort dispatchCount = reader.ReadUInt16();

                reader.ReadBytes(2);

                int padding = 10;
                reader.ReadBytes(padding);

                for (int j = 0; j < dispatchCount; j++)
                {
                    var dispatch = new WadAnimDispatch
                    {
                        InFrame = reader.ReadUInt16(),
                        OutFrame = reader.ReadUInt16()
                    };

                    dispatch.NextAnimation = ToAbsolute(index, reader.ReadInt16());
                    dispatch.NextLowFrame = reader.ReadUInt16();

                    stateChange.Dispatches.Add(dispatch);
                    padding += 4;
                }

                animation.StateChanges.Add(stateChange);
                reader.ReadBytes(padding);
            }

            return true;
        }
        catch (IOException)
        {
            animation.StateChanges.Clear();
            return false;
        }
    }

    private static void SetVelocities(WadAnimation animation, int speed, int acceleration, int lateralSpeed, int lateralAcceleration)
    {
        animation.StartVelocity = speed / FixedPointOne;
        animation.StartLateralVelocity = lateralSpeed / FixedPointOne;

        if (animation.FrameRate == 0)
        {
            animation.EndVelocity = animation.StartVelocity;
            animation.EndLateralVelocity = animation.StartLateralVelocity;
            return;
        }

        // The acceleration applies on every game frame that the key frames span.
        animation.EndVelocity = animation.StartVelocity + acceleration / FixedPointOne * (animation.KeyFrames.Count - 1) * animation.FrameRate;
        animation.EndLateralVelocity = animation.StartLateralVelocity + lateralAcceleration / FixedPointOne * (animation.KeyFrames.Count - 1) * animation.FrameRate;
    }

    private static ushort ToAbsolute(int index, short offset)
        => (ushort)Math.Clamp(index + offset, 0, ushort.MaxValue);
}
