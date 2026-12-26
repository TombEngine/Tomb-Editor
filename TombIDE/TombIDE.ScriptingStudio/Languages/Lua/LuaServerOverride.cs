using Nickelony.Lsp.Provider.Abstractions;
using System;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// Replaces the creation of the language server provider of a Lua binding (a test seam: a project that registers one serves its Lua files with the provider it
/// makes, and no server process starts).
/// </summary>
/// <param name="CreateProvider">Creates the provider of a binding.</param>
internal sealed record LuaServerOverride(Func<LanguageBindingContext, ILanguageServerFeatureProvider> CreateProvider);
