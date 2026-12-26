# Interface suggestions

Changes to the windows of the tools from a review of every window in December 2026. **All of them are in the tools except
numbers 1, 2, 8, 10 and 37.** The design team has not looked at them yet and can have any of them taken back.

- The same list with a picture before and after: <https://claude.ai/artifact/FnLVEaQn3wKsX4xRRrsF9h> (private until its
  owner shares it). The numbers are the same.
- *Fix*: something was cut off, crooked or unreadable. *Looks different*: the same use, another look. *Behaves
  differently*: people who know the window notice it while working.
- To take a change back, revert its commit: the last table names them. A few commits hold two changes.
- Not in the tools: **1**, since it moves the OK button from where people click it; **2** and **37**, since the lists have a
  search of their own and typing starts it, so the search buttons beside them are gone; **8**, since the lighting panel of
  Tomb Editor has these numbers at the right too; and **10**, which needs an exception to the rule against fixed colors.
- The pictures come from Linux; nobody has looked at the changes on Windows yet.

## A matter of taste

### Progress window (building, importing)

- **1. OK and Cancel at the bottom right.** **Not in the tools.** *Behaves differently.* Before: Each button fills half of the window.
  After: Two ordinary buttons at the bottom right, so OK is no longer where people are used to click. (`1955a44f5`)

### Texture remap

- **2. A search button beside each texture list.** **Not in the tools.** *Behaves differently.* Before: No search button. After: One each,
  as in the other texture windows. (`44b1fbf8d`)

### Flyby timeline

- **3. Smaller play and add buttons.** *Looks different.* Before: Two large buttons. After: The same size as in the
  animation editor, and the timeline is a bit wider. (`bd2b23a57`)
- **4. Camera icon on the add camera button.** *Looks different.* Before: Two plus signs that mean two different
  things. After: The large one shows the camera icon from the toolbar. (`1dbd46992`)
- **5. Trash can to delete a sequence.** *Looks different.* Before: An X, like closing something. After: A trash can,
  like other delete buttons. (`cb103043a`)

### Statistics bar

- **6. Statistics wrap onto a second line.** *Behaves differently.* Before: In a narrower window the last numbers are
  cut off. After: They continue on a second line, which takes a little height from the 3D view. (`5bd99bba2`)

### Item properties (TombEngine)

- **7. No small arrows on fields with two or three numbers.** *Behaves differently.* Before: In a narrow panel only
  one or two digits are visible. After: The arrows are gone there, so the number has room. Arrow keys and mouse wheel
  still change it. (`8ef7c1613`)

### WadTool: static editor

- **8. Light numbers at the left of their fields.** **Not in the tools.** *Looks different.* Before: Three numbers are at the right, all
  others at the left. After: All are at the left. Tomb Editor's lighting panel has them at the right, so leave this
  out if you prefer that match. (`f08e4497c`, shared with the layout of the static editor)

### WadTool: main window

- **9. Buttons under the trees wrap when narrow.** *Behaves differently.* Before: The last button is cut off in a
  narrow window. After: It moves to a second line. That tree is then a little shorter than the preview. (`6ef8c858b`,
  shared with another change)

### About window

- **10. Version number readable in the light theme.** *Fix.* Before: It is dark text on a dark picture. After: White
  text in every theme. **Not in the tools.**

## Tomb Editor windows

### Level settings

- **11. File paths can be read.** *Fix.* Before: The path columns are squeezed until the path can't be read. After:
  They keep a readable width, and the window opens wider (1180 instead of 1000).
- **12. Square buttons in the sound catalog list.** *Fix.* Before: Two very wide buttons and a slightly cut folder
  button. After: Three small square buttons.
- **13. Browse fits on the object files page.** *Fix.* Before: The word is cut off. After: The button is wide enough.
- **14. Sound sample rows as low as others.** *Looks different.* Before: Taller rows than on the other pages. After:
  The same row height everywhere.
- **15. Browse buttons level with their fields.** *Fix.* Before: One pixel lower than the field. After: Level.
- **16. Check boxes line up with the fields.** *Fix.* Before: They start a little to the left. After: They start at
  the same place.
- **17. Browse buttons on the Game page.** *Looks different.* Before: Wider than all others. After: As wide as the
  others, and the fields are longer.
- **18. The Game page starts like the other pages.** *Looks different.* Before: The text jumps sideways when you
  switch to it. After: All pages start at the same place.
- **19. Room between labels and boxes.** *Looks different.* Before: Some labels touch the box beside them. After: A
  small gap.
- **20. Default light color like other color fields.** *Looks different.* Before: A lower button of its own kind.
  After: The same color field as elsewhere.

### Imported geometry

- **21. Column titles can be read.** *Fix.* Before: Several are cut off. After: All fit, and the window opens wider
  (1080 instead of 920).
- **22. Even gaps.** *Looks different.* Before: Uneven gaps, and a color field lower than the list beside it. After:
  Even gaps, same height.
- **23. The instructions name the Add button.** *Fix.* Before: They ask for a plus button that doesn't exist. After:
  They name the 'Add...' button.

### Trigger

- **24. Enter confirms.** *Behaves differently.* Before: Enter does nothing after you change a value. After: Enter
  presses OK. The same in the sound source window.
- **25. Script buttons evenly spaced.** *Looks different.* Before: Four buttons very close together. After: The usual
  gap.

### Moveable, static and portal

- **26. No empty gap above the buttons.** *Fix.* Before: A hidden row leaves its gap behind. After: The gap goes with
  the row.
- **27. OCB and color start at the same place.** *Fix.* Before: They start at different places. After: They line up.
- **28. Nothing jumps when you tick Scalable.** *Fix.* Before: The window content jumps. After: It stays still.
- **29. Type the OCB of a static at once.** *Behaves differently.* Before: You have to click the field first. After:
  It is selected when the window opens.
- **30. Less empty space inside the boxes.** *Looks different.* Before: More space than in other windows. After: The
  usual space. Also in Import PRJ and sound source.

### Room properties

- **31. All properties visible.** *Fix.* Before: The last ones are hidden below the edge. After: All are visible when
  it opens (500 instead of 450 high).

### Move, rotate and scale

- **32. Axis letters belong to their fields.** *Looks different.* Before: The letters seem to run into the field
  before them. After: Each one is clearly with its own field.

### Import PRJ

- **33. Explanations line up.** *Fix.* Before: The grey text starts a few pixels to the right. After: It starts
  exactly below the check box text.

### Replace objects and find textures

- **34. Source and destination set apart.** *Looks different.* Before: They run together. After: A gap separates them.
- **35. Usual gap between the bottom buttons.** *Looks different.* Before: Closer together than elsewhere, and 'New
  search' is slightly cut off. After: The usual gap and width.
- **36. The status bar spans the window.** *Looks different.* Before: It looks like a stray line inside the edge.
  After: It runs along the whole bottom. Also in texture remap.

### Bump maps and footstep sounds

- **37. Usual gap beside the search button.** **Not in the tools.** *Looks different.* Before: It nearly touches the texture list. After: A
  small gap.
- **38. OK set apart.** *Looks different.* Before: It looks like one more action. After: A larger gap.
- **39. Tab goes from top to bottom.** *Behaves differently.* Before: The top list comes last. After: The top list
  comes first.
- **40. Hand cursor on the custom file path.** *Looks different.* Before: The clickable path looks like plain text.
  After: The mouse shows a hand.

### Sound source

- **41. Even space around Play mode.** *Looks different.* Before: Extra space above and below. After: It matches the
  rest.

### Event sets

- **42. Call count and Enable stay put.** *Fix.* Before: They jump when you switch between the node editor and the
  script functions. After: They stay at the same place.

### Flyby camera

- **43. The window without flags is filled.** *Looks different.* Before: An empty strip at the right (TR1 to TR3).
  After: The fields and Previous/Next take the whole width.

### Texture remap

- **44. Check boxes evenly spaced.** *Looks different.* Before: The third one is further away. After: Nearly even.

### Options, keyboard and search windows

- **45. Usual gap above the bottom buttons.** *Looks different.* Before: It differs from other windows. After: The
  usual gap, and the options window is 10 pixels taller for it.
- **46. A long label keeps its distance.** *Fix.* Before: One label touches its number box. After: There is a gap.
- **47. Closing buttons with one width.** *Looks different.* Before: Some are narrower. After: All are 80 wide, in
  about ten windows.
- **48. The search window says Close.** *Looks different.* Before: The button says OK although it only closes. After:
  It says Close.

### Small question windows

- **49. Ready for the keyboard at once.** *Behaves differently.* Before: You have to click before you can type or use
  the arrow keys. After: The first field or list is ready: choose room, select rooms by tags, item groups, sinks and
  similar.

## Tomb Editor panels

### Sector options, light theme

- **50. Two invisible icons.** *Fix.* Before: Two buttons look empty in a light theme. After: Their icons are dark.

### Lighting

- **51. Light color as high as its neighbors.** *Looks different.* Before: A little lower than the fields around it.
  After: The same height.

### Trigger parameters

- **52. Fields no longer cut off.** *Fix.* Before: The bottom line of every field is missing. After: They have their
  full height.

### Object brush box

- **53. Even rows.** *Looks different.* Before: Unevenly spaced rows. After: Even, and the box is about 10 pixels
  taller.

### Room options

- **54. No colon after Tags.** *Looks different.* Before: It is the only label there with a colon. After: Like the
  others.

### Item browser and content browser

- **55. A long wad name ends with dots.** *Fix.* Before: It is cut in the middle of a letter. After: It ends with
  three dots.
- **56. No empty frame beside Locate item.** *Fix.* Before: An empty frame stays when there is nothing to name. After:
  The frame is hidden, and no button moves.
- **57. A gap before the item count.** *Fix.* Before: A long description runs into it. After: There is a gap.

### Item properties

- **58. Same distance from the edge as other panels.** *Looks different.* Before: The boxes sit closer to the edge.
  After: The usual distance.
- **59. Time fields as high as the others.** *Looks different.* Before: Four lower fields. After: The same height.

### Main window

- **60. The line under the menu runs across the window.** *Looks different.* Before: It stops before the search box.
  After: It runs across.
- **61. The Window menu uses the names on the tabs.** *Fix.* Before: 'Texture Panel' in the menu, 'Texturing' on the
  tab. After: The same name in both.
- **62. The status bar always writes 'Area:'.** *Looks different.* Before: 'Area: None', but 'Area = ...' with a
  selection. After: Always the colon.
- **63. The Delete submenu without dots.** *Fix.* Before: It has dots although it opens no window. After: It reads
  Delete.

## Windows shared by the tools

### Animated textures

- **64. The texture column can be read.** *Fix.* Before: It is only a sliver. After: It is readable, and the window
  opens wider (980 instead of 880).

### Material editor

- **65. Margins like elsewhere.** *Looks different.* Before: A wider edge than other windows. After: The usual edge.
- **66. No box inside a box.** *Looks different.* Before: The material properties sit in a second frame. After: One
  frame.
- **67. All labels end in a colon.** *Looks different.* Before: Some do, some don't. After: All do.

### Geometry settings (import and export)

- **68. Extra frame removed.** *Looks different.* Before: A faint second frame surrounds everything. After: No outer
  frame, and the edges line up.
- **69. Opens over the tool.** *Behaves differently.* Before: It opens in the middle of the screen. After: It opens
  over the window that asked for it.

### List picker

- **70. Ready for the arrow keys.** *Behaves differently.* Before: You have to click the list first. After: The list
  is ready, and the gaps match the text input window.

### Messages and About

- **71. Message boxes follow a theme switch.** *Fix.* Before: The strip behind their buttons keeps the old color until
  you restart. After: It changes at once.
- **72. The Silk.NET link.** *Fix.* Before: It opens another library's site. After: It opens Silk.NET.

## WadTool

### State changes

- **73. Column titles can be read.** *Fix.* Before: Several are cut off, and two can't be told apart. After: They
  wrap.
- **74. No frame that repeats the window title.** *Looks different.* Before: A frame named like the window surrounds
  the table. After: The table uses that space.

### Animation editor: transform and bounding box

- **75. Panels start at the same height.** *Looks different.* Before: These two start at a different height than the
  others. After: All are level.
- **76. Fields line up between the panels.** *Looks different.* Before: Labels, letters and fields are a few pixels
  apart. After: They line up.
- **77. The Scale block is set apart.** *Looks different.* Before: Two groups read as one. After: A larger gap.
- **78. A colon after Scale.** *Looks different.* Before: No colon, unlike Min and Max. After: It reads 'Scale:'.

### Animation editor: other panels

- **79. Root motion starts at the top.** *Looks different.* Before: The only row floats in the middle of the panel.
  After: It is at the top, like in the other panels.
- **80. No empty strip beside the state list.** *Looks different.* Before: A narrow strip sits before the arrow.
  After: The arrow is right beside the field.
- **81. A single frame around the blend curve.** *Looks different.* Before: A double frame. After: One frame, and the
  curve window lines up with its controls.
- **82. Icon buttons as big as elsewhere.** *Looks different.* Before: A little larger than in other windows. After:
  24 by 24, also in the toolbar.
- **83. The last playback button isn't clipped.** *Fix.* Before: One pixel is cut off. After: It is whole.
- **84. The sound play button uses the usual icon.** *Looks different.* Before: A text triangle. After: The play icon.
- **85. Toolbar tips show the keys.** *Behaves differently.* Before: They don't name the shortcuts. After: Save, undo,
  redo and the frame buttons do.

### Replace anim commands

- **86. Close, and Enter runs Find.** *Behaves differently.* Before: The closing button says OK, and Enter does
  nothing useful. After: It says Close, and Enter searches.

### Mesh editor

- **87. The mode list keeps one width.** *Fix.* Before: Its width changes each time you switch modes. After: It stays
  the same.
- **88. Three columns start at the same height.** *Looks different.* Before: The left one sits a little lower. After:
  All line up.

### Static editor

- **89. Bottom buttons as wide as the column.** *Looks different.* Before: They stick out to the left. After: They
  line up with the boxes above.
- **90. Tips on three buttons.** *Behaves differently.* Before: Play sound, add light and delete light have none.
  After: Each has one.

### Choose slot

- **91. Type to search right away.** *Behaves differently.* Before: You have to click the search box first. After: It
  is ready when the window opens.
- **92. A double-click on the scroll bar doesn't confirm.** *Fix.* Before: It closes the window. After: Only a
  double-click on a slot does.

### Main window and options

- **93. The preview keeps its size.** *Fix.* Before: It grows and shrinks when you select or deselect. After: It keeps
  one size.
- **94. Color fields and gaps like in Tomb Editor.** *Looks different.* Before: Other sizes and a smaller gap above
  the bottom buttons. After: The same as there.

## SoundTool

### Options

- **95. The window keeps one height.** *Behaves differently.* Before: It grows, and its buttons jump, when you change
  pages. After: It stays the same. The General page then has empty space.
- **96. The reset button fits under the list.** *Looks different.* Before: It is wider than the page list. After: The
  same width.
- **97. The page list looks like other options.** *Looks different.* Before: Tight rows. After: The same rows and
  background as elsewhere.

### Main window

- **98. A double-click on a column title doesn't play.** *Fix.* Before: Sorting twice also plays the sound. After:
  Only a double-click on a sound does.
- **99. The loop list lines up.** *Looks different.* Before: It sits out of line and makes its row taller. After: It
  lines up.
- **100. ID and name start at the same place.** *Looks different.* Before: They start at different places. After: They
  line up in every language.
- **101. Same gaps between the sample buttons.** *Looks different.* Before: Closer together than those under the sound
  list. After: The same gap.
- **102. Even margin and splitter gap.** *Looks different.* Before: Uneven. After: 8 pixels everywhere.
- **No number: boxes without a title have a closed frame.** *Fix.* Before: A gap of 8 pixels in the upper line, here and in the
  static editor of WadTool. After: A whole line. Approved by the maintainer.

## Wording everywhere

### All tools

- **103. Field labels end in a colon, box titles don't.** *Looks different.* Before: A few did it the other way round.
  After: One rule.
- **104. Titles and check boxes in sentence case.** *Looks different.* Before: Some capitalize Every Word. After: Only
  the first word and names.
- **105. Three dots on entries that open a window.** *Looks different.* Before: Some menu entries and Browse buttons
  lack them. After: All have them.

## Layout rules

What most windows do already, measured in the same review. New windows follow them.

1. Dialog outer margin 8; docked panel margin 4.
2. Inputs and buttons 24 high; icon-only buttons 24x24 (playback controls larger).
3. Related rows 4 apart, separate groups 8 apart.
4. Field and its attached button or label 4 apart; independent columns 8 apart.
5. Footer: bottom right, 8 above it, 8 between buttons, 80 wide.
6. Order: page-specific buttons at the left; Apply, OK, Cancel/Close at the right.
7. Group box: content 10 from the border, no extra margin on the inner panel.
8. A label column must leave at least 8 px before the field for its longest text.
9. A hidden element must take its gap with it (no grid row of its own under RowSpacing).

## The commits

The titles are those of the notes of the work, which are more technical than the ones above.

| Commit | Window | Change |
|---|---|---|
| `451f9b061` | MeshEditorWindow | Mode box keeps one width |
| `451f9b061` | MeshEditorWindow | Three columns start at the same height |
| `6ef8c858b` | MainWindow | Preview keeps its size without selection |
| `6ef8c858b` | MainWindow | Buttons under trees wrap when narrow |
| `f08e4497c` | StaticEditorWindow | Footer buttons match column width |
| `f08e4497c` | StaticEditorWindow | Light numbers left aligned like others |
| `7b2e13b59` | StateChangesEditorWindow | Column headers wrap onto two lines |
| `7b2e13b59` | StateChangesEditorWindow | No frame repeating the window title |
| `d139a686e` | AnimationEditorWindow | Animation editor icon buttons 24 by 24 |
| `fece8a177` | TransformPanel | Panels start at the same height |
| `fece8a177` | TransformPanel | Fields line up between the panels |
| `fece8a177` | BoundingBoxPanel | Box and Scale blocks separated |
| `9e2df08ce` | CurrentAnimationPanel | No empty strip beside state list |
| `884483941` | AnimCommandEditor | Play button uses the usual icon |
| `394bd5d18` | AnimationBlendingPanel | Blend curve has a single frame |
| `3d21d7ce4` | BlendCurveEditorWindow | Curve as wide as controls below |
| `d49c3533b` | TimelinePanel | Last playback button not clipped |
| `b5625b81e` | RootMotionPanel | Root Motion row starts at top |
| `023783c5f` | SelectSlotWindow | Typing searches right away |
| `023783c5f` | SelectSlotWindow | Scroll bar double-click no longer confirms |
| `45b1da946` | OptionsWindow | Color swatches like in Tomb Editor |
| `45b1da946` | OptionsWindow | Even gap above bottom buttons |
| `2f28f2d22` | ReplaceAnimCommandsWindow | Close button and Enter runs Find |
| `cf944a647` | MainWindow | Loop list lines up |
| `cf944a647` | MainWindow | ID and Name fields start level |
| `cf944a647` | MainWindow | Same gaps between sample buttons |
| `cf944a647` | MainWindow | Even window margin and splitter gap |
| `cf944a647` | MainWindow | Header double-click no longer plays |
| `707f6b666` | OptionsWindow | Options window keeps one height |
| `707f6b666` | OptionsWindow | Reset button no longer sticks out |
| `707f6b666` | OptionsWindow | Page list looks like other options |
| `574e7b1c9` | LevelSettingsWindow | Level settings: file paths readable |
| `574e7b1c9` | LevelSettingsWindow | Square buttons in the sound catalog list |
| `574e7b1c9` | LevelSettingsWindow | Browse fits on Object Files |
| `574e7b1c9` | LevelSettingsWindow | Sound sample rows as low as others |
| `574e7b1c9` | LevelSettingsWindow | Browse buttons line up with fields |
| `574e7b1c9` | LevelSettingsWindow | Check boxes line up with fields |
| `574e7b1c9` | LevelSettingsWindow | Browse buttons on Game page narrower |
| `574e7b1c9` | LevelSettingsWindow | Game page starts like other pages |
| `574e7b1c9` | LevelSettingsWindow | Room between labels and boxes |
| `574e7b1c9` | LevelSettingsWindow | Ambient light swatch like other colours |
| `323088847` | OptionsWindow | Even gap above the footer buttons |
| `323088847` | OptionsWindow | Long check box label keeps a gap |
| `8f59cb450` | ImportPrjWindow | Explanations line up with their check boxes |
| `8f59cb450` | ImportPrjWindow | Less padding inside group boxes |
| `f101c3a1c` | KeyboardLayoutWindow | Bottom buttons 80 wide |
| `f101c3a1c` | KeyboardLayoutWindow | Closing buttons one width |
| `1955a44f5` | OperationDialogWindow | OK and Cancel at the bottom right |
| `5c13bd27c` | EventSetEditorWindow | Call count and Enable stay put |
| `1743fb91a` | FlybyCameraWindow | Flyby camera without flags fills window |
| `edcc4de14` | TriggerWindow | Enter confirms the trigger |
| `edcc4de14` | TriggerWindow | Script buttons evenly spaced |
| `ba3c5456b` | SoundSourceWindow | Even spacing around Play mode |
| `c4740752f` | ImportedGeometryWindow | Column headers readable |
| `7e4773207` | ImportedGeometryWindow | Even gaps in imported geometry |
| `ba1eac693` | TransformWindow | Axis letters belong to their fields |
| `5e9849d34` | MoveableWindow | No empty gap without colour |
| `5e9849d34` | MoveableWindow | OCB and colour fields start level |
| `1013ae75c` | StaticWindow | No jump when ticking Scalable |
| `1013ae75c` | StaticWindow | Static properties: type OCB at once |
| `f8cf6ef74` | QuickItemGroupWindow | One-field windows ready for keyboard |
| `0a8f0c0a0` | ChooseRoomWindow | Dialogs open with focus |
| `bf19704ec` | ReplaceObjectWindow | Source and destination set apart |
| `bf19704ec` | ReplaceObjectWindow | Bottom buttons spaced like elsewhere |
| `7d03f331f` | RoomPropertiesWindow | Bottom buttons 80 wide |
| `7d03f331f` | RoomPropertiesWindow | All room properties visible |
| `af8bc1215` | AnimatedTexturesWindow | Texture name column readable |
| `0992e1213` | BumpMapsWindow | Search button spaced like elsewhere |
| `0992e1213` | BumpMapsWindow | OK set apart |
| `0992e1213` | BumpMapsWindow | Tab starts at the top |
| `0992e1213` | BumpMapsWindow | Hand cursor on custom file path |
| `e6242ba34` | TextureRemapWindow | Status bar spans the window |
| `e6242ba34` | TextureRemapWindow | Check boxes spaced more evenly |
| `44b1fbf8d` | TextureRemapWindow | Search buttons for texture lists |
| `7c76bfc98` | MaterialEditorWindow | Material editor margins like elsewhere |
| `d7d2fd40a` | SearchWindow | Search window button reads Close |
| `ada69e7d8` | SectorOptionsView | Sector icons visible in light theme |
| `6716f27d4` | LightingView | Light color swatch as high as neighbors |
| `5ed829f1b` | ContentBrowserView | Gap before the item count |
| `ab5768874` | ItemBrowserView | Long WAD name ends with dots |
| `ab5768874` | ItemBrowserView | No empty From-wad frame |
| `01f0212a1` | ItemPropertiesView | Property boxes further from panel edge |
| `5bd99bba2` | StatisticsBarView | Statistics wrap instead of being cut |
| `bd2b23a57` | FlybyTimelineView | Smaller flyby play and add buttons |
| `1dbd46992` | FlybyTimelineView | Camera icon on add camera button |
| `cb103043a` | FlybyTimelineView | Trash can to remove flyby sequence |
| `57f217e5d` | ObjectBrushToolboxView | Even rows in object brush box |
| `a6d321c83` | MainWindow | Line under the whole menu row |
| `8e717be22` | message boxes | Message boxes follow theme switch |
| `aa823ffea` | TriggerParameterView | Trigger fields no longer cut off |
| `8ef7c1613` | LuaPropertyGridControl | No arrows in multi-number property fields |
| `393851662` | LuaPropertyGridControl | Time fields as high as others |
| `f862cb4f3` | GeometryIOSettingsWindow | Extra frame removed in geometry settings |
| `d57d4babf` | GeometryIOSettingsWindow | Geometry settings open over the tool |
| `d3d53ec9e` | AboutWindow | Silk.NET link leads to Silk.NET |
| `64d72501b` | ComboPickerDialog | List picker ready for arrow keys |
| `7095eda71` | MaterialEditorWindow | No box inside box in materials |
| `5852bed63` | MainWindow | Window menu uses the panel tab names |
| `aa535cbef` | LevelSettingsWindow | Colons equal for equal kinds of labels |
| `aa535cbef` | BoundingBoxPanel | Colon after Scale |
| `946f57f4f` | RoomOptionsView | No colon after Tags |
| `4495a845d` | MaterialEditorWindow | Material editor labels all end in a colon |
| `36643400f` | TransformWindow | Window titles in sentence case |
| `aae71e55b` | StaticEditorWindow | Check boxes and choices in sentence case |
| `fc1739d66` | MainWindow | Three dots on entries opening windows |
| `dae2db77f` | LevelSettingsWindow | Browse buttons end in three dots |
| `634519580` | AnimationEditorWindow | Animation toolbar tooltips show shortcuts |
| `721ff8f9c` | StaticEditorWindow | Tooltips for three static editor buttons |
| `6b98b50ed` | ImportedGeometryWindow | Instructions name the Add button |
| `87478ceef` | StatusBarView | Selection texts keep their colon |
| `aeeb7f795` | MainWindow | Delete submenu without dots |
