using System.IO;
using System.Numerics;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// The names that a user can type without a limit: a level with an object or an event set of any name length is saved, and the names come back whole with everything that follows them.
/// </summary>
[TestClass]
public class Prj2LongNameTests
{
    private const string FileName = "names.prj2";

    // Around the length where the size of a chunk needs a second byte, and around the size of the buffer of the writer.
    private static readonly int[] s_lengths = [0, 1, .. Enumerable.Range(25, 45), 200, 9000, 65536, 100_000];

    [TestMethod]
    public void NamesOfAnyLengthComeBackFromASavedLevel()
    {
        foreach (int length in s_lengths)
        {
            string name = new('n', length);

            Level loaded = Load(Save(CreateLevel(name)));
            ObjectInstance[] objects = [.. loaded.Rooms[0].AnyObjects];

            Assert.AreEqual(name, objects.OfType<CameraInstance>().Single().LuaName);
            Assert.AreEqual(name, objects.OfType<SinkInstance>().Single().LuaName);
            Assert.AreEqual(name, objects.OfType<SoundSourceInstance>().Single().LuaName);

            TriggerInstance trigger = objects.OfType<TriggerInstance>().Single();

            foreach (ITriggerParameter? parameter in new[] { trigger.Target, trigger.Timer, trigger.Extra, trigger.Plugin })
                Assert.AreEqual(name, (parameter as TriggerParameterString)?.Value);

            Assert.IsTrue(trigger.OneShot, "What follows the names in the chunk of the trigger is read as well.");
            Assert.AreEqual(new Vector3(1.0f, 2.0f, 3.0f), objects.OfType<LightInstance>().Single().Position, "The object after the long names is read as well.");
            Assert.IsFalse(loaded.Settings.HasUnknownData);
        }
    }

    private static Level CreateLevel(string name)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Names", 6, 6, slot: 0);

        room.Add(new CameraInstance { LuaName = name });
        room.Add(new SinkInstance { LuaName = name });
        room.Add(new SoundSourceInstance { LuaName = name });

        room.Add(new TriggerInstance(new RectangleInt2(1, 1, 2, 2))
        {
            TargetType = TriggerTargetType.VolumeEvent,
            Target = new TriggerParameterString(name),
            Timer = new TriggerParameterString(name),
            Extra = new TriggerParameterString(name),
            Plugin = new TriggerParameterString(name),
            OneShot = true
        });

        room.Add(new LightInstance(LightType.Point) { Position = new Vector3(1.0f, 2.0f, 3.0f) });

        return builder.Build();
    }

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2(FileName, stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
