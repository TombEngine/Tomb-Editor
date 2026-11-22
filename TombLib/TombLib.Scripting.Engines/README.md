# TombLib.Scripting.Engines

Purpose: the engine layer of the scripting libraries (`net8.0`, UI-free). It references the core and every language library, which no
language library may do, so it is the one place where an engine can combine languages (ClassicScript and Lua, TRX and Lua, ...).

- `Profiles/`: one JSON file per engine (`tr4`, `trng`, `tr2`, `tr3`, `trx`, `ten`), embedded in the assembly, the schema that documents
  the format (`Schemas/engine-profile.schema.json`), and `ScriptEngineProfileReader`, which reads a profile and reports every problem as an
  issue instead of throwing (unknown language or builder, a binding root that leaves the script folder, options a language rejects, a duplicate
  binding).
- `Building/ScriptBuilderRegistry`: creates the builder that a profile names (`ngScripter`, `ngCenter`, `tr4Script`, `gameFlow2`, `gameFlow3`).
- `Languages/BuiltInScriptLanguages`: one instance of each language.

The engine script integrations and their registry follow in phase 6 of the scripting studio plan. A profile knows nothing about
`TRVersion`; the studio maps a game version to a profile identifier.
