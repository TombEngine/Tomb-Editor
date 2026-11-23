# Bundled editor colour themes

Editor colour themes in the Visual Studio Code colour theme format, read with `ColorThemeReader` from
`Nickelony.CodeKit.Themes` and applied with `EditorThemeColorApplier` (see `SCRIPTING-STUDIO-REDESIGN-PLAN.md`,
section 2.3 and phase 3). The folder is content of the `TombLib.Scripting.Wpf` project: it is copied to `Configs/Themes` next to
the application (without this README), and `ScriptThemeCatalog.LoadBundled` reads it.

`themes.json` lists every bundled theme with its id, label, kind (`uiTheme`) and path, plus the defaults for a
dark and a light DarkUI theme. It works like the `contributes.themes` list of a VS Code extension: the
`uiTheme` value is authoritative and overrides a file's own `type` (Tokyo Night Light declares `"type": "dark"`
upstream, and Ayu Light has no `name`).

## Folders

| Folder | Content | Licence |
| --- | --- | --- |
| `TombIDE/` | The old TombIDE colour schemes converted to this format (see below) | Same as this repository |
| `VSCode/` | VS Code's default themes; `dark_vs.json` and `light_vs.json` are only include bases, not listed themes | MIT, Microsoft (`VSCode/LICENSE.txt`) |
| `OneDarkPro/` | One Dark Pro | MIT, Binaryify (`OneDarkPro/LICENSE.txt`) |
| `TokyoNight/` | Tokyo Night and Tokyo Night Light | MIT, Enkia (`TokyoNight/LICENSE.txt`) |
| `Ayu/` | Ayu Light | MIT, Ike Kurghinyan (`Ayu/LICENSE.txt`) |

Upstream files are byte-identical copies of the pinned commits listed in `ExternalResources.md`; do not edit
them. To update one, download it again from a newer commit, keep its licence file next to it and update the
commit in `ExternalResources.md`. Before adding a theme, read its licence file: only themes whose licence allows
redistribution outside VS Code may be added. Themes that VS Code ships from Colorsublime (Monokai, Monokai
Dimmed, Abyss, Kimbie Dark, Quiet Light, Red) are deliberately not bundled because their upstream licences
could not be verified. Theme labels avoid other companies' product names (the converted "Visual Studio 2015"
theme is labelled "VS15").

## Token scopes of the TombIDE languages

The ClassicScript, GameFlowScript and TRX highlighters tag text with these TextMate scopes, so any VS Code theme
colours them through the standard scope roots; the language suffix lets a theme target one language. The
converted `TombIDE/` themes set exactly the old colours on the suffixed scopes, so they look as before.

| Old category | Scope (followed by `.classicscript`, `.gameflow` or `.trx`) |
| --- | --- |
| ClassicScript Sections, GameFlowScript Sections | `entity.name.tag.section` |
| ClassicScript StandardCommands, GameFlowScript Properties | `support.function.command` / `support.function.property` |
| ClassicScript NewCommands, GameFlowScript SpecialProperties | `entity.other.attribute-name.command` / `.property` |
| ClassicScript References (mnemonics, `$` hex values, `#DEFINE` and friends) | `constant.language.mnemonic`, `constant.numeric.hex`, `keyword.control.directive` |
| ClassicScript and GameFlowScript Values | `string.unquoted.value` |
| GameFlowScript and TRX Constants | `constant.language` |
| TRX Collections | `entity.other.attribute-name.collection` |
| TRX Properties | `support.type.property-name` |
| TRX Values | `constant.numeric` |
| TRX Strings | `string.quoted` |
| Comments | `comment.line.semicolon` (ClassicScript), `comment.line` and `comment.block` (GameFlowScript), `comment` (TRX) |

Lua uses its TextMate grammar's own scopes and the Lua language server's semantic tokens.

## Conversion notes

- Each converted theme combines the four old per-language files of one scheme (ClassicScript, GameFlowScript,
  TRX, Lua). Background and foreground come from the ClassicScript file; the only difference found was the VS15
  Lua background (`#1E1E1E` instead of `#202020`). Lua keeps its own default text colour through a `source.lua`
  rule where it differed.
- Lua semantic colours map to `semanticTokenColors` (Method to `function` and `method`, Variable to `variable`
  and `parameter`, Property, Type to `type` and `class`, Keyword, Constant to `variable.readonly` and
  `enumMember`). MutedText, SignatureText and SignatureActiveParameter map to `descriptionForeground`,
  `editorHoverWidget.foreground` and `editorHoverWidget.highlightForeground`. Misc, File, LanguageConstant and
  SignatureParameterDocumentation have no VS Code equivalent and were not converted.
- The old VSCodeDarkPlus and VSCodeLightPlus Lua themes were not converted: the real Dark+ and Light+ are bundled.
