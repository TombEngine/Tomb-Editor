#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>Encodes the pictures of a level file on several threads and gives them in their order. Only a few are encoded ahead, because each is as large as a texture page.</summary>
/// <param name="pictures">The pictures in the order of the file.</param>
/// <param name="encode">Encodes a picture. It is called from several threads.</param>
internal sealed class PictureEncodingQueue(IEnumerable<ImageC> pictures, Func<ImageC, byte[]> encode)
{
    private const int MaxAtOnce = 4;

    private readonly Queue<ImageC> _waiting = new(pictures);
    private readonly Queue<Task<byte[]>> _started = [];

    /// <summary>Gets the next picture, encoded.</summary>
    /// <exception cref="InvalidOperationException">There is no other picture.</exception>
    public byte[] TakeNext()
    {
        StartNext();
        byte[] encoded = _started.Dequeue().GetAwaiter().GetResult();
        StartNext();

        return encoded;
    }

    private void StartNext()
    {
        while (_started.Count < MaxAtOnce && _waiting.TryDequeue(out ImageC picture))
            _started.Enqueue(Task.Run(() => encode(picture)));
    }
}
