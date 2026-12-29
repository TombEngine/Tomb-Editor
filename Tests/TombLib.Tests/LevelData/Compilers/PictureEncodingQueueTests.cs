using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The pictures of a level file come in their order, whichever is encoded first, and only a few of them are encoded ahead.</summary>
[TestClass]
public sealed class PictureEncodingQueueTests
{
    [TestMethod]
    public void ThePicturesComeInTheirOrder()
    {
        var queue = new PictureEncodingQueue(Enumerable.Range(1, 40).Select(width => ImageC.CreateNew(width, 1)), picture =>
        {
            // The first pictures take the longest.
            Thread.Sleep(Math.Max(0, 20 - picture.Width));
            return [(byte)picture.Width];
        });

        for (int width = 1; width <= 40; width++)
            CollectionAssert.AreEqual(new[] { (byte)width }, queue.TakeNext());

        Assert.ThrowsException<InvalidOperationException>(() => queue.TakeNext());
    }

    [TestMethod]
    public void OnlyAFewPicturesAreEncodedAhead()
    {
        int started = 0;

        var queue = new PictureEncodingQueue(Enumerable.Range(1, 40).Select(width => ImageC.CreateNew(width, 1)), _ =>
        {
            Interlocked.Increment(ref started);
            return [];
        });

        for (int taken = 1; taken <= 40; taken++)
        {
            queue.TakeNext();
            Assert.IsTrue(Volatile.Read(ref started) <= taken + 4);
        }
    }

    [TestMethod]
    public void AnErrorOfAPictureComesWhenItIsTaken()
    {
        var queue = new PictureEncodingQueue([ImageC.CreateNew(1, 1), ImageC.CreateNew(2, 1)], picture => picture.Width == 2 ? throw new NotSupportedException() : []);

        queue.TakeNext();
        Assert.ThrowsException<NotSupportedException>(() => queue.TakeNext());
    }
}
