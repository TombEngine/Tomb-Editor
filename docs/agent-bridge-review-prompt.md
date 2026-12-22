# Prompt: review the MCP interface of the Tomb Editor suite

Copy everything below the line into a new session of the agent.

---

You are reviewing the MCP interface (the "agent bridges") of the Tomb Editor suite. The question to answer is: **what would
make this interface better for an AI agent that builds levels with it?** Look for bugs, gaps, misleading texts and needless
effort.

## Where to work

- Start from the branch `claude/windows-checks` of this repository. Make your own branch from it.
- Five bridges with about 310 commands: Tomb Editor (155), WadTool (68), TombIDE projects (41), SoundTool (25), TombIDE
  scripting (21).

## Read first, in this order

1. `AGENTS.md`: the rules of the repository.
2. `docs/agents.md`: the design of the bridges and the rules that every command follows.
3. `docs/connect-an-agent.md`: what the user and the agent see.
4. `docs/open-work.md`, above all "Agent commands" and "Commands and MCP": what is already known. Do not report
   those again; say it when you can add something new to one of them.
5. `docs/agent-bridge-report.md` and `docs/agent-bridge-report-2.md`: what two real level builds found.
6. `docs/agents/*-commands.md`: the generated reference of every command.
7. `docs/first-level-walkthrough.md` and `docs/level-building-guide.md`: how an agent is meant to work.

The shared bridge is in `TombLib/TombLib.Workbench/AgentBridge`. The commands are in `TombEditor/Commands`,
`WadTool/Commands` and the matching folders of TombIDE and SoundTool. The reference comes from `Tools/AgentReference`.

## Part 1: check the known findings

Go through the 11 findings of `docs/agent-bridge-report-2.md`. For each one:

- Confirm or correct the cause in the code. Parts marked "read" were not tested. Do not take them for granted.
- Say where else the same mistake is. Examples: other `Equals` methods in the file watcher, other boxes that lose
  their order in a compiler, other paths that are stored in full.
- Propose the smallest safe fix, and the test that would have caught it.

## Part 2: review the whole interface

Judge every area below. Give examples with command names. If an area is fine, say so in one line.

1. **Finding the right command.** Can an agent that knows only one tool find what it needs in another? Which texts should
   name a command of another bridge? Are there commands that do nearly the same thing?
2. **Same thing, same name.** Compare the names of arguments and answer fields across all five bridges: ids, rooms, areas,
   paths, units, paging, fingerprints. List every place that differs without a reason.
3. **Descriptions.** Would a model that has never seen the program use the command correctly from the text alone? Look
   for missing units, missing limits, hidden conditions, and texts that promise more than the code does.
4. **Errors.** Does each refusal say what was wrong, what was expected and what to do next? Look for errors that
   leave no way out through the tools, like a missing texture whose path cannot be changed.
5. **Round trips and size.** Which common tasks need many calls or very large answers? Where would paging, a filter, a
   short form or one combined command help?
6. **Batches.** Which commands cannot be in a batch, and is that written down? Can one bad item stop a large batch without
   a way to skip it?
7. **Safety.** Look at what each mode allows (Ask, Auto, Full control), at the approval texts, at undo, and at what is lost
   when something fails halfway. Is any command that deletes, overwrites or starts a program allowed too easily?
   Is any harmless one asked for too often?
8. **Checks against the game.** Compare `level.check`, `level.playability`, `lights.check`, `seams.list` and `wad.validate`
   with what the compilers really write. What can all of them pass while the level is broken in the game?
9. **Several tools at once.** What happens when WadTool, an image editor or a script changes a file that Tomb Editor
   has open? Look for crashes, stale data and lost changes, also on background threads.
10. **MCP itself.** Tool annotations, structured answers, pictures, progress, cancelling, `tools/list_changed`, resources and
    prompts. What is missing that common MCP clients use?
11. **Documentation and tests.** Do the references, the guide and the walkthrough match the code? Which workflows have no
    test from start to end?

## Part 3: walk through real tasks

Follow each task through the commands, on paper if you cannot run the tools. Write down every call that is needed, and
every place where an agent would get stuck, guess, or leave the tools:

1. An empty folder to a finished small level that runs.
2. A new 3D model with its own texture to a solid object in the level.
3. Changing a texture and a model on disk while the level is open.
4. A door that needs two keys, tested in the game.
5. Lighting a large cave so that it is neither flat nor too dark.
6. Build, start the game, find an error in the log, fix it, and start again.
7. Moving or renaming a project, then building it again.
8. Coming back to a level on another day and learning what is in it.
9. Working beside a user who edits the same level.

## Rules

- **Report first.** Do not change product code or tests until the owner has chosen what to fix.
- Never push to `master`, `develop` or a branch that is not yours. Open no pull request, and write nothing on GitHub issues.
- On Linux the WPF tools and their tests cannot run (`docs/linux-builds.md`). Do not claim that something works in the tools
  or in the game if you only read the code.
- Mark every finding as **reproduced**, **covered by a test you ran**, or **only read in the code**.
- Do not invent problems to fill the list. Ten findings that matter are better than fifty small ones.
- Do not propose to weaken the switches, the approvals or the modes to save calls.

## What to hand back

1. **Summary:** five sentences at most, for the owner. Say how solid the interface is and what to fix first.
2. **Table of findings**, most important first: number, what, kind (bug, gap, text, comfort), weight (high, medium,
   low), effort (small, medium, large), how it was checked.
3. **One section per finding:** what an agent does, what happens, what should happen, the cause with file and line, the
   proposed fix, the test for it.
4. **The 11 known findings:** confirmed, corrected or already fixed.
5. **The nine tasks:** the number of calls for each, and where an agent gets stuck.
6. **Not checked:** what needs Windows, the game or a decision of the owner.
