namespace TombEditor.Lighting;

/// <summary>Sent on the messenger of the program on the UI thread after the script of the game gave the level of the current session another fog (<see cref="ILevelFogReading"/>).</summary>
public sealed record LevelFogReadMessage;
