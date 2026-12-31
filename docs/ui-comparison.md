# Comparing the old and the new windows

Status: plan of 2026-12-22, not started. It needs a Windows computer. It is written so that a person, or an agent on that
computer, can start from this page alone.

## Goal

The windows of Tomb Editor, WadTool and SoundTool were rewritten from WinForms to WPF. Some lost gaps between their controls, some
changed more than anybody wanted. Find those places without clicking through every window by hand, and show them on one page.

- **Old:** the branch `develop` (WinForms: 52 designer files in Tomb Editor, 18 in WadTool, 4 in SoundTool, 25 in the shared library,
  user controls included).
- **New:** the branch that is being worked on (WPF).

The new windows do not have to look like the old ones. The result is a list of places to look at, not a list of faults.

## Three steps

### 1. The same pictures of both versions

A small tool per version opens each window with the same example level or wad and saves two files:

- a **picture** (PNG) of the window without its frame;
- a **list of its controls** (JSON): type, name, text, and the rectangle on the window. WinForms: walk `Control.Controls`. WPF: walk the visual tree
  and use `TransformToAncestor`.

Rules that keep the pictures comparable: 100 percent scaling, the default dark theme, the same example files, the same tab, English, no blinking
cursor, no selection. A window with tabs gives one picture per tab. Panels of the main window (Sector Options, Texturing, Lighting, Item
Browser and the others) are pictured one by one, not only as a part of the main window.

A table maps old to new, for example `FormSink` to `SinkWindow`. Most names follow that pattern. A window without a partner is
listed, not skipped.

The test projects of the new version open many windows already; use their helpers (`Tests/DarkUI.WPF.Tests/Infrastructure`).

### 2. What changed

Pictures alone are not enough: when one row moves down by four pixels, everything below it counts as different, and the whole window
turns red. So the comparison has two parts.

- **By control** (the useful part). Match the controls by their text and type, in reading order. Report for each window:
  - controls that are missing or new;
  - **gaps between neighbors that got smaller**, above all those that are now 0 to 2 pixels;
  - number fields, buttons and labels whose height or width changed by more than a quarter;
  - labels that are no longer in line with their field, and columns whose left edges no longer line up;
  - text that is cut off.
- **By picture** (the heat map). Scale both to the same width, blur a little so that other letter shapes do not count, and color each block of
  8 by 8 pixels by how different it is.

Each window gets a score from both. The page sorts by it, so the worst come first.

A check of the gaps works on the new version **alone** as well: neighbors that nearly touch are suspicious without any old picture. It
can become a test, so that lost gaps do not come back.

### 3. The page

One HTML file that opens without a server, with the pictures beside it:

- a list of the windows, worst first, with a filter for the program and a mark "looked at";
- for each window a **slider that fades** from old to new, a second mode with a **dividing line** to drag, and side by side;
- the heat map as a layer to switch on;
- the list of findings; a click frames the place on both pictures;
- a field for a note ("leave it", "fix the gap") and a button that saves all notes as a text file, which goes to whoever fixes them.

## Order of work

1. Three windows from start to end: a small one (Sink), one with tabs (Options) and one with many number fields (Flyby camera). Look at the page and tune
   the limits until the findings match what a person sees.
2. All dialogs.
3. The panels of the main windows.
4. Fix what the owner marked. Prefer a fix in the shared styles (`DarkUI.WPF`, the spaced panels) to a margin in one window.

## Not to do

- No automatic change of a window from the comparison. A person decides.
- No pictures in the repository: they are large and go out of date. Keep the tool, the table of names and the page template.
