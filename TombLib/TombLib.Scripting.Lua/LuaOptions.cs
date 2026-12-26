namespace TombLib.Scripting.Lua;

/// <summary>
/// The typed options of a Lua language binding. Lua has none: the library folders, the runtime version and the suppressed
/// diagnostics are the project's own configuration, which the language server reads from the <c>.luarc.json</c> in the script root.
/// The type exists so a binding always has a typed options object.
/// </summary>
public sealed record LuaOptions;
