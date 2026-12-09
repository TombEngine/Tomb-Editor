# Color themes

Every Tomb Editor tool paints its windows with a color theme: Tomb Editor, Wad Tool, Sound Tool, and the Scripting Studio of TombIDE. A theme is a
Visual Studio Code color theme file, so any theme that you have for VS Code can be used, and a theme that you write for these tools also works in VS
Code. The same theme colors the windows and the script editors.

## Choosing a theme

| Tool | Where the picker is |
| --- | --- |
| Tomb Editor | Tools > Editor options, tab "User interface", group "Theme" |
| Wad Tool | Tools > Options, tab "General", group "User interface", "Theme" |
| Sound Tool | Tools > Options, "Theme" |
| TombIDE | Scripting Studio: Options, page "Theme" (a list, with the code of each language shown in the selected theme beside it) |

- Selecting a theme in the list shows it at once, in every window of the tool. **Cancel** (or closing the window) puts the stored theme back; **Apply**
  or **OK** stores the choice, and the tool starts on it the next time. With **Use this theme in all apps** checked, the other tools follow (see below); unchecked, a tool keeps its own choice.
- The list has the DarkUI themes (Dark, Light, Black, Classic, Dark (Original)), the bundled themes (TombIDE, VS Code, One Dark Pro, Tokyo Night,
  Ayu) and, under "Your themes", the files that you dropped in your themes folder.
- **Open themes folder** opens the folder in Explorer. **Reload** reads it again (the tools watch the folder too, so a file that you drop there
  or edit shows up by itself, except on some network drives).
- One theme colors everything: the panels, the controls, the script editors and the code. There is no separate setting for the code colors.

## One theme for all the tools

**Use this theme in all apps**, under each picker, gives Tomb Editor, Wad Tool, Sound Tool and TombIDE one theme. Apply a theme with the box checked
and every tool that has the box checked shows it, the ones that are running too (within a second). Uncheck it in a tool to give that tool a theme of
its own; the others keep the shared theme. The colors of the 3D and 2D views of Tomb Editor (tab "View colors") stay with Tomb Editor.

The box is checked by default. The first time each tool starts after the update, it checks the box only when its theme is the shared theme (or when it
is the first tool to start, whose theme becomes the shared one), so an update changes no theme. The shared theme is kept in
`Configs\SuiteTheme.json` beside the programs (the new TombIDE, `TombIDE.Wpf.exe`, uses the same file unless it is started with its own
configuration folder). A tool that does not have the shared theme (a theme file that only one tool has in its themes folder) shows the DarkUI theme
that the theme is based on: its `darkui.base`, or Dark, Light or Black by its kind.

## Your themes folder

Drop files in the folder, not in its subfolders. The folder is created when a tool first starts.

| Tool | The folder |
| --- | --- |
| Tomb Editor, Wad Tool, Sound Tool, TombIDE (the one with the WinForms start window) | `Configs\Themes` beside the program, shared by all of them: drop a theme once and every tool lists it |
| The new TombIDE (`TombIDE.Wpf.exe`) | `Themes` inside its configuration folder: `%APPDATA%\TombIDE\WpfPreview` unless you start it with `--config-dir <folder>` or set `TOMBIDE_WPF_CONFIG_DIR` |

Two kinds of file are read:

- **`.json`**: a VS Code color theme file (the format of the files in VS Code's `themes` folders). Its id is `user.<file name>` in lower case, and its label
  is the `name` in the file, or the file name when there is none. A file that has an `include` takes the colors of the included file too (the colors of the code and of the
  windows); the including file wins a key. Only the `darkui` section is read from the file itself, not from an included file.
- **`.vsix`**: a VS Code extension package. Every theme that its `package.json` lists under `contributes.themes` is added, with the id
  `user.<file name>.<theme name>` (lower case, the theme name as a slug); an entry needs a `path` and a `uiTheme` of `vs`, `vs-dark`, `hc-black` or `hc-light`. The package is unpacked beside the themes folder, in `Cache\ThemeExtensions` (at most 64 MB and 2000 files);
  deleting the package removes its cache.

A `themes.json` in the folder is skipped, together with the files it lists: older versions kept a copy of the bundled themes there.

## What the colors do

Windows, menus, buttons, lists and the other controls take their colors from the VS Code keys of the file (`editor.background`, `foreground`,
`button.background`, `focusBorder`, `list.activeSelectionBackground`, and so on). A key that the file leaves out gets the default that VS Code itself
has for a theme of that kind, so even a file with three colors gives a complete theme. The kind comes from `type` in the file (`dark`, `light`, `hc`
or `hcLight`; the `uiTheme` of a `.vsix` entry wins; with neither, the lightness of the background decides). The two high contrast kinds use VS
Code's high contrast defaults.

### The darkui object

VS Code ignores a top-level `darkui` object, so you can use it for what VS Code has no key for. It sets DarkUI colors by token name (for example
`Color_Status_Success_Background`; the names are in `DARKUI-WPF-TOKEN-TABLE.md` of the repository), each value written `#RRGGBB` or `#RRGGBBAA`:

```json
{
  "name": "Sparse Teal",
  "type": "dark",
  "colors": { "editor.background": "#0d2b2b", "focusBorder": "#3ad1b5" },
  "darkui": {
    "Color_Status_Success_Background": "#1f7a6b",
    "textRendering": "aliased"
  }
}
```

`textRendering` is not a color. It chooses how text is drawn in the windows of the tool: `auto` (the default), `grayscale`, `cleartype`, or `aliased` (plain
pixelated text, as Windows XP drew it). Only the file itself is read for `darkui`, not an included file.

`base` is not a color either. It names a DarkUI theme (`darkui.dark`, `darkui.light`, `darkui.black`, `darkui.classic` or `darkui.dark-original`) whose
colors fill everything your file leaves out, instead of VS Code's defaults. A theme that only sets the code colors and the editor background then gets the
panels, the status bar and the controls of that DarkUI theme:

```json
{
  "name": "My Code Colors",
  "type": "dark",
  "darkui": { "base": "darkui.dark" },
  "colors": { "editor.background": "#2c2c2a", "editor.foreground": "#dcdcdc" },
  "tokenColors": [ { "scope": "comment", "settings": { "foreground": "#75715e" } } ]
}
```

Every key and every `darkui` color of your file still wins over the base. The TombIDE themes of the list (VS15, Monokai, Obsidian, NG Center, SharpLua
Classic, Tomorrow and Tomorrow Night) are made this way. A `base` that is not one of the five ids is an issue, and the file then takes VS Code's defaults.

## Issues

When a file cannot be used completely, the picker shows a box under the list: "Some themes could not be used." with one line for each problem, as
`file name (line:column): what is wrong`. A problem never stops the tool or the other themes.

- A file that is not valid JSON, or a `.vsix` that cannot be opened, is **not listed**: fix the file and the list updates by itself.
- A wrong `type`, a name in `darkui` that is not a DarkUI token, a value that is not a color, a bad `textRendering` or an unknown `base` is an issue of a theme that **is
  listed**: the theme works, and the setting that is wrong is ignored (a bad `textRendering` draws as `auto`).
- Two files with the same id: the first one wins and the other is reported.
- The line `<id> (missing)` means that the theme you chose is not in the folder (you deleted or renamed the file, or the folder is on a drive that is
  not there). The tool shows Dark meanwhile, keeps your choice, and applies the theme when the file comes back. Choosing another theme replaces the
  choice.

Editing the theme that is applied recolors the tool as soon as you save the file.

## Brightness

The "UI brightness" setting of the Dark theme is gone. A tool that had Dark with a brightness of 75 percent or less starts on **Black** once
after the update; a brighter setting stays on Dark. The old value is then ignored.

## What does not follow the theme

The windows that are drawn with WPF follow the theme: the Scripting Studio, the options windows and most dialogs of the tools. The windows that
are still Windows Forms do not: the frame of the WinForms TombIDE (its start window and shell), the Windows Forms dialogs of the tools that are
built with the TombLib.Forms controls, and the Windows Forms panels inside the Tomb Editor window. They keep the DarkUI colors of Windows Forms,
which are always dark. That is on purpose: the Windows Forms colors are derived from one base color and
their images are drawn for a dark background, so a light theme would not look right there. The Theme page of the WinForms TombIDE says
so under its picker. The windows that are being moved to WPF join the theme as they move.

## For maintainers

The sections below describe the bundled folder. The themes in it are content of the `TombLib.Theming.Wpf` project: they are copied to
`Resources/Themes` next to the application (without this README), and the theme catalog of the application (`AppThemeService`) reads them.
`themes.json` lists every bundled theme with its id, label, kind (`uiTheme`) and path. It works like the `contributes.themes` list of a VS Code
extension: the `uiTheme` value is authoritative and overrides a file's own `type` (Tokyo Night Light declares `"type": "dark"` upstream, and Ayu
Light has no `name`). The loader and the catalog are `ThemeFileLoader` and `ThemeCatalogWatcher`; the design is in `DARKUI-WPF-R9-PLAN.md`.

## Folders

| Folder | Content | License |
| --- | --- | --- |
| `TombIDE/` | The old TombIDE color schemes converted to this format (see below) | Same as this repository |
| `VSCode/` | VS Code's default themes; `dark_vs.json` and `light_vs.json` are only include bases, not listed themes | MIT, Microsoft (`VSCode/LICENSE.txt`) |
| `OneDarkPro/` | One Dark Pro | MIT, Binaryify (`OneDarkPro/LICENSE.txt`) |
| `TokyoNight/` | Tokyo Night and Tokyo Night Light | MIT, Enkia (`TokyoNight/LICENSE.txt`) |
| `Ayu/` | Ayu Light | MIT, Ike Kurghinyan (`Ayu/LICENSE.txt`) |

Upstream files are byte-identical copies of the pinned commits listed in `ExternalResources.md`; do not edit
them. One local change is recorded: `TokyoNight/tokyo-night-light-color-theme.json` has `"type": "light"` (upstream says `"dark"` over a light background, which the editor chrome reads as a dark theme; the file is otherwise identical to the pinned commit, and `uiTheme` in `themes.json` already says `vs`). To update one, download it again from a newer commit, keep its license file next to it and update the
commit in `ExternalResources.md`. Before adding a theme, read its license file: only themes whose license allows
redistribution outside VS Code may be added. Themes that VS Code ships from Colorsublime (Monokai, Monokai
Dimmed, Abyss, Kimbie Dark, Quiet Light, Red) are deliberately not bundled because their upstream licenses
could not be verified. Theme labels avoid other companies' product names (the converted "Visual Studio 2015"
theme is labeled "VS15").

## Token scopes of the TombIDE languages

The IrisScript, GameFlowScript and TRX highlighters tag text with these TextMate scopes, so any VS Code theme
colors them through the standard scope roots; the language suffix lets a theme target one language. The
converted `TombIDE/` themes set exactly the old colors on the suffixed scopes, so they look as before.

| Old category | Scope (followed by `.irisscript`, `.gameflow` or `.trx`) |
| --- | --- |
| IrisScript Sections, GameFlowScript Sections | `entity.name.tag.section` |
| IrisScript StandardCommands, GameFlowScript Properties | `support.function.command` / `support.function.property` |
| IrisScript NewCommands, GameFlowScript SpecialProperties | `entity.other.attribute-name.command` / `.property` |
| IrisScript References (mnemonics, `$` hex values, `#DEFINE` and friends) | `constant.language.mnemonic`, `constant.numeric.hex`, `keyword.control.directive` |
| IrisScript and GameFlowScript Values (IrisScript quoted strings too) | `string.unquoted.value`, `string.quoted.double` (IrisScript) |
| GameFlowScript and TRX Constants | `constant.language` |
| TRX Collections | `entity.other.attribute-name.collection` |
| TRX Properties | `support.type.property-name` |
| TRX Values | `constant.numeric` |
| TRX Strings (the escapes in them too) | `string.quoted`, `constant.character.escape` |
| Comments | `comment.line.semicolon` and `comment.line.double-slash` (IrisScript), `comment.line` and `comment.block` (GameFlowScript), `comment` (TRX) |
| IrisScript assignment sign | `keyword.operator.assignment`, which keeps the plain text color so no `keyword.operator` rule of another language leaks into it |

Lua uses its TextMate grammar's own scopes and the Lua language server's semantic tokens.

## How a token gets its color

- The text that the grammar tags is colored by the token rules of the theme (`tokenColors`) through `TextMateScopeResolver`, one scope
  push at a time, as VS Code does.
- The semantic tokens of the language paint over it, through `ScriptSemanticTokenStyleResolver`: first the `semanticTokenColors` of the
  theme (`function`, `variable.defaultLibrary`, `function:lua`, ...) through the CodeKit `ThemeSemanticTokenStyleResolver`; a token that
  no such rule styles takes the scope that the language gives its type (`ISemanticTokenScopeMap`; IrisScript: `ngCommand` is
  `entity.other.attribute-name.command.irisscript`) and the color that the token rules of the theme give that scope. Any VS Code
  theme therefore colors IrisScript, and a theme may still override one token type with a semantic rule.
- A command of the classic TR4 script (`classicCommand`, scope `support.function.command.irisscript`) and a command that TRNG added
  (`ngCommand`, `entity.other.attribute-name.command.irisscript`) are two token types, so a theme colors them apart. Every theme of the
  application does (a test measures the CIEDE2000 difference of the two colors, at least 10), and the ten VS Code themes that carry no
  IrisScript rule do through their ordinary function and attribute-name rules. The language service tells the two apart, so the studio
  reports the open documents of an IrisScript binding to it; before its first answer a command has the grammar color of an old command.
- Lua publishes the standard token types and has no scope map, so only the semantic rules of the theme style them. The converted
  themes carry the rules of the old Lua resolver: `defaultLibrary` tokens take the Type color, `global` variables the Property
  color, declarations of functions and methods are bold, deprecated tokens are struck through.

## Conversion notes

- Each converted theme combines the four old per-language files of one scheme (IrisScript, GameFlowScript,
  TRX, Lua). SharpLua Classic, Tomorrow and Tomorrow Night had only a Lua scheme; their IrisScript, GameFlowScript and TRX rules
  are new and take the colors of their Lua palette (keyword for sections, function for commands, and so on). Background and foreground come from the IrisScript file; the only difference found was the VS15
  Lua background (`#1E1E1E` instead of `#202020`). Lua keeps its own default text color through a `source.lua`
  rule where it differed.
- Lua semantic colors map to `semanticTokenColors` (Method to `function` and `method`, Variable to `variable`,
  `parameter` and `event`, Property, Type to `type`, `class`, `namespace`, `enum`, `interface`, `struct`, `typeParameter` and the
  `defaultLibrary` forms, Keyword to `keyword`, `decorator` and `macro`, Constant to `variable.readonly` and `enumMember`).
  `variable.readonly` as Constant is the one deviation from the old resolver, which colored a read-only variable as a Variable. MutedText, SignatureText and SignatureActiveParameter map to `descriptionForeground`,
  `editorHoverWidget.foreground` and `editorHoverWidget.highlightForeground`. Misc, File, LanguageConstant and
  SignatureParameterDocumentation have no VS Code equivalent and were not converted.
- The old VSCodeDarkPlus and VSCodeLightPlus Lua themes were not converted: the real Dark+ and Light+ are bundled.
