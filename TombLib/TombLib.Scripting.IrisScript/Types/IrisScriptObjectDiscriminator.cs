using Nickelony.CodeKit.LanguageFeatures.Navigation;

namespace TombLib.Scripting.IrisScript.Types;

/// <summary>
/// Identifies the IrisScript object kind of a definition lookup.
/// </summary>
/// <param name="ObjectType">The IrisScript object kind.</param>
public sealed record IrisScriptObjectDiscriminator(IrisScriptObjectType ObjectType) : DefinitionDiscriminator;
