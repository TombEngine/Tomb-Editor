# Review findings: Nickelony/DarkUI-rework-r7-i, 1aa37ef5b..a184fb1fc

1. should-fix - Tests/TombIDE.ScriptingStudio.Tests/Documents/FindTests.cs:125,138
   The split button is not checked in the visual tree. FindBarSplitButtonStyle styles the arrow of the find-next split button (PART_NextMenu), but the test only checks the replace parts and resolves the key with TryFindResource. A template that drops PART_Next/PART_NextMenu, or stops using the key, still passes.
   Fix: add "PART_Next" and "PART_NextMenu" to the checked parts, and assert that PART_NextMenu.Style is the resource mapped under FindBarSplitButtonStyle.

2. should-fix - TombLib/TombLib.Scripting.IrisScript/Cleaning/IrisScriptDocumentFormatter.cs:115
   FormatCompilerOutput still uses Replace("\r", "").Split('\n'). For the NG compiler (CompilerFileCopy), "a=1\r; keep\rc=2" becomes "a=1; keepc=2", so c=2 silently disappears into a comment: the same bug that S6 fixes in the editor.
   Fix: split the same way as FormatDocument (CR LF, a lone CR or a lone LF), and join with CR LF for the game. Add a test.

3. nit - Tests/TombLib.Scripting.Tests/IrisScript/IrisScriptDocumentFormatterTests.cs:22,95
   The expected text uses Environment.NewLine, but the formatter now keeps the CR LF of the input. These tests pass only because Windows uses CR LF.
   Fix: expect "\r\n".

4. nit - Tests/TombIDE.ScriptingStudio.Tests/Languages/TypeFirstAvailableIdKeyTests.cs
   The working tree copy has LF line endings (0 CR in 171 lines); the other touched files have CR LF. The index is LF, so git status stays clean.
   Fix: write the file back with CR LF.

5. nit - TombIDE/TombIDE.ScriptingStudio/Settings/EditorSettings.cs:113 and TombLib/TombLib.WPF/Resources/Localization/EN/TombIDE.json:797
   The new text is correct (LinePitch = LineHeight x Scale), but it says the minimap grows taller and does not say it also grows wider (Width = MaxColumns x Scale). "Taller for the same lines" also holds only for Size = proportional: fill and fit keep the height.
   Fix: "...; a line is as tall as the scale times its default height, so the minimap grows wider and taller with it."
6. note - N12 (DocumentSession.Designers.cs:243): the reasoning is right; recommend no capped read. GetFileKind stops at the first known header but skips unknown headers and comments, so any cap needs a fallback that reads the whole file anyway. The 4 MB limit, the pool thread and the per-stamp cache keep the cost small, and a cut can land inside a line or a UTF-8 character.
7. Tests: Formatter 12/12 and Studio (Find, Options, DesignerSwitch, TypeFirstAvailableIdKey) 55/55 pass. Only the two new S6 tests fail on the old code; S11, N2 and N12 pin existing behaviour.
