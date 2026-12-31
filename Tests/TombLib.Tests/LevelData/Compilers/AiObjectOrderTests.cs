using System.Collections;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The order of the AI objects in a level: the highest slot comes first, so that the start positions of Lara lead, and the objects of one slot follow by their OCB.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AiObjectOrderTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void TheHighestSlotComesFirst_AndOneSlotIsInTheOrderOfItsOcbs(TRVersion.Game version)
    {
        CatalogSetup.EnsureLoaded();

        uint[] slots = [.. TrCatalog.GetAllMoveables(version).Keys.Order().Where(slot => TrCatalog.IsMoveableAI(version, slot)).Take(3)];
        (uint Slot, short Ocb)[] placed = [(slots[0], 0), (slots[1], 5), (slots[1], 1), (slots[2], 0)];

        Level level = CompileLevels.Build(Shape, version);

        CompiledLevel compiled = CompiledLevel.Compile(level, static compiler => string.Join(", ", ((IEnumerable)CompilerStateText.RequiredField(compiler, "_aiItems")).Cast<object>()
            .Select(static item => $"{CompilerStateText.Field(item, "ObjectID")}/{CompilerStateText.Field(item, "OCB")}")));

        Assert.AreEqual($"{slots[2]}/0, {slots[1]}/1, {slots[1]}/5, {slots[0]}/0", compiled.State);

        void Shape(LevelBuilder builder)
        {
            RoomBuilder room = builder.AddRoom("Room", 6, 6);

            foreach (uint slot in slots)
                InMemoryWad.AddMoveable(builder.Level.Settings, new WadMoveableId(slot));

            foreach ((uint slot, short ocb) in placed)
                room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(slot), Ocb = ocb, Position = new(2048.0f, 0.0f, 2048.0f) });
        }
    }
}
