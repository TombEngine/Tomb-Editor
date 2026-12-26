namespace TombIDE.Fixtures;

/// <summary>
/// The level options that depend on the engine.
/// </summary>
/// <param name="AmbientSoundId">The default ambient sound id of a new level.</param>
/// <param name="HorizonSetting">Whether the horizon option is offered.</param>
/// <param name="ScriptGeneration">Whether a script section can be generated for a new level.</param>
/// <param name="IsTrxProject">Whether the project runs on one of the TRX engines.</param>
public sealed record EngineFeatureExpectation(int AmbientSoundId, bool HorizonSetting, bool ScriptGeneration, bool IsTrxProject);
