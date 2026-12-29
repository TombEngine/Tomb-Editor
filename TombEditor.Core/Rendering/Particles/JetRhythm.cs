#nullable enable

using System;
using TombLib.LevelData;

namespace TombEditor.Rendering.Particles;

/// <summary>
/// The bursts and the pauses of one jet. The game picks a new length each time; here an emitter keeps the ones that it gets, so that its state at a time needs no history.
/// </summary>
internal readonly record struct JetRhythm
{
    private readonly int _burst;
    private readonly int _pause;
    private readonly int _start;

    /// <summary>Makes the rhythm of an emitter.</summary>
    /// <param name="jet">The jet.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public JetRhythm(in EmitterJet jet, int seed)
    {
        if (jet.IsSteady)
            return;

        var random = new ParticleRandom(seed, int.MinValue);
        _burst = random.NextWhole(new(jet.ShortestBurst, jet.LongestBurst));
        _pause = random.NextWhole(new(jet.ShortestPause, jet.LongestPause));
        _start = random.NextWhole(new(0.0f, _burst + _pause - 1.0f));
    }

    /// <summary>Gets a tick in which the jet is at its best.</summary>
    public int TypicalTick
        => _burst == 0 ? 0 : (_burst * 3 / 4) - _start;

    /// <summary>Tells whether the jet blows at a time.</summary>
    /// <param name="tick">The time.</param>
    /// <param name="since">The number of ticks since the burst or the pause started.</param>
    public bool Blows(int tick, out int since)
    {
        int length = _burst + _pause;

        if (length == 0)
        {
            since = int.MaxValue / 2;
            return true;
        }

        since = (((tick + _start) % length) + length) % length;

        if (since < _burst)
            return true;

        since -= _burst;
        return false;
    }
}
