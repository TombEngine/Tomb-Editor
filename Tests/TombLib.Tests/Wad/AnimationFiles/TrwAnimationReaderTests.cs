using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;

namespace TombLib.Tests.Wad.AnimationFiles;

[TestClass]
public sealed class TrwAnimationReaderTests
{
    [TestMethod]
    public void AnAnimationIsReadWithItsParameters_ItsAxesTurnedAndItsLinksMadeAbsolute()
    {
        using var stream = new MemoryStream(Write(withStateChanges: true));

        var read = TrwAnimationReader.Read(stream, 5);
        var animation = read.Animation;

        Assert.IsFalse(read.StateChangesDropped);
        Assert.AreEqual(2, animation.FrameRate);
        Assert.AreEqual(7, animation.StateId);
        Assert.AreEqual(4, animation.NextAnimation, "The next animation is relative to the index of the animation.");
        Assert.AreEqual(3, animation.NextFrame);
        Assert.AreEqual(2, animation.EndFrame, "Two key frames at a frame rate of two end at game frame two.");

        Assert.AreEqual(3.0f, animation.StartVelocity);
        Assert.AreEqual(4.0f, animation.EndVelocity, "Half a unit of acceleration over two game frames.");
        Assert.AreEqual(-1.0f, animation.StartLateralVelocity);
        Assert.AreEqual(-1.0f, animation.EndLateralVelocity);

        Assert.AreEqual(1, animation.AnimCommands.Count);
        Assert.AreEqual(WadAnimCommandType.PlaySound, animation.AnimCommands[0].Type);
        Assert.AreEqual(12, animation.AnimCommands[0].Parameter2);

        Assert.AreEqual(2, animation.KeyFrames.Count);
        Assert.AreEqual(new Vector3(10, -20, 30), animation.KeyFrames[1].Offset, "The vertical axis of the file points down.");
        Assert.AreEqual(new Vector3(270, 180, 90), animation.KeyFrames[1].Angles[0].Rotations, "A full turn is 1024 steps, and X and Z turn the other way (as angles from 0 to 360 degrees).");
        Assert.AreEqual(2, animation.KeyFrames[1].Angles.Count);
        Assert.AreEqual(new BoundingBox(new Vector3(-1, -5, -3), new Vector3(1, 2, 3)), animation.KeyFrames[0].BoundingBox);

        var dispatch = animation.StateChanges.Single().Dispatches.Single();

        Assert.AreEqual(9, animation.StateChanges[0].StateId);
        Assert.AreEqual(6, dispatch.NextAnimation);
        Assert.AreEqual(1, dispatch.OutFrame);
        Assert.AreEqual(stream.Length, stream.Position, "The whole file was read, padding included.");
        Assert.IsTrue(stream.CanRead, "The stream of the caller stays open.");
    }

    [TestMethod]
    public void AStateChangeBlockThatEndsEarlyIsDropped_AndTheRestOfTheAnimationStays()
    {
        byte[] whole = Write(withStateChanges: true);
        using var stream = new MemoryStream(whole[..^20]);

        var read = TrwAnimationReader.Read(stream, 0);

        Assert.IsTrue(read.StateChangesDropped);
        Assert.AreEqual(0, read.Animation.StateChanges.Count);
        Assert.AreEqual(2, read.Animation.KeyFrames.Count);
        Assert.AreEqual(4.0f, read.Animation.EndVelocity);
    }

    [TestMethod]
    public void AnotherVersion_AnotherFileType_OrNoKeyFrames_IsRefused()
    {
        byte[] file = Write(withStateChanges: false);

        byte[] otherVersion = [.. file];
        otherVersion[0] = 170;
        Assert.ThrowsException<InvalidDataException>(() => TrwAnimationReader.Read(new MemoryStream(otherVersion), 0));

        byte[] otherType = [.. file];
        otherType[4] = 4;
        Assert.ThrowsException<InvalidDataException>(() => TrwAnimationReader.Read(new MemoryStream(otherType), 0));

        Assert.ThrowsException<InvalidDataException>(() => TrwAnimationReader.Read(new MemoryStream(Write(withStateChanges: false, keyFrames: 0)), 0));
    }

    // A TRW animation as WadMerger writes it: two bones, two key frames, one sound command and, optionally, one state change with one dispatch.
    private static byte[] Write(bool withStateChanges, int keyFrames = 2)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write(190);
        writer.Write(5);
        writer.Write(new byte[4]);
        writer.Write((byte)2);
        writer.Write(new byte[1]);
        writer.Write((ushort)7);
        writer.Write(3 * 65536);
        writer.Write(65536 / 2);
        writer.Write(-65536);
        writer.Write(0);
        writer.Write(new byte[4]);
        writer.Write((short)-1);
        writer.Write((ushort)3);
        writer.Write((ushort)(withStateChanges ? 1 : 0));
        writer.Write(new byte[6]);
        writer.Write(new byte[4]);

        writer.Write((ushort)1);
        writer.Write((ushort)WadAnimCommandType.PlaySound);
        writer.Write((short)4);
        writer.Write((short)12);
        writer.Write((short)0);
        writer.Write(new byte[8]);

        writer.Write((uint)keyFrames);

        for (int i = 0; i < keyFrames; i++)
        {
            foreach (short value in new short[] { -1, 1, 5, -2, -3, 3, 10, 20, 30 })
                writer.Write(value);

            writer.Write((ushort)2);

            foreach (short value in new short[] { 256, 512, -256, 0, 0, 0 })
                writer.Write(value);
        }

        if (withStateChanges)
        {
            writer.Write((ushort)9);
            writer.Write((ushort)1);
            writer.Write(new byte[2]);
            writer.Write(new byte[10]);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((short)1);
            writer.Write((ushort)0);
            writer.Write(new byte[14]);
        }

        writer.Flush();

        return stream.ToArray();
    }
}
