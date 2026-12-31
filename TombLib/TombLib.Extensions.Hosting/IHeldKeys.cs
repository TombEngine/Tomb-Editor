namespace TombLib.Extensions.Hosting;

/// <summary>
/// Knows the modifier keys that the user holds for a click.
/// </summary>
public interface IHeldKeys
{
    /// <summary>Reads the keys on the UI thread, in the turn of the click.</summary>
    /// <returns>The keys, or none when another key is down too, which makes them a shortcut.</returns>
    HeldKeys Read();
}
