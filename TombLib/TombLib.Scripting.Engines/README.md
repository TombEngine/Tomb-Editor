# TombLib.Scripting.Engines

Purpose: the engine layer of the scripting libraries (`net8.0`, UI-free). It references the core and every language library, which no
language library may do, so it is the one place where an engine can combine languages (IrisScript and Lua, TRX and Lua, ...).

- `Profiles/`: one JSON file per engine (`tr4`, `trng`, `tr2`, `tr3`, `trx`, `ten`), embedded in the assembly, the schema that documents
  the format (`Schemas/engine-profile.schema.json`), and `ScriptEngineProfileReader`, which reads a profile and reports every problem as an
  issue instead of throwing (unknown language or builder, a binding root that leaves the script folder, options a language rejects, a duplicate
  binding).
- `Building/ScriptBuilderRegistry`: creates the builder that a profile names (`ngScripter`, `ngCenter`, `tr4Script`, `gameFlow2`, `gameFlow3`).
- `Languages/BuiltInScriptLanguages`: one instance of each language.
- `Integration/`: the engine script integrations (`IrisScriptIntegration` for TR4 and TRNG, `GameFlowScriptIntegration` for TR2 and TR3,
  `TrxScriptIntegration` and `TenScriptIntegration`) and `ScriptIntegrationRegistry`, which creates the one that a profile names. An
  integration turns a level request (the status of a level, registering a level, renaming a level) into the edits of the script files.

A profile knows nothing about `TRVersion`; the studio maps a game version to a profile identifier.

Depends on `TombLib.Scripting` and the four language libraries.
