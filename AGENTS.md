# Repository Agent Guidance

This file provides repository context and coding guidance for agents working in
Tomb-Editor. More specific instruction files and project configuration take
precedence for the files they cover.

## Instruction Precedence

- Preserve compilability and runtime behavior before applying style preferences.
- Follow the most specific applicable instruction file and `.editorconfig`.
- Treat `MUST` and `MUST NOT` as requirements, `SHOULD` as the default
    preference, and `MAY` or `CONSIDER` as optional guidance.
- Do not revert unrelated user changes. Keep edits focused on the requested
    behavior.

## Project Context

- Language: **C#** in a Windows desktop application. `Directory.Build.props`
    sets the target framework and the language version; use only language
    features that the configured `LangVersion` supports.
- This is a level editor suite for several 3D game engines used by the classic
    Tomb Raider series.
- Level formats are grid-based, room-based, and portal-based.
- A room is a spatial container for level geometry and game entities.
- Rooms connect through vertical or horizontal portals aligned with grid
    sectors.
- Portals may be visual (`RoomConnectionInfo.VisualType`) or traversable
    (`RoomConnectionInfo.TraversableType`).
- One grid sector is 1024 units, approximately 2 meters in world coordinates.
- The solution is `Tomb Editor.slnx`. The projects under `Tools/` and
    `TombLib/TombLib.Icons/Tools/IconPipeline` are listed in its Tools folder
    but are not built with it; they build on their own.
- Durable design documentation is in `docs/` (`darkui-wpf.md`,
    `scripting-studio.md`, `tombide.md`, `tomblib.md`, and `wpf-apps.md`). Read
    the file for an area before changing it.

## Repository Workflow

Follow `.github/instructions/codebase-workflow.instructions.md` for the
Codebase Memory MCP workflow before exploring or editing this repository when
the MCP tools are available. If they are unavailable in the current
environment, skip that workflow and use the normal repository search and file
reading tools. Do not treat an unavailable optional service as a blocker, and
mention the fallback when it materially limits repository context.

## Files and Namespaces

- Source and instruction files use Windows CRLF line endings in the working
    tree, end with one trailing newline, and are stored with LF line endings in
    the repository (`.gitattributes`).
- C# source and documentation use ASCII characters unless a file's purpose
    requires Unicode. Do not introduce Unicode punctuation into ordinary source
    comments or instructions.
- Sort `using` directives and namespace declarations alphabetically, using the
    repository's existing case and grouping convention.
- Remove unused `using` directives.
- Prefer imported namespaces over fully qualified framework types when there is
    no ambiguity. For example, use `StringComparison.Ordinal` after importing
    `System` instead of `System.StringComparison.Ordinal`.
- Prefer a file-scoped namespace when a file contains one namespace and no
    language or generated-code constraint prevents it.
- Never edit, reformat, normalize, or delete the catalog files under
    `TombLib/TombLib/Catalogs/` and `NgXmlBuilder/NG/`: an external team curates
    them. That includes line endings and final newlines. Move one only when every
    path that names it is updated in the same change.

## Nullability

- Keep touched code correct under the project's effective nullable configuration.
    Check the evaluated MSBuild property, including imported files such as
    `Directory.Build.props` and `Directory.Build.targets`, the project file, and
    any later overrides before adding a file-level directive. If nullable
    reference types are not already enabled for the project, add exactly one
    `#nullable enable` directive at the top of each touched C# source file.
    Do not add a redundant directive when the project already enables nullable
    reference types. Do not add it to generated or externally owned code unless
    the local instructions explicitly allow editing those files.
- Treat nullable warnings revealed by enabling the directive as part of the
    refactor: fix them in the touched code when practical, or document why a
    warning must remain. The directive enables analysis; it does not by itself
    make code null-safe.
- The per-file directives are a migration aid. Once all projects enable nullable
    reference types globally, remove redundant per-file directives in a
    dedicated cleanup rather than mixing that change into unrelated refactors.
- Use `is null` and `is not null` for null checks unless an intentional
    overloaded equality contract requires otherwise.
- Use nullability attributes such as `[NotNullWhen]`, `[MemberNotNull]`, and
    `[MaybeNullWhen]` when they accurately describe flow and improve the API.
- Use `[return: NotNullIfNotNull("value")]` when a method's return value is
    non-null whenever the named input parameter is non-null.
- Avoid the null-forgiving operator (`!`). Prefer flow analysis, explicit
    checks, annotations, or helper methods. Use `!` only for an invariant that is
    proven but cannot be expressed to the compiler.

## Architecture and Composition

- Keep feature code cohesive and organized by responsibility. Do not split code
    solely by line count; a method that mixes responsibilities, is difficult to
    test, or grows beyond roughly 50 lines is a review signal for extraction.
- Remove duplication when the duplicated behavior is genuinely the same. Use a
    shared helper or service when that reduces maintenance without creating a
    vague utility layer.
- Reuse before writing. Before adding a control, style, service, helper,
    converter or test rig, search the suite for one that already does the job
    and use or extend it; do not write a second version of something that
    exists. When a change meets two copies of the same thing, pull them into
    one shared piece in the lowest project both can reference, in its own
    commit.
- Unify only what truly does the same job. A small option on a shared piece is
    fine; reshaping a piece to serve several purposes is not, when it stops
    having one clear job, its API becomes a set of special cases, or one tool's
    behavior bends to match another's. Then keep two clear pieces.
- TombIDE is the reference for architecture (the messenger, the settings
    framework, composition and services, startup and shutdown). Adopt its
    design where it suits the tool; Tomb Editor, WadTool and TombIDE are
    different tools, so do not force a design that does not fit.
- Prefer modern .NET and C# APIs when they are supported by the target framework
    and preserve the existing behavior.
- Prefer dependency injection seams for new code. Use the temporary
    `TombLib.WPF` service locator only at existing composition boundaries.
- `Editor` (`TombEditor/Editor.cs`, reached through `Editor.Instance`) is a god
    object that is being emptied one slice of state at a time into injectable
    services. Do not add state, events, or members to it, and do not add new
    uses of `Editor.Instance`. New code takes the services it needs by
    injection. When a change reworks state that still lives in `Editor`, move
    that slice into a service as part of the change and leave `Editor`
    forwarding to it until its last caller has moved. Do not move unrelated
    slices in the same change. The slices, their order, the level session and
    the checklist for moving one are in `docs/editor-state.md`.
- TombLib is three projects: `TombLib.Data` (the level and wad data, plain
    .NET, usable alone), `TombLib.Compilers` (the classic and TombEngine level
    compilers and the pathfinding generators, on `TombLib.Data` alone) and
    `TombLib` (the native image decoders, and the renderer and application
    support, on `TombLib.Data`; it does not reference the compilers). Put new
    TombLib code in the layer and project that `docs/tomblib.md` names for it;
    the layering and project graph tests in `Tests/TombLib.Tests/Architecture`
    enforce the map.
- Organize new features as vertical slices when that keeps their models,
    services, views, and tests easy to locate without breaking dependency layers.
- When the intent of a change shifts while it is being built, or an earlier
    step rested on a misunderstanding, review the affected code as a whole
    before finishing. It should read as if the final design had been the plan
    from the start. Watch for shapes the earlier intent left behind: members,
    options, commands, or indirection that only the abandoned design needed,
    and new behavior fitted around a structure that was built for something
    else. Reshape what no longer fits rather than adapting around it. This is
    a review habit, not a reason to rewrite code that still fits the final
    design.

### Feature Slices and Namespaces

- In an application project (`TombEditor`, `WadTool`, `SoundTool`,
    `TombIDE.ScriptingStudio`),
    `Features/<Feature>/` is one user-facing feature: a window, a dock panel, a
    tool pane, or a bar. It holds that feature's views, view models, commands, and
    feature-private services. Put a new feature directly under `Features/`. Do not
    add a kind layer such as `Dialogs/` or `DockableViews/`: the window kind is
    not part of the path, and dialogs are registered in the dialog catalogs
    (`EditorDialogCatalog` in `TombEditor` and `WadToolDialogCatalog` in
    `WadTool.Features.Dialogs`). The slices that already sit in the
    `Features/Dialogs` and `Features/DockableViews` folders of `TombEditor` and
    `WadTool`, and the `Views/` and `ViewModels/` folders of `SoundTool`, stay
    there until a dedicated change moves them.
- A large slice gets sub-folders named by sub-feature (for example a `NodeEditor/`
    or a `LevelScript/` sub-folder), never by layer (`UI/`, `ViewModel/`,
    `Preview/`). Older slices that still use layer or kind folders are not a
    model for new code.
- Code that the editor core, `Commands/`, `Controls/`, or more than one slice
    uses is not a feature. Put it in a top-level domain folder of the project.
    Features depend on the core; the core does not depend on `Features`. Only the
    composition code (catalogs and service registration) references every slice.
    Some older code, such as `Editor.cs` and `Controls/Panel3D`, still references
    `Features` types: do not add references of that kind.
- Libraries group by capability (`Hover/`, `Documents/`, `Navigation/`) or by
    reusable component, not by feature. Put a new shared dialog in a slice
    under `Dialogs/<Name>/` (view, view model, service, and interface). The
    shared dialogs that sit in the `Features/`, `Views/`, and `ViewModels/`
    folders of `TombLib.WPF` stay there until a dedicated change moves them; do
    not add new files to those folders.
- Put a shared control in the library's existing control folder (`Controls/`
    in `TombLib.WPF`, `CustomControls/` in `DarkUI.WPF`) and do not start
    another one. The older `CustomControls/` folder of `TombLib.WPF` is not
    added to. The `Features/` folders that already exist in `TombLib.WPF`,
    `TombLib.Scripting.Wpf`, and `TombLib.Scripting.IrisScript` stay until a
    dedicated change moves them; do not add new ones.
- When the layering rules split a slice across projects on purpose, both halves
    use the same slice name. TombIDE keeps UI-free view models in
    `TombIDE/TombIDE.Presentation/<Slice>/` and views in
    `TombIDE/TombIDE/Views/<Slice>/`, and architecture tests enforce the
    layering. New views go in a slice folder; the views that already sit
    directly in `TombIDE/TombIDE/Views` stay there until they are moved.
- A namespace equals its folder path under the project's root namespace.
    Exceptions: the part files of a partial class keep the namespace of the class
    when they sit in a sub-folder (`TombEditor/Controls/Panel3D/MouseHandler`);
    `TombLib.Workbench.Wpf.Hosting` sets its root namespace to
    `TombLib.Workbench.Wpf`, so its folders have no `Hosting` segment and share
    namespaces such as `TombLib.Workbench.Wpf.Surfaces` with that project.
    `TombLib.Data` and `TombLib.Compilers` set their root namespace to
    `TombLib`, so their folders keep the namespaces they had in `TombLib`
    (`TombLib.Wad`, `TombLib.LevelData` and the others) and a folder can move
    between the three projects without a namespace change. WadTool's animation editor namespace ends in
    `AnimEditor`, because a namespace named `AnimationEditor` would shadow the
    class `WadTool.AnimationEditor` (CS0118). Existing files that differ keep
    their namespace until they are moved deliberately.

### Moving Files and Types

- A move or rename is its own commit and contains only the move. Content edits
    (renames inside files, deduplication, comment rewrites) go in separate
    commits before or after it.
- A move commit uses `git mv` and updates everything that names the old place:
    namespaces, `using` directives, `x:Class`, `clr-namespace`, and
    `d:DesignInstance`; `component/<old path>` pack URIs in XAML and tests; the
    path-keyed files `Tests/TombEditor.Tests/Characterization/Goldens/CommandCatalog.txt`,
    `Tests/DarkUI.WPF.Tests/Goldens/host-allowlists.json`, and
    `Tests/DarkUI.WPF.Tests/Goldens/spacing-ratchet.json` (keyed by XAML path);
    workflow `paths-ignore` entries, test skip lists, and `Tools/ViewRender`
    links.
- Regenerate the generated files in the same commit and do not edit them by
    hand: the DarkUI.WPF goldens and the token table with `DARKUI_REGENERATE=1`
    (see `docs/darkui-wpf.md`) and the characterization goldens such as
    `CommandCatalog.txt` with `TE_UPDATE_GOLDENS=1`.
- `host-allowlists.json` and `spacing-ratchet.json` are kept by hand. A move
    renames the keys of the moved files and keeps their counts; the diff of
    those files shows only renamed keys. `SPACING_RATCHET_UPDATE=reset` rewrites
    every count from the tree, so review its diff for changes outside the moved
    files. `SPACING_RATCHET_UPDATE=1`
    is only for lowering counts after a margin conversion: it never adds a file,
    so it cannot handle a move.
- Build the tools that the solution does not cover: `Tools/ViewRender`,
    `Tools/ViewRender/StudioViews`, `Tools/DarkUiAbRender`,
    `Tools/DependencyAudit`, `Tools/AgentReference`, and
    `TombLib/TombLib.Icons/Tools/IconPipeline`.
    Search `Tests/`, `Tools/`, `.github/`, and `Installer/` for the old path and
    namespace, and compile to catch name shadowing (CS0118) when a namespace
    gains a new sibling.

## Formatting

### Indentation

- Follow the root `.editorconfig`. C# files use four spaces and no tabs, except
    where the next rule says otherwise.
- The root `.editorconfig` applies tabs to the C# files of all `TombIDE*`
    projects and of the `TombLib.Scripting*` libraries, to the tests of both
    (`Tests/TombIDE.*` and `Tests/TombLib.Scripting*`), and to the XAML under
    `TombIDE/`. Do not convert those files to spaces.
- Do not mix tabs and spaces for indentation. Use spaces for alignment only
    when the file's established format requires it.

### Braces

- Use braces for every multi-statement block.
- A single-statement body may omit braces only when it remains a simple,
    separately indented statement. In an `if` / `else if` / `else` chain,
    braces may be omitted only when every branch is a single physical line:

```csharp
if (condition)
    return;
```

- Use braces when a body contains another control-flow statement, when the
    condition or body spans multiple physical lines, or when the block is
    otherwise easier to read with braces. A single logical expression formatted
    across multiple physical lines counts as a multiline body.
- If one branch of an `if` / `else if` / `else` chain uses braces, all branches
    use braces. If all branches are simple single-line statements, all branches
    may omit braces. Put `else` and `else if` on their own line immediately
    after the preceding closing brace, with no blank line between them.
- Put opening braces for classes, methods, properties, block-scoped namespaces,
    anonymous delegates, and block-bodied lambdas on the next line.
- An empty block must always be written on one line as `{ }`, including empty
    methods, constructors, properties, delegates, and lambdas.

### Line Breaks and Spacing

- Separate logically distinct member groups and statement groups with blank
    lines. Keep a declaration next to its immediate use when they form one unit.
- Within a method, group statements by responsibility. Keep setup and local
    declarations together, separate callback or event configuration from the
    operation it controls, and separate independent actions, synchronization or
    cleanup steps, and their assertions with blank lines. Do not use blank lines
    to split statements that form one immediate operation.
- Put a blank line before a new control-flow step and after a completed block
    when more code follows in the same scope. Do not add a blank line immediately
    before the enclosing closing brace. Keep `else`, `else if`, and the `while`
    clause of a `do` statement attached to the preceding block without a blank
    line, while keeping each keyword on its own line.
- Separate consecutive guard statements with blank lines when they are distinct
    checks. Do not add blank lines inside a single logical condition or statement.
- Blank lines must contain no spaces or tabs.
- Put spaces around binary operators and after commas. Put one space between
    `if`, `for`, or `while` and its opening parenthesis.
- Break long expressions only when it improves readability. Align continuation
    lines with the expression's indentation. Keep chained calls on one line when
    they are approximately 150 characters or less; wrap longer or less readable
    chains.
- Keep early exits and single-statement conditions on separate lines rather than
    writing `if (condition) return;`.

## Naming

- Use PascalCase for public types, methods, constants, properties, events, and
    enum members.
- Use camelCase for locals. Prefix private fields with an underscore, such as
    `_editor` or `_primaryControlFocused`; locals do not use that prefix.
- Prefix private or internal static fields with `s_`, such as `s_cache` or
    `s_logger`. For thread-static fields, use `t_` instead, such as `t_buffer`.
    Keep constants and static properties in PascalCase; these are not instance
    or static field prefixes.
- Prefix interfaces with `I`, such as `IEditor`.
- Use clear descriptive names and avoid Hungarian notation. Short names are
    acceptable for conventional meanings such as `x` for a coordinate or `i` for
    a local counter.
- Do not use one-letter variable names unless the short name has a clear,
    conventional meaning.
- Do not repeat the containing type's name in a member when the context already
    supplies it. Prefer `ObjectBrushHelper.BeginStroke()` to
    `ObjectBrushHelper.BeginObjectBrushStroke()`.

## Members and Access

- Prefer private fields and expose state through the smallest suitable property
    or method. Use `readonly` for dependencies and state that does not change.
- Prefer `var` when the initializer makes the type obvious. Use an explicit
    type when it improves clarity, communicates a conversion, or the type is not
    apparent from the initializer.
- Use the `f` suffix and a decimal point for floating-point literals, including
    whole values such as `2.0f`.
- Consider `record` or `record struct` for immutable value-like data when that
    matches the surrounding API.
- Prefer an expression-bodied member for one short expression, including a
    constructor with one assignment or method call. Keep a short expression on
    one line when the declaration remains readable. A two-line arrow is
    acceptable when wrapping the declaration or arrow improves readability, but
    do not split an ordinary expression itself across physical lines. Use a block
    body when an ordinary expression or logic spans multiple physical lines, even
    when it is one logical expression.

```csharp
private string GetDisplayName(Item item)
    => item.Name;
```

- A multiline signature alone does not require a block body when a two-line arrow
    remains readable. Keep switch expressions and target-typed `new(...)`
    attached to the method signature when the result remains readable, including
    a switch expression whose arms occupy multiple physical lines. Wrap the
    expression or use a block body when it becomes too long or otherwise hard to
    read.
- A `?:` ternary that wraps onto multiple lines is multiline logic and uses a
    block body rather than a multiline arrow.
- Prefer target-typed `new(...)` when the target type is already clear from the
    assignment, field, parameter, or return type.
- Group fields by responsibility. Add a short `//` heading only when a large
    field block would otherwise be difficult to scan.
- When a constructor has several independent dependencies or repeated settings,
    consider a settings or composition object. Keep simple data-model
    constructors direct.
- Prefer collection expressions such as `[]`, `[item]`, and `[.. items]` when
    the target type supports them and the materialization has the same semantics.
    Keep `.ToList()` or `.ToArray()` when a long query is clearer that way.

## Control Flow and Syntax

- Reduce nesting with early returns, guard clauses, and breaks when they improve
    readability without hiding important control flow.
- Prefer LINQ and lambdas for clear collection transformations without side
    effects. Use loops for complex stateful logic, hot paths, or code that is more
    readable imperatively.
- Prefer pattern matching over separate type checks, casts, and equivalent
    branching when it keeps the intent clear and removes redundant code.
- Use `ArgumentNullException` guards only for parameters declared nullable
    (`string?`) where a null value is a plausible caller error. Do not guard
    non-nullable parameters: the compiler's static analysis is the contract, and
    a runtime guard on a non-nullable parameter is redundant ceremony.
- Prefer framework guard helpers such as
    `ArgumentNullException.ThrowIfNull(argument)` and
    `ArgumentOutOfRangeException.ThrowIfNegative(value)`,
    `ThrowIfZero(value)`, or `ThrowIfLessThan(value, minimum)` when they
    preserve clear behavior. Use manual validation for compound or
    domain-specific constraints when it is clearer.
- Catch exceptions only at a boundary that can recover, translate, or add useful
    context. Log caught exceptions with NLog where appropriate; do not catch only
    to log and silently continue.
- Log warnings caused by user actions through NLog with enough context to
    diagnose the condition.

## Comments and Documentation

- Use short `//` comments for inline explanations. Block comments are rare;
    XML documentation is the exception for public API documentation.
- Prefer meaningful names and clear code over comments that merely restate the
    implementation.
- Add XML documentation to public classes, methods, and properties by default
    when their purpose or contract is not obvious. Document private members only
    when their behavior is complex or non-obvious.
- In XML documentation, use `<see langword="null"/>`,
    `<see langword="true"/>`, `<see langword="false"/>`, and
    `<see langword="default"/>` for language keywords. Use `<c>-1</c>` for
    literal values when appropriate.
- Use brief section comments to divide a complex method only when extracting a
    helper would not improve the design. Descriptive comments end with a period.
- Comments, XML documentation, project-file and workflow comments, README text,
    test names, and assertion messages state durable behavior or rationale in
    plain words. They do not cite plans, phases, steps, review rounds, lanes,
    design or ticket ids, owner decisions, dates, "today", or preview package
    versions. Keep compatibility rationale such as byte-compatible output, a
    cross-process mutex name, file names pinned by packaging, and serializer type
    names. `RepositoryHygieneTests` checks these patterns in source, project, and
    workflow comments.
- Check a "not built yet", "later step", or "temporary" claim against the code:
    delete it when the work is done, otherwise restate it as the current limit.
- Do not leave commented-out code or wholly commented-out files; git keeps the
    history.
- Durable hand-written documentation lives in `docs/` and describes how things
    work and why, without step numbering, review rounds, or dates. Plans,
    reviews, inventories, and parity trackers do not belong in the repository.
    Generated documentation lives next to its generator input
    (`DarkUI/DarkUI.WPF/Theming/darkui-token-table.md` beside
    `darkui-tokens.json`) and is regenerated, never edited by hand.
- READMEs do not state the target framework, counts that go stale, commit hashes
    as examples, or machine paths. `Directory.Build.props` is the source of truth
    for the target framework and the shared package versions; other versions are
    in the project files.

## Code Organization

- Group related actions in large methods when extraction is not practical, and
    separate the groups with blank lines or short section comments.
- Place frequently reused constants and static helpers near the top of the
    class. Keep method-local constants inside the method that owns them.
- Prefer one top-level type per file. Multiple types may share a file when they
    are small and strictly coupled.
- Use partial classes only to separate responsibilities that still belong to
    one cohesive type. Extract a helper or service when the responsibility is a
    separate abstraction.
- Keep generated code and designer-managed files under their normal ownership
    boundaries. Avoid hand-editing them unless the task specifically requires it.
- Before calling code unused, search for the type name, the file name, the type
    name without an `Extension` suffix in `*.xaml`, folder and file-name literals
    built at runtime, `*.Designer.cs`, `*.resx`, pack URIs, project-file items,
    tests, and `Tools/` (including `Tools/ViewRender`, which the solution does not
    build). A type whose only callers are tests is dead: delete it with its tests
    in one commit. Data files that users load, such as sound and engine catalogs,
    are not dead because no C# reads them by name. Keep a picture file when a
    project item uses it (`Resource`, `EmbeddedResource`, `Content`, `None`
    copied to the output, or `ApplicationIcon`, wildcards included), or when a
    `.resx` file reference, a pack URI, a runtime path, or a `TombLib.Icons` id
    (`Category/Name`) in code or XAML uses it. The icon PNGs
    of `TombLib.Icons` are generated from its SVGs and are never deleted on
    their own. `Export-LegacyIcons.ps1` reads a pinned commit and is not edited
    to follow renames in the working tree.
- Names that are persisted by type name stay as they are. `ConfigurationBase`
    serializes with the runtime type, so the class names of configuration types
    are never renamed (moving one to another namespace is fine). Settings stores,
    session-state records, and anything else persisted by type name keep their
    names too; check the serializer before moving or renaming such a type.
- Avoid methods or properties that only forward to another member without
    adding behavior, validation, abstraction, or meaningful domain terminology.
    Keep forwarding members when they intentionally hide implementation details
    or provide a stable feature-level API.
- Before adding a generic helper to a feature class, search for an existing
    shared helper. If none exists, place it in the narrowest suitable shared
    library or dedicated module.
- For broad WPF helpers such as `FindAncestor()`, check existing helpers first.
    Otherwise use the narrowest suitable library among `TombLib`,
    `TombLib.Scripting`, `TombLib.WPF`, and `DarkUI.WPF`.

## User Interface

- The user interface is WPF only. Do not add WinForms code: no `UseWindowsForms`,
    no `System.Windows.Forms` reference and no `ElementHost`. The architecture
    tests and `Tools/DependencyAudit` guard against it.
- Use `TombLib/TombLib.WPF/Views/GeometryIOSettingsWindow.xaml` and its view
    model (`TombLib/TombLib.WPF/ViewModels/GeometryIOSettingsWindowViewModel.cs`)
    as the local reference for new WPF view structure and service usage, not
    for folder placement.
- Use MVVM for WPF views and controls by default. Keep presentation state,
    commands, and workflow logic in ViewModels. Direct control logic is an
    exception for genuinely performance-critical or high-frequency controls
    where MVVM overhead is measured to be material; keep domain logic and
    reusable services outside the control where possible.
- In WPF ViewModels, use `ILocalizationService` from `TombLib.WPF` for
    user-visible text and localized properties.
- In WPF XAML views, use the `LocalizeExtension` markup extension from
    `TombLib.WPF` for localized dependency-property values instead of hard-coded
    user-visible strings.
- Use XAML behaviors when they keep view interaction logic maintainable and
    reduce unnecessary code-behind. Do not use behaviors for complex domain
    logic or when the resulting XAML is harder to understand than a small,
    direct code-behind or ViewModel implementation.
- Put new generic reusable WPF controls in `DarkUI.WPF`.
- Prefer CommunityToolkit functionality whenever it provides a suitable
    implementation for the need. Use it over equivalent hand-rolled code,
    including when it makes the implementation more concise or clearer.

## Performance

- In 3D rendering and other known hot paths, avoid repeated expensive work and
    cache reusable data within the operation. Measure when the tradeoff is not
    obvious.
- Batch or defer bulk updates when individual notifications would cause event
    floods. Preserve the event contract expected by existing subscribers.
- Use `Parallel` only for independent, CPU-bound, thread-safe work where its
    overhead is justified. Do not parallelize UI-bound, shared mutable, or
    inherently serial operations.

## Testing

- Add a unit test only when it guards real behavior that could regress
    unnoticed. Do not add tests that pin one id, value, or property of the code,
    or that restate the implementation.
- Put a test in the existing test project that covers the production project
    (`Tests/<Project>.Tests/`; every test project lives under `Tests/`,
    including `WadTool.Tests` and `SoundTool.Tests`), in a folder that mirrors
    the folder of the type under test. Some test projects cover several
    projects: `TombLib.Scripting.Tests` has a folder per scripting library,
    and `TombIDE.Core.Tests` covers `TombIDE.Core` and `TombIDE.Presentation`.
    Do not create a new test project for one test, and do not create topic
    folders. Test infrastructure goes in `Infrastructure/` of the test project,
    or in `Tests/Shared/` when two test projects use it.
- A test project file lists only what is its own: its references, its linked
    sources and the packages that not every test project uses.
    `Tests/Directory.Build.props` gives every test project its own output
    folder, implicit usings, the shared test packages (MSTest, the test SDK and
    coverlet) and the MSTest global using; the package versions are properties
    in the root `Directory.Build.props`. `Tools/Directory.Build.props` gives each
    build tool under `Tools/` its own output folder and implicit usings; a tool
    that needs a test package, such as ViewRender or DarkUiAbRender, references
    it itself. The project files of ViewRender, StudioViews, and
    DarkUiAbRender restate those settings, because the compare scripts copy
    them into worktrees of older commits, where the props file does not exist
    yet.
