# Agent command references

Writes the command reference of every agent bridge of the suite into `docs/agents` (`<tool id>-commands.md`): for every
command that an agent can reach, its id, kind, title, what Auto does with it, its description, and the fields of its
arguments and its answer. [Connect an agent](../../docs/connect-an-agent.md) links them.

```sh
dotnet run --project Tools/AgentReference -p:Platform=x64
dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check
```

The first writes the references that changed; the second writes nothing and exits with 1 when a reference is stale.

Each program composes its catalog for the reference without its window (`TombEditorAgentReference`,
`WadToolAgentReference`, `SoundToolAgentReference`, `ProjectAgentReference` and, for the Scripting Studio, `StudioAgentReference` in the `Agent`
folders of the programs),
and `AgentCommandReferenceWriter` in `TombLib.Workbench` writes the Markdown. The tool runs on the base .NET runtime
alone, on Windows and on Linux: its transitive framework references are off, so a catalog that reached a WPF type would
fail here.

A test of each program fails when the committed reference differs from what its catalog gives, and a test on Windows
compares the catalog of the reference with the one of the running program, so a command group that the program gains
and the reference lacks is found. The Scripting Studio of TombIDE runs its commands only for an open project, so its
reference is made from the classes that describe them, without the services that run them.
