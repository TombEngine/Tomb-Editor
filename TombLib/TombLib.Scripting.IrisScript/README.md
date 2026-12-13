# TombLib.Scripting.IrisScript

Purpose: the IrisScript language library for the classic Tomb Raider script format (`script.txt` and `strings.txt` of TR4 and TRNG).
It is UI-free (`net8.0`, no WPF, no AvalonEdit, no `TombLib` reference).

The feature set of `IrisScriptLanguage` offers:
- completion - `IrisScriptCompletionProvider`
- signature help - `IrisScriptSignatureHelpProvider`
- hover - `IrisScriptHoverProvider`
- definition - `IrisScriptDefinitionProvider`
- diagnostics - `NgScripterDiagnosticsSource` (the diagnostics of the IrisScript compiler)
- formatting - `IrisScriptDocumentFormatter`
- folding, outline, links and semantic tokens - adapters over the language service of the compiler

It also provides the command and syntax catalogs, the index and reference services, the string-table model, parser and writer, the
content nodes, and the builders: `NgScripterBuilder` compiles in process with the IrisScript compiler (the TR4 dialect through
`Tr4ScriptBuilder`), and `NgCenterBuilder` is the temporary build-only NG Center option for TRNG. The reference data (commands,
constants, plugin constants, slots, OCBs, descriptions) is not kept here: `IrisScriptReferenceSource` reads it from the environment of
the compiler (`IrisScript.LanguageService`).

The editor host is `TombLib.Scripting.Wpf`.

Depends on `TombLib.Scripting`, the Nickelony CodeKit packages, and `IrisScript.Compiler` and `IrisScript.LanguageService` of
NG_Scripter.NET. Those come as packages from `Libs/NGScripter` (see its README), or from a sibling checkout `../NG_Scripter.NET` when
the build sets `-p:UseLocalNGScripter=true`.
