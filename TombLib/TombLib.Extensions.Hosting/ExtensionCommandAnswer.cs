namespace TombLib.Extensions.Hosting;

/// <summary>
/// What the run of a command of an extension gives to the command host.
/// </summary>
/// <param name="IsCancelled">Whether the user cancelled the command. The host counts such a run as completed, so nobody is told of a failure.</param>
/// <param name="Text">What the command answered (<see cref="CommandRun.Answer"/>), or <see langword="null"/>.</param>
internal sealed record ExtensionCommandAnswer(bool IsCancelled, string? Text = null);
