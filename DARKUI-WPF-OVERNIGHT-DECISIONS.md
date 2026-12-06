# DarkUI.WPF rework: decisions taken overnight, for the owner's veto

The owner approved overnight work on 2026-12-06 (relayed by the Toolkit 10.9 session) and asked that every decision be
taken without waiting and listed here with the choice and the alternative. Veto any line and it is undone.

| # | Decision | Chosen | Alternative | Why |
| --- | --- | --- | --- | --- |
| N1 | Start R9 before the 10.9 preview is packed | Build the R9 host layer, the catalog and the picker now against the locked 10.9 API (read from `C:\ls8`), and wire the one call that needs `ColorTheme.WorkbenchColors` (I554) when the preview lands | Wait for the preview and do nothing tonight | The 10.9 API is locked and its source is readable, so only one seam waits for the package; waiting would leave the night unused. |
| N2 | The small R9 leftovers run in their own lane | `HostCSharpColour` per-file allow-list and the two search boxes (Keyboard Layout, Mesh Editor) in lane `r9-misc`; `Reapply` built-in detection and the WinForms scope note go with the R9 host layer | One lane for all of R9 | They touch files the host layer does not, so they run in parallel without merge conflicts. |
| N3 | How the 10.9 breaks reach this branch | Merge Nickelony/TombIDE-Rewrite into Nickelony/DarkUI-rework after the 10.9 session's host lane is done; R9 resolves its own files (the script theme loader, the bridge) on that merge | Fix the 10.9 breaks again on this branch | One fix per break; the host lane owns them and messages before touching DarkUI or the theming files. |
| N4 | The R9 plan decisions | D1 to D22 of `DARKUI-WPF-R9-PLAN.md` section 9 accepted as written (each row there has its alternative); review 7 adds R7-1 (stale bundled copies in the shared user folder are skipped by the list in their `themes.json`) | Ask the owner before building | The plan was checked against the code; each decision is reversible before the app lanes start |
| N5 | Brightness and user themes | The Dark brightness option applies to built-in Dark only, live, and is disabled with a hint on other themes (plan D15) | A lightness transform on every dark theme | The brightness rules are a Dark ramp and would replace a user theme's colours |
