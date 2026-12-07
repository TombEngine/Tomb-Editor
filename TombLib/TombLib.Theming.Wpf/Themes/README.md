# Bundled editor colour themes

Editor colour themes in the Visual Studio Code colour theme format, read with `ColorThemeReader` from
`Nickelony.CodeKit.ColorThemes` and applied with `EditorThemeColorApplier` (see `SCRIPTING-STUDIO-REDESIGN-PLAN.md`,
section 2.3 and phase 3). The folder is content of the `TombLib.Theming.Wpf` project: it is copied to `Resources/Themes` next to
the application (without this README), and the theme catalog of the application (`AppThemeService`) reads it.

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
them. One local change is recorded: `TokyoNight/tokyo-night-light-color-theme.json` has `"type": "light"` (upstream says `"dark"` over a light background, which the editor chrome reads as a dark theme; the file is otherwise identical to the pinned commit, and `uiTheme` in `themes.json` already says `vs`). To update one, download it again from a newer commit, keep its licence file next to it and update the
commit in `ExternalResources.md`. Before adding a theme, read its licence file: only themes whose licence allows
redistribution outside VS Code may be added. Themes that VS Code ships from Colorsublime (Monokai, Monokai
Dimmed, Abyss, Kimbie Dark, Quiet Light, Red) are deliberately not bundled because their upstream licences
could not be verified. Theme labels avoid other companies' product names (the converted "Visual Studio 2015"
theme is labelled "VS15").

## Token scopes of the TombIDE languages

The IrisScript, GameFlowScript and TRX highlighters tag text with these TextMate scopes, so any VS Code theme
colours them through the standard scope roots; the language suffix lets a theme target one language. The
converted `TombIDE/` themes set exactly the old colours on the suffixed scopes, so they look as before.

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
| IrisScript assignment sign | `keyword.operator.assignment`, which keeps the plain text colour so no `keyword.operator` rule of another language leaks into it |

Lua uses its TextMate grammar's own scopes and the Lua language server's semantic tokens.

## How a token gets its colour

- The text that the grammar tags is coloured by the token rules of the theme (`tokenColors`) through `TextMateScopeResolver`, one scope
  push at a time, as VS Code does.
- The semantic tokens of the language paint over it, through `ScriptSemanticTokenStyleResolver`: first the `semanticTokenColors` of the
  theme (`function`, `variable.defaultLibrary`, `function:lua`, ...) through the CodeKit `ThemeSemanticTokenStyleResolver`; a token that
  no such rule styles takes the scope that the language gives its type (`ISemanticTokenScopeMap`; IrisScript: `ngCommand` is
  `entity.other.attribute-name.command.irisscript`) and the colour that the token rules of the theme give that scope. Any VS Code
  theme therefore colours IrisScript, and a theme may still override one token type with a semantic rule.
- Lua publishes the standard token types and has no scope map, so only the semantic rules of the theme style them. The converted
  themes carry the rules of the old Lua resolver: `defaultLibrary` tokens take the Type colour, `global` variables the Property
  colour, declarations of functions and methods are bold, deprecated tokens are struck through.

## Conversion notes

- Each converted theme combines the four old per-language files of one scheme (IrisScript, GameFlowScript,
  TRX, Lua). SharpLua Classic, Tomorrow and Tomorrow Night had only a Lua scheme; their IrisScript, GameFlowScript and TRX rules
  are new and take the colours of their Lua palette (keyword for sections, function for commands, and so on). Background and foreground come from the IrisScript file; the only difference found was the VS15
  Lua background (`#1E1E1E` instead of `#202020`). Lua keeps its own default text colour through a `source.lua`
  rule where it differed.
- Lua semantic colours map to `semanticTokenColors` (Method to `function` and `method`, Variable to `variable`,
  `parameter` and `event`, Property, Type to `type`, `class`, `namespace`, `enum`, `interface`, `struct`, `typeParameter` and the
  `defaultLibrary` forms, Keyword to `keyword`, `decorator` and `macro`, Constant to `variable.readonly` and `enumMember`).
  `variable.readonly` as Constant is the one deviation from the old resolver, which coloured a read-only variable as a Variable. MutedText, SignatureText and SignatureActiveParameter map to `descriptionForeground`,
  `editorHoverWidget.foreground` and `editorHoverWidget.highlightForeground`. Misc, File, LanguageConstant and
  SignatureParameterDocumentation have no VS Code equivalent and were not converted.
- The old VSCodeDarkPlus and VSCodeLightPlus Lua themes were not converted: the real Dark+ and Light+ are bundled.
