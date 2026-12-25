using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests;

/// <summary>
/// The memory that a change of the selection takes on its way to the views. The highlight follows the pointer, so what one change leaves behind is collected while the user draws a selection.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditorAllocationTests
{
    // About as many as the views and tools of the window: what a change takes may not grow with their number.
    private const int Listeners = 40;

    private const int Changes = 500;
    private const int Rounds = 5;

    [TestMethod]
    public void AHighlightAndASelectionTakeFewBytes_HoweverManyViewsListen()
    {
        Editor? previousEditor = Editor.Instance;
        ISettings settings = TestSettings.Quiet();
        using ServiceProvider services = new ServiceCollection().AddSingleton(settings).AddTombEditorState().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var editor = new Editor(new SynchronizationContext(), settings, Level.CreateSimpleLevel(), EditorServices.From(services));

        try
        {
            // Two of each, so that every step is a change.
            var areas = new[]
            {
                new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 3) },
                new SectorSelection { Start = new VectorInt2(3, 3), End = new VectorInt2(3, 4) }
            };
            var sinks = new[] { new SinkInstance(), new SinkInstance() };
            int heard = 0;

            foreach (SinkInstance sink in sinks)
                editor.SelectedRoom.AddObject(editor.Level, sink);

            for (int listener = 0; listener < Listeners; listener++)
                editor.EditorEventRaised += _ => heard++;

            long highlight = Measure(index => editor.HighlightedSectors = areas[index]);
            long sectors = Measure(index => editor.SelectedSectors = areas[index]);
            long selectedObject = Measure(index => editor.SelectedObject = sinks[index]);

            Assert.AreEqual(3 * Rounds * Changes * Listeners, heard, "Every listener hears every change once.");
            Assert.IsTrue(highlight <= 700, $"A highlight takes {highlight} bytes.");
            Assert.IsTrue(sectors <= 700, $"A selection of sectors takes {sectors} bytes.");
            Assert.IsTrue(selectedObject <= 400, $"A selection of an object takes {selectedObject} bytes.");
        }
        finally
        {
            Editor.Instance = previousEditor;
        }
    }

    // The bytes of one change, as the smallest of several rounds: the first ones also pay for what the runtime compiles.
    private static long Measure(Action<int> change)
    {
        long smallest = long.MaxValue;

        for (int round = 0; round < Rounds; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int count = 0; count < Changes; count++)
                change(count % 2);

            smallest = Math.Min(smallest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return smallest / Changes;
    }
}
