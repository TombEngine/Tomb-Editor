using TestSupport;
using TombEditor.Features.StatusBar;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.StatusBar;

/// <summary>What the status bar takes for one change of the selected sectors, which a drag over the sectors makes with every move of the pointer.</summary>
[TestClass]
[DoNotParallelize]
public sealed class StatusBarCostTests
{
    private const int Changes = 60;
    private const long Ceiling = 1040;

    [TestMethod]
    public void AChangeOfTheSelectedSectorsTakesFewBytes() => StaUiThread.Run(static () =>
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        var bar = editor.MakePanel<StatusBarViewModel>();
        SectorSelection first = Select(2);
        SectorSelection second = Select(3);
        long smallest = long.MaxValue;

        // The first rounds also pay for what the runtime compiles.
        for (int round = 0; round < 6; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int change = 0; change < Changes; change++)
                editor.SelectedSectors = change % 2 == 0 ? first : second;

            smallest = Math.Min(smallest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.AreEqual("Size: 3 x 3", bar.SelectionSizeText);
        bar.Cleanup();
        Console.WriteLine($"COST sectors: {smallest / Changes} bytes");
        Assert.IsTrue(smallest / Changes <= Ceiling, $"A change takes {smallest / Changes} bytes, and the ceiling is {Ceiling}.");
    });

    private static SectorSelection Select(int size)
        => new() { Start = new VectorInt2(1, 1), End = new VectorInt2(size, size) };
}
