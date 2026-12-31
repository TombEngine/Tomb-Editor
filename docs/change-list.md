# Change list for testers

What is different from a build of `wpf_new_renderer`, for people who test this branch. Every change that a person can notice
is here; changes that only an agent sees are summed up at the end.

- *New*: was not there. *Fix*: something was wrong. *Behaves differently*: it worked, and now it works another way. **Read
  these first: a report about one of them may be no fault.** *Looks different*: the same use, another look.
- The small layout changes (100 of them) have a list of their own with numbers: [interface-suggestions.md](interface-suggestions.md).
- What nobody has tried on Windows yet: run 7 to run 9 of [windows-checks.md](windows-checks.md).

## The ones people will notice first

| Tool | Kind | Before | Now |
| --- | --- | --- | --- |
| All | looks different | The first set of new icons, in several styles | One set of 249 icons in one style, approved by the designer |
| All | looks different | Icon-only buttons in many sizes | Square, 24 by 24. The tool palette is about 30 pixels taller |
| Tomb Editor | behaves differently | Item Properties was a tab at the lower left | It is the second tab beside Texturing, as in the classic editor. Saved layouts keep their place |
| Tomb Editor | behaves differently | Shift+Up and Shift+Down in the object list, trigger list and content browser also rotated the selected objects | They only extend the selection of rows. Elsewhere they rotate as before |
| Tomb Editor | behaves differently | Panels could be made so small that their controls were cut off | A splitter stops at the smallest useful size. If the window is too small for all panels, a panel scrolls. The left column is 290 wide instead of 286 |
| Tomb Editor | looks different | Text in the 3D view was heavier and spaced differently | Weight, spacing and line height as in the classic editor; labels no longer cover each other's text |
| Tomb Editor | new (speed) | A light or sector edit in lighting mode lit the whole room again on one core | Only the part the light reaches, on all cores. The colors are the same |
| Tomb Editor | new (speed) | Building a large level took long, most of it to search the textures of the faces, and opening one read its files one kind after another and made a color palette of every texture | Building is much faster, opening is faster, and the built level is the same. Generated level, Linux: a large TRNG level builds in 6 s instead of 26 s and opens in 1.3 s instead of 2.5 s, a large TombEngine level builds in 7 s instead of 21 s and opens in 1.3 s instead of 4.7 s |
| Tomb Editor | fix (memory) | A closed level could stay in memory, with its wads and textures, until a tool of the 3D view was used again | It leaves the memory soon after the next level is open |
| Tomb Editor | new | - | New compile warnings, see "Old levels" |
| WadTool | behaves differently | In the static editor, "Y min" held the top of a box and "Y max" the bottom | "Y min" is always the lowest value, as for X and Z |
| All | behaves differently | Closing a question with X or Alt+F4 counted as "yes, go on" | It counts as No or Cancel |
| Tomb Editor | behaves differently | After an unexpected error the question was whether to go on | The question is "Do you want to close Tomb Editor?". No, or X, keeps it running |
| All | new | A damaged part of a level or wad was left out with only a line in the log | A message says so. The file still opens; save it only under another name |
| All | fix | A search in a drop-down list changed the chosen entry while it ran. In the trigger window a search without a match could throw away the other values | A search changes nothing until you go to a match with the arrow keys and press Enter, or click one. Without a match everything stays as it was |
| All | behaves differently | A letter typed on a drop-down list with a search jumped to an entry and chose it | Typing opens the list and shows the matches after a short pause |
| All | behaves differently | Enter in the search of a drop-down list chose the next match | The list shows only the matches and Enter in the search chooses nothing. Down goes to them, Enter takes the marked one and closes the list, and so does a click |
| Tomb Editor, WadTool | looks different | A search button beside many drop-down lists | The buttons are gone and the lists are wider: click the list or go to it and type |
| All | behaves differently | Most search boxes had a button beside them. Some searched after Enter only, and Enter in others went to the next match | The list shows only the matches after a short pause. Enter shows them at once, Down goes to them, Escape or the cross clears the text. What you had selected stays, also while it is hidden, and OK saves it |
| All | behaves differently | Pictures could be saved as GIF | GIF can still be opened, but no longer saved |

## Tomb Editor

### Files and saving

| Kind | Before | Now |
| --- | --- | --- |
| fix | "Save as" into another folder lost the wads, textures, sounds, models and the game folder that were stored relative to the old folder | The level still finds them. A level saved into a copy of its whole folder uses the files of that copy |
| behaves differently | Files that were added before the first save were stored with their full path | They are stored relative to the level, as files that are added later. A path that you typed stays |
| fix | A texture and a wad that changed on the disk at the same moment could close the editor | Both are loaded again |
| fix | A model that changed on the disk while level settings were applied could freeze the editor | It is loaded again afterwards |
| fix | A changed file that was still being written was given up after one try | It is tried a second time |
| fix | Converting textures to PNG stored a full path | Stored relative to the level |
| fix | A Tomb Engine level with a very long Lua name or event set name could not be saved, autosaved or copied | It can |
| fix | Autosaves of a level named "Palace" deleted the backups of "Lost Palace" | Only its own backups are cleaned up, and at least one stays. After a change of the date format in the options, the older backups stay for good |
| new | A level could be open in two windows of Tomb Editor ("Allow multiple instances") without a word, and the window that saved last replaced the work of the other | Opening asks first. A second window that opens the last level at its start leaves it out when the first one has it |
| new | Save replaced what another window or program had written to the level file since the level was opened or saved last, without a word | It asks first: Yes replaces the file, No leaves everything as it is, so that you can use "Save level as...". The same question comes when you save before you close the level. Autosaves never ask |
| fix | After "Import TRLE level...", Save replaced a `.prj2` file of the same name beside the old level without a question | It asks once: Yes replaces the file, No saves to another one, Cancel leaves everything as it is |
| fix | Importing rooms did not mark the level as changed, so closing lost them without a question | Closing asks |
| fix | Exporting a room to a file that cannot be written closed the editor, or reported success without a file (glTF, X3D) | An error message |
| fix | A sound catalog (`sounds.txt`) that another program had open stopped the level settings and the compile | It is read, or the message names the file |
| fix | When you opened another level while a file of the first one was still being read, the new level was marked as changed. A room export that was still running took the texture paths of the new level | Both stay with the level that they began in. Beyond this nobody should notice that the inside of the editor was taken apart: if a panel shows the wrong level after you opened a second one, report it |
| fix | Files in folders whose names repeat in the path were not found | They are found |
| fix | An animated texture with a high negative scroll speed, from an imported .prj, was damaged by saving | It is saved right |
| fix | Tomb Editor did not start while TombIDE compiled a level, after a crashed copy, or with a damaged `user.config` | It starts. If a running copy does not answer, a message says so |
| fix | Keys of the older version that two commands shared, or that cannot be used any more, were dropped without a word at the first start | A message at the first start names them, but not the new commands, which had no key there |
| fix | Animated textures: a change left the level without the mark for unsaved changes, so closing the editor lost it without a question. The same for a custom bump file that was picked or removed | Closing asks |
| behaves differently | A project whose number for the game version names no engine was opened with wrong rules | It is refused with a message, in the editor and in a batch build |
| behaves differently | A wad with such a number changed the game version of the level when it was loaded | The game version stays |
| fix | A default texture, a color of the palette, a favorite of the content browser and the name that "Copy Lua name to clipboard" gives an object were lost when you closed the level without another change, because nothing asked to save | Each of them marks the level as changed. The new Lua name can be undone |
| fix | "Build level": a sound file that is there but cannot be read, for example a damaged one, became silence in the level, and only the log file told it | The build log warns with the name of the file and the reason |
| fix | Converting a TRNG project to Tomb Engine left out three corrections that a TR4 project gets: Lara bumped into the fire rope and ANIMATING12 to ANIMATING16, which have no collision in the old engine, and the turn switch kept the box of its key frames | The objects are the same as from a TR4 project. A project that was converted before keeps the wrong boxes until it is converted again |
| fix | Converting a project with several wads to Tomb Engine gave objects of two wads the same slot, if Tomb Engine has none for them (ANIMATING33 and up). The one of the first wad stood in the level for both | Each of them has a slot of its own. An object that several wads have keeps one slot in all of them |
| fix | Objects of a project that was converted to Tomb Engine got Lua names of other objects: teeth spikes were called `sequence_switch1_17` | The names say what the object is: `teeth_spikes_17`. Projects that were converted before keep their names |
| fix | A project with a motorbike or a jeep that was converted to Tomb Engine got no stopwatch for its load and save items | The stopwatch is added, as without a vehicle |
| fix | "Export rooms" failed with "Value cannot be null" when a texture on a face crosses the border of a 256 pixel page of a picture. With a larger picture the face showed another part of it | The rooms are exported and a warning names the face. The face shows the page with the upper left corner of its texture |

### Rooms, objects and selection

| Kind | Before | Now |
| --- | --- | --- |
| fix | "Add portal" offered a room also where its corner lies behind the selected wall, for example the second of two rooms side by side. The portal then opened the corner | Only rooms with a wall behind all selected sectors are offered |
| fix | While a drop-down list had the focus, for example the sequence list of the flyby timeline, Ctrl+Z, Ctrl+Y, Ctrl+S and some other keys with Ctrl did nothing | They run their commands. Lists in which you can type keep them, as text boxes do |
| fix | A copy of a moveable or a static shared its Lua properties with the original until the level was loaded again: a change of one changed the other. So did the objects of a copied room | Each copy has its own |
| fix | Raising or lowering an area with a diagonal wall in it: when the room became taller, the solid half of the wall stayed, and the wall was cut in two at the old height (#723) | The whole wall moves with the floor or ceiling, as a square wall does |
| fix | Shape tools (ramp, pyramid, pipes and so on) and the terrain tool: while you dragged with the mouse, some heights did not come back when the mouse did. With Alt, a detached half of a diagonal step stayed down (or up on a ceiling), and so did the floor that a ceiling had pushed down. An extra split that the drag had just made jumped to height 0 | What you see depends only on where the mouse is now. Back at the start, everything is as it was before the drag |
| fix | Several rows selected in the object list: only one object was selected | All are selected, moved and deleted together, with one undo |
| fix | Objects, sectors and rooms could not be pasted | They can, also in another window and after the first one was closed. A pasted flyby camera gets the next number |
| new | Pasting sectors always took their shape along, so the textures of a room could not be put on another one, or on its flip room, without its heights | Copy the sectors, select the place in the other room and use "Paste textures only" in the Edit menu or the right-click menu of selected sectors (also a command without a key). The heights, the light and faces that are drawn in only one of the two places stay as they are. A floor or a ceiling that is one square in one place and two triangles in the other shows the same picture, and so does a wall that is a square in one and a triangle in the other. It is one undo step. A message tells how many textured faces were left out because the room does not draw them, or because the level does not have their texture |
| behaves differently | - | Copy and paste between this build and an older one that is open beside it does not work: the clipboard holds another format |
| behaves differently | - | Sectors that a later version copied with something that this one does not know are not pasted, and a message says why. For such rooms a message says that they were added without it |
| behaves differently | Typing a letter in "Objects in Room" jumped to an object | It does not; several rows can be selected instead |
| behaves differently | Copying several ghost blocks copied only one | A message says that it is not possible |
| fix | A deleted room 0 came back as a new room | The slot stays empty |
| fix | Raising several selected ghost blocks moved only the first one, without an undo step | All move, with one undo |
| fix | Turning a diagonal step or a sector turned its ghost block too, but Undo left the ghost block turned | Undo brings the ghost block back |
| fix | Turning or mirroring a room moved its ghost blocks and their corners, but the diagonals of the ghost blocks and their wall halves stayed as they were | The whole ghost block turns with its room |
| fix | A turned or mirrored room was called "Unnamed", and a room with a flip room lost its flip map, so no trigger flipped it any more | Both keep their name and their flip map |
| fix | "Move Object", "Move Lara here", moving an object to another room and the object brush could put a moveable into a flip room, where the game never shows it. Only adding and pasting refused it | All refuse it with the same message. The brush still places the static meshes of a mixed choice |
| fix | With the mouse on the side of a step, the object brush went up to the floor above from two sides only and stayed on the lower floor from the two others. At a raised wall and at a step behind a door it lay on the floor before it from two sides only | It works in the same way from all four sides |
| new | The Grid Paint tool stretched its texture over the whole height of a wall, also over a wall of three pieces with a texture made for two rows (#1348) | Right-click the tool and turn on "Count wall pieces as rows": each piece takes one row of the texture. The clicked piece takes the upper one, and the rows repeat above and below it. The option is off at first and is remembered. Floors, ceilings and the Group tool work as before |
| new | A ghost block on a diagonal wall had no effect, and "Add ghost blocks to selected area" left such walls out | It moves the floor and ceiling in front of the wall, in the game too. It has three handles for each, none in the solid half. The offset of the hidden corner is kept for when the wall is removed. For ghost blocks of older levels see "Old levels" |
| new | A ghost block could only move the four corners of the sector | It can have a diagonal of its own, which only the collision has: a step in the floor or the ceiling, or a wall in one half. While a ghost block is selected, the buttons for diagonal steps and walls and its context menu work on the ghost block; a click more turns the diagonal. The plain Floor and Ceiling buttons take it off again, each from its own surface, and either one takes off a wall. The two corners on the diagonal have a handle for each half; Q, A, W and S move the main half, Y, H, U and J the other one. It works over any drawn floor. The editor warns when the drawn sector is split along the other line, which the collision cannot hold beside it, and in TR1 and TR2, which have one slope for a whole floor. Without a diagonal a ghost block is saved and compiled as before. Older versions show the ghost block with the four corners and without the diagonal |
| fix | "Add ghost blocks to selected area" over full walls said that there already is a ghost block | It says what is true: each sector has one, is a full wall, or both |
| fix | Splitting an area out of the middle of a room left half of each diagonal step and diagonal wall there open in the old room | They become full walls, like the other sectors of the area |
| behaves differently | A ghost block could be placed in a full wall, where it did nothing | A message says to make it a diagonal wall first. One that is there already keeps its offsets, shows only its marker and acts when the wall is removed |
| fix | Walls behind a portal beside pasted sectors stayed as they were | They follow at once |
| fix | Sectors pasted into a level that does not have their textures left the faces there without a texture | Each of these faces keeps the texture that it had |
| fix | A wall of a sector could be drawn twice in one place, when an extra split was level with the floor (or the ceiling, or the split before it) and the floor of the next sector crossed it | It is drawn once, with the texture of the last of the level splits, which was the visible one in the 3D view before |
| fix | With "Fix Texture Coordinates" on, a texture lay turned on some halves of diagonal steps, mostly after the step was turned, and on the half beside a triangular portal | It lies as on a whole square. Faces that already have the turned texture keep it until they are painted again |
| fix | Rotating or mirroring a room turned the texture on the half beside a triangular portal wrongly | The texture goes with the room |
| fix | "Draw slide directions" and "Draw illegal slopes" were wrong on some diagonal steps, mostly after the step was turned | They follow the half that slopes |
| fix | "Draw slide directions" often showed X where Lara slides along Z in TR3 to TR5 and TRX, for example on a floor that rises 4 clicks along X and 5 along Z | The arrows show the steeper axis as the game does. TR1, TR2 and TRNG get the same rule: it is taken from the later sources and not proven for the original games and the original TRNG library. The arrows also follow what the compiled level has: heights rounded to clicks, ghost blocks, the one slope of a sector in TR1 and TR2, and diagonal steps. Quicksand of TRX and TombEngine and open floor portals have no arrow. "Draw illegal slopes" uses the same directions; in TR1 and TR2 marks can be missing there on folded floors and diagonal steps. Levels are built as before |
| fix | Beside a diagonal step or a diagonal wall with extra splits, a wall was missing where the floor lay above the sloped ceiling of the next sector (or the ceiling below its floor) | The wall is closed |
| fix | A split of a wall under the step half of a diagonal split could stand above its floor, or below its ceiling. A split that was left on the border wall behind a portal could cover the splits of the room behind | The walls end at the floor and the ceiling, and each part is drawn once |
| fix | The extra splits of a diagonal step or a diagonal wall, and their textures, were gone after saving when the sectors around were as high as the step | They are saved |
| fix | When only one of two rooms with a wall portal between them had a flip room, saving looked at one version of it. Extra splits that only the other version shows, and their textures, were gone | They are saved |
| fix | An extra split that a wall had before it got its portal is covered by the splits of the room behind. When nothing was seen of those, they were left out of the saved level, and the covered split came up without a texture | They are saved as long as they cover one |
| fix | When a flattened ceiling or a new diagonal step pushed the floor down, the extra splits stayed above it until the next edit, with holes and doubled walls | The splits follow at once |
| fix | "Add portal" on a wall removed the extra splits of the selected wall and their textures, also where the wall stays below or above the opening. The wall of the other room and the walls that the portal digger opens kept theirs | Both walls keep them. What lies in the opening is not drawn, and it is back when the portal is deleted |
| fix | A new diagonal wall under a sloped ceiling could get a floor above its ceiling | The floor stays under it |
| fix | Join halves could leave the step above the other half, with a hole along the diagonal | The step stops where it would be past the other half at both ends |
| fix | Dragging the floor or the ceiling of a whole room up or down left the lower half of diagonal steps, and the corner of their splits, where they were | Everything moves together |
| fix | The flatten brush on a ceiling removed the extra ceiling splits of every sector it touched | They get the splits of the sector where the stroke started, as on the floor |
| fix | Average, the random tools and the flatten brush could push a floor through its ceiling, or the two halves of a diagonal split through each other, which left a hole along the diagonal | They stop there, as raising and lowering do, and so do the smoothing and the conversion to quads. The halves of a step can cross, but not pass each other at both ends |
| fix | An edge or corner arrow on several sectors tilted the diagonal steps among them (only in the unreleased version) | The steps keep their shape, as in the older version. Select one step, or a half of it, to shape it. The arrows on the sectors show what moves |
| new | The two halves of a diagonal step stopped where they met | They can cross in the middle of the sector, on the floor and the ceiling. The wall beyond the crossing is a face with a texture of its own. They still do not pass each other at both ends of the diagonal, which would be the step turned round |
| new | Nothing in the editor told of a missing Lara, a bad portal or a trigger without a target before the game ran | "Check level" in the File menu lists such problems in the panel "Level Problems". A problem at several places of a room expands to a row for each. A double click goes to the place, and the status bar shows the number of errors and warnings. The check runs while the editor is used: a line in the panel tells how far it is and stops it, and a change of the level stops it too |
| fix (TR1, TR2) | Beside some diagonal walls Lara stood above or below the drawn floor, at the height of the hidden solid half | The floor and the ceiling there are as drawn after the next build |
| new message (TR1, TR2) | Nothing told that the solid half of a diagonal wall is not solid in these games: they have one floor and one ceiling for a whole sector, so Lara can walk into the wall | The status bar tells it when such a sector is selected, "Check level" lists the walls of each room, and the build says how many there are. TR1X and TR2X support diagonal walls |
| new | A diagonal step that the collision of the engine cannot hold gave a warning only when the level was compiled | The status bar says so while a sector with such a step is selected. The step can still be built. TombEngine holds the heights of every step; there the hint is only for a floor whose halves cross exactly in the middle, which the engine can miss as a step |
| new | - | Previous and Next in the flyby camera window |
| new | - | "Copy internal name" in the menu of an item property (WadTool too) |
| new | - | One line with the jump heights on the "Reachability limits" page of the level settings |
| new | Whether Lara crawls in your game was fixed for each engine: never in TR1, TR2, TR1X and TR2X | The box "Lara can crawl" on the "Reachability limits" page of the level settings decides it. TR1 and TR2 have no crawling, so the box is grayed out there |
| behaves differently | The lowest swim height of the reachability limits started at 400 units | It starts at one click (256), as in TR2 to TR5, TRX and Tomb Engine. A level whose values you changed keeps its numbers. Only the first TR1, without TRX, wants 400: set it there |
| looks different | "New room up" and "New room down" had no icon | They have one |
| looks different | "Move room up", "Move room down", "Add portal" and "Add trigger" had an icon on their button but not in the menu | They have it in the menu too |
| fix | In the level settings and in the options of all programs, Tab after the last field of a page went to the first page and opened it | It goes to the buttons and then around, and the page stays. The list of the pages is one stop; the arrow keys change the page. Shift+Tab goes the other way |
| fix | The statistics bar was counted in the background while the level changed. A count could fail, or show numbers of a room that was half changed, and the log of a day had dozens of warnings about it | The objects and the room are counted between two changes, and the numbers are those of the level as it is. A change that comes meanwhile is counted next |
| fix | With monitors of different scales, the menu of a right click could open away from the pointer. So could the function list of the event sets, the preview beside a path in the level settings, and the messages in the corner of a view | They open where they belong, also on a monitor left of or above the first one. A window that does not fit there stays on the monitor of the pointer |
| fix | A window that the command palette opened closed at once, as if with OK, when the 3D view had the keyboard before; the level settings were applied that way | The Enter of the palette opens the window and does nothing more, also while it is held. In TombIDE the same |
| new | The command palette (Ctrl+Shift+P) showed names only | Commands that have an icon in the menu, the toolbar or a panel show it beside the name, also the ones that add a light |
| fix | The lists of event sets and functions were white in the dark theme | Dark |
| fix | A sprite whose picture is in no wad of the level was invisible and could not be clicked | It shows the marker of a missing object |
| fix | After loading a wad or a model, the item browser and the imported geometry browser showed an item, but placing it with the key or the object brush did nothing until you picked one | The item shown is the chosen one |
| fix | The buttons of the texture panel, the item browser, the imported geometry browser and the trigger list did not name their keys | The tooltip shows the key, as in the other panels |
| fix | Two quick right clicks on overlapping portals or triggers in the sector grid reset its zoom | Every right click selects the next one, and its name stays in view. A right double-click elsewhere resets the zoom as before |
| fix | The trigger list did not scroll to a trigger selected elsewhere | It does |
| behaves differently | "Import rooms" was in the Rooms menu, though it does not place the rooms that the editor exports | It is hidden there, as in the classic editor. The search for commands still finds it |
| looks different | Flyby markers, volumes, outlines | The latest changes of `wpf_new_renderer`, merged |
| fix | Cut deleted objects that could not be copied | Nothing is deleted when nothing was copied, and a message says why |
| fix | An object with an imported geometry, or a room, that was pasted into a level of another folder lost the model and the textures when the level was opened again. With a file of the same name in the other folder it showed that one | It keeps its own files |
| fix | An object with an imported geometry that was pasted with Ctrl+V showed a copy of the model, and a later change of its file or its scale did not reach the object before the level was opened again. When the level had a file twice, with two scales, a paste from the menu took the first one | The object shows the model of the level that it was copied with |
| fix | An imported geometry whose model was removed from the level could not be copied and pasted | It is pasted without a model |
| fix | Pasting only outer walls inside of a room did nothing and left an undo step | A message says that no sector lies within the walls, and there is no undo step |
| fix | A file whose name only ends with the letters of a format, such as `.xlsx` with those of the DirectX format `.x`, was taken for a file of that format when it was dropped on the editor | It is left alone |
| fix | Pasting a trigger whose target is gone was refused as "clipboard data is invalid" | It is pasted without a target |
| fix | A new trigger for one selected switch, key hole, puzzle hole or bridge started with the type "Trigger" | It starts with the type that fits the object, as it does for a group |
| fix (TR1, TR1X) | A new trigger on an empty puzzle hole started with the type "Trigger", because the catalog gave the four holes names that Tomb Engine does not have | It starts as a "Key" trigger |
| fix (TR1, TR2) | A wad converted to Tomb Engine: the puzzle items, puzzle holes and filled puzzle holes of TR1 found no slot, and the first filled hole of TR2 went to the slot of the third | They go to the slot of the same kind and number |
| fix (TR1 to TR5) | A wad or a level converted to Tomb Engine, or a single object copied into a Tomb Engine wad: many objects, sprites and sounds had no counterpart or the wrong one. For example the flame emitters of TR1, TR2 and TR3, the pistols of TR3 and the smoke emitters of TR3, TR4 and TR5 were left out, the hammerhead of TR4 became a shark, and the trapdoors of TR1 could be pulled open by hand | They go to the counterpart in Tomb Engine. What is not certain is as before |
| fix (TR1, TR2, TR3, TR5) | In a wad converted to Tomb Engine some objects still got lost, replaced each other or became other ones. For example the water crocodile, the panther and the water rat of TR1 and the moray eels of TR2 took the place of the crocodile, the lion, the big rat and the barracuda, only one of six TR2 objects such as the gong, the detonator and the helicopter was left, and the crow of TR5 and the third flame emitter of TR3 were missing | Animals that Tomb Engine does not have are left out, and the question before the conversion names them. The others have their own slot or the right one. More sounds of the animations are the right ones, for example Larson's shot (TR1), the zipper (TR2) and the crow (TR3) |
| behaves differently | A level or a wad converted to Tomb Engine: an object without a slot of its own gets one of the ANIMATING slots | It still does, but more objects have a slot of their own now, so the others get other ANIMATING numbers than before, for example 74 instead of 78 for the binocular graphics of TR4. If you convert a project again, check the ANIMATING numbers in your scripts. Projects that are converted already stay as they are |
| fix | A Tomb Engine level with an event that names an object by its former name, such as `CLASSIC_ROLLINGBALL`, gave an error in the game until somebody opened the event | Opening the level gives the object its current name, so a build is enough. The level is not marked as changed |
| fix (TR1, TR2, TR3) | "Remove unused objects" also removed objects that the game makes or needs itself, such as the mutants in the pods of TR1, the dragon of TR2 and the keys in the inventory | They stay in the level |
| fix | Some objects had a wrong name, for example "Sword of Damocles" for the second falling ceiling of TR1 and "Hydro propeller" for the UPV of TR3 | They have the name of what the engine does with them |
| fix (Tomb Engine) | Five objects had a name that the engine does not know, for example CLASSIC_ROLLINGBALL. A node or a property with such a name gave an error in the game | They have the names of the engine, for example CLASSIC_ROLLING_BALL. A node that was saved with the old name keeps its object: open the event and save the level once |
| fix | A new trigger for a group with, for example, a switch and a key hole took the object of the one and the type of the other: a "Key" trigger on the switch | Object and type come from the first of these objects in the group |
| fix (TRNG) | Trigger window: after a change from one flipeffect or action to another, a list could still show the entries of the first one, and what you picked was saved as 0. Flipeffect 78 after 54, for example | The list always belongs to the chosen flipeffect or action, and what you pick is saved |
| fix (speed) | Trigger window: a list with thousands of entries took several seconds to open, for example the timer of flipeffect 371 | It opens at once |
| fix | OK in the window of a static set its OCB to 0 | The OCB is shown and kept |
| fix | In the event set editor, a click on a folder took the event set from the volume, and deleting a folder gave it another one | The volume keeps its set. Picking or finding another set, deleting the set itself and "Unassign" change it, as before |
| fix | The box "Enable" of the event set editor was always empty and did nothing, so an event that is on looked off and could not be switched off | It shows and switches the event, with OK, Cancel and undo as for the rest of the event |
| fix | Cancel in the event set editor could switch a volume off | Every volume is as before |
| behaves differently | The options of a volume and the activators showed only when the editor was opened from a volume | The activators show for every volume event set. The options show as soon as a volume is selected |
| fix | Undo after dragging a room in the depth bar put it at a wrong height | At the old height |
| fix | A single drawing failure switched the 3D view to low quality for good | Only a lack of memory does. The switch is under Options > 3D window: **a tester whose editor is stuck in low quality turns it off there once** |
| fix | After a failure of the graphics driver the message asked to report an error, and closing could fail | The message says to save and start again, and closing works |
| fix | Changing the game version left old sprites and overlays in the 3D view | It is drawn again |
| fix | Room tags were kept only when the text box lost the focus, and a suggestion needed two clicks | Every letter counts, one click takes a suggestion, and one input is one undo step |
| behaves differently | The suggestions for a room tag also held tags that only the selected room has | They hold the tags of the other rooms |
| fix | Resize room: after "Allow rooms bigger than ..." was switched off, OK still used the larger numbers that the boxes no longer showed | The numbers go down to the limit. A room that is too large already opens with its size and the warning |
| fix | A double click on the scroll bar of the object list, the trigger list or the function list of a node opened or took the selected row | Only a double click on a row does |
| fix | A click into the tags box of a room and out of it wrote existing tags in lower case, with an undo step | Nothing changes until you type |
| looks different | The lines of the 2D map were soft, and the outlines of rooms had round corners at a small zoom | Outlines, grid and dotted portal lines are sharp with closed corners at every zoom and screen scale, as in the classic editor |
| looks different | Far out, the grid of the 2D map ran together to an uneven gray, and the lines at each tenth sector were lost in it | The thin lines fade away while they come close together. The lines at each tenth sector stay |
| looks different | The 2D map was white in every theme | Its sheet, grid, outlines, numbers and depth bar match the theme of the window. Rooms keep your view colors, and a 2D background that you set yourself is used as it is. For the old look, choose **Classic (light)** at **2D map colors** (Options, View colors) |
| looks different | The depth bar of the 2D map had the colors of the theme on the light map: a dark bar without visible marks, and pale numbers | Marks and numbers can be read in every theme and on every background. Locked rooms have the wide stripes of the classic editor again |
| looks different | On a dark 2D background, such as the one of the preset **Dark**, the grid was glaring and the numbers and outlines were hard to see | They fit the background, also with **Classic (light)** |
| fix | "Delete lights in selected rooms" asked whether to delete all lights in the level | The question names the selected rooms. What the command deletes is the same |
| fix | Moving a locked room asked "Unlock and continue?", and Yes only unlocked it | Yes unlocks the room and moves it. Undo takes back the move first, and then locks the room again. A room that you drag in the 2D map moves as far as you had dragged it when the question came |
| fix | A part of an animated texture that a group tool had put on a face stood still when you picked it from the face and painted it on another | The painted part plays the animation too. A new selection on the texture map is a texture of its own again. Existing levels are not changed; paint the still faces again to animate them |
| fix | "Delete all" of objects, triggers and lights, "Delete missing objects" and Delete in the search window could not be undone, and their questions said so | Each is one undo step, with the triggers that pointed at the objects. The questions no longer warn |
| fix | Renaming an object and "Assign and copy script ID" could not be undone | Each is one undo step. The same name again is none |
| fix | Undo of a flyby camera that you put between others left the later cameras with their raised numbers | They get their old numbers back |
| behaves differently | A pasted volume whose event set has the name of a different one in the level left two sets of that name, and nodes found only the first | The pasted set gets the name of a copy, such as `Door (copy)`. Pasting again uses that set |
| behaves differently | The statistics bar said "Safe object count is exceeded." for a level above the maximum, in the engines whose safe and highest number are the same | It says "Maximum object count is exceeded." |
| fix | Pasting or dropping rooms could not be undone, and undo of a pasted object left the imported geometry and event sets that came with it in the level | One undo step takes all of it away, and redo brings it back |
| fix | "Import rooms" could not be undone | One undo step takes the geometry and its objects away. An import that fails leaves the level as it was |
| fix | Undo of a new room could not be redone | It can |
| fix | The room box of Room Options was empty after another level was opened or the selected room was renamed, and the boxes for the room type, reverb, effect and flipmap could lose their text too | They show the selected room and its values |
| fix | A room that you copied with Ctrl+drag in the 2D map landed short of the mouse, by as much as you had moved before the copy was made | It lands where the mouse is |
| fix | Ctrl+drag of rooms in the 2D map left an undo step for a move that did not happen, and undo then moved the original rooms | Only a real move is a step |
| fix | A click on the gizmo, and commands of the geometry that changed nothing (realign, smooth, flatten, set floor and others, also Y and H on a sector without a split), left an undo step that did nothing and emptied the redo list | Nothing changes: no step, redo stays, and the level is not marked as changed |
| fix | A new default texture and a change of the palette could not be undone | Each is one undo step |
| fix | Undo of the color of a room sprite left the new color | The old color comes back, and redo brings the new one |
| fix | Undo after "Replace object" with a sound source ended with an error and left the new sound | The old sound comes back |
| fix | "Replace object" with "Object ID and OCB" (or "Model and Scale") did nothing when the new object was of the same kind and only the OCB or the scale was different | The OCB or the scale is replaced |
| fix | Copying a text (script ID, Lua name, position, object statistics, item group, trigger script, exported nodes, path variable, build log) ended with an error when another program was using the clipboard | It is tried several times. If it still does not work, the log says so, and in the main window a popup too |
| fix | Right click on an imported geometry whose model was removed from the level settings offered "Reload imported geometry", which did nothing but an error | The item is grey until the geometry has a model again |
| fix | TRNG: the statistics bar still spoke of the safe object count when the level had more objects than the engine can load (1024) | Above 1024 it says "Maximum object count is exceeded." |
| new | Nothing in the toolbar said that the fly mode is on | Its button is pressed while the camera flies |
| new | Nothing showed where an enemy can walk before the level was played | "Draw enemy reach" (View menu, a toolbar button beside "Draw slide directions", or a shortcut of your own; off at first) marks the floor that the selected enemy can get to, with a line round it. Sectors with the Box flag on the way have a second color and stripes, as a door or a block can close them. While the enemy is selected, its label says how it moves. For an enemy whose movement is not known, or that does not use the pathfinding, the label says why no floor is marked. After a change of the level the floor is gray until the new one is found. The two colors are on the page "View colors" of the options. A toolbar that you changed yourself gets the button with a right click on it, "Customize...". |
| new | The mouse pointer is hidden while the camera flies, so nothing showed what exactly is in the middle | A small white cross with a dark edge marks the middle of the 3D view in fly mode. It is on at first; "Draw crosshair in Fly Mode" in the options (3D controls, Other) or the command "Draw crosshair in fly mode" turns it off, and the toolbar can hold a button for it. |
| new | Animated textures stood still in the 3D view | "Animate textures and effects" in the View menu, in "Draw effects" of the toolbar, and as a command without a key plays them on the faces of the rooms. It is off at first and remembered. Frames play at the speed of the set, and rivers and waterfalls scroll. What moves is found by the code of the compiler, so a face moves here when it moves in the game, also a turned or mirrored one, a triangle and a part of a frame. The speed is a rough one where the game takes it from its script (TR4 and TR5: the texture passes by once a second). The view draws only when a picture changes, and rests while another program is in front or no animated face is in sight. These stand still: sets that a trigger moves on (P-Frames of TRNG), videos, and animated textures on objects. |
| new | The emitters of flames, jets and smoke were only a null mesh in the 3D view | "Show particle effects" in the View menu, in "Draw effects" of the toolbar, and as a command without a key shows them about as the engine of the level does. It is on at first and remembered. TR1 and TR2 show the flame sprite, TR3 its big and small flames and the side flame, TR4, TRNG, TR5 and Tomb Engine the fires, the jets and the smoke that the OCB asks for. The sprites come from the wads; without them only the null mesh is there, as before, and the null mesh is still what a click selects. They stand still until "Animate textures and effects" is on, and the view then draws by itself only while one is in sight. An emitter shows its effect whether or not it burns from the start. The nearest 64 are drawn, and none that are farther than 40 sectors. The view shows no light of the flames on the room, and no lightning, bubbles or fire ropes. In Tomb Engine levels the same switch shows `WATERFALL_EMITTER`, whose drops fall through the portals to the floor, a bridge or the surface of water and end in mist, and `FIREFLY_EMITTER`, whose flies are light, or dark with a negative OCB. Unlike in the game, the flies have no tails and closed doors, trapdoors, crumbling floors, platforms and blocks do not stop the water. What a script sets for a waterfall is not known to the editor, so it has the speed and the size that the game starts with. Many large waterfalls in sight get thinner, so that together they have no more drops than the game can show |
| new | Which object a trigger sets off, and which triggers set off an object, was only written in lists and labels | The extension "Trigger links" comes with Tomb Editor and is turned off at first (options, Extensions). Turned on, thin arrows go from the selected trigger to everything it acts on, and from each of its triggers to the selected object; a group shows those of its objects, and the sectors of each trigger have a border. What was selected last counts: when sectors were selected last, every trigger that lies on them shows its arrows, also while an object is still selected, so you see what happens when Lara steps there. Cameras, sinks, statics and the objects in the timer and extra fields of TRNG count, a flyby trigger points at the first camera of its sequence, and for Tomb Engine a volume or an event trigger points at the objects that the nodes of its event name. What a script function does is not known and has no arrow. Behind walls the arrows are faint, and they lead into rooms that are not drawn. They have the trigger color of the color scheme and are there in Geometry mode. Five options change that: "Show in all modes", "Only for selected triggers", "Only in the current room", "Arrow head", and a color of your own instead of the one of the color scheme. "Draw trigger links" in the Extensions menu, which can also have a toolbar button and a shortcut, turns the arrows off for a while |
| new | The arrows of the gizmo always pointed along the grid | A toolbar button beside the one of the fly mode, "Gizmo arrows along the object" (also a command without a key), points the arrows and the handles of the size along the axes of the selected object as it is turned. It is off at first and remembered. An object along the grid, also after a quarter turn, keeps to the grid as before; in any other direction the steps (512, or 128 along its Y axis; 64 with Shift; none with Ctrl) count from where the drag began. What has no direction keeps the arrows of the grid: point lights, shadows, effect lights, fog bulbs, fixed cameras, sinks, sound sources, sprites and ghost blocks. A group follows its own turn. The rings stay as they were |
| new | A drag of the gizmo showed only the present place and turn of the object | The text beside the object also tells the change since the press, such as "Moved by 1024 along X", "Moved up by 256" or "Turned by 45 degrees around Y" |
| behaves differently | A box volume had three handles for its size. They multiplied the length from its middle, so a side did not follow the mouse, and every drag rounded all three lengths to the grid | Each of the six sides has a handle. The side follows the mouse and the opposite one stays, also when the box is turned; with Alt both go. Only the dragged length is rounded, to 512, 128 with Shift or 1 with Ctrl |
| behaves differently | The gizmo of the 3D view had a fixed size in the level: hard to grab from far away, larger than a small object close up, and all its handles stood in the way of a drag | It has the same size on the screen from every distance, also with a scaled display; in a view smaller than 640 pixels it shrinks with the view. The lines are slimmer. The handles on the sides of a box volume are flat squares that lie on the side, and those on the far sides are faint. A drag shows only its own handle, in yellow. "Classic gizmo with a fixed size in the level" in the options (Gizmo) brings back the old size, look and handles. The sizes in the options keep their numbers: a tenth of a pixel each, or a unit of the level for the classic gizmo. The editors of WadTool are as before |
| new | A volume could be selected only by its icon in the middle | With the selection tool a click within 5 pixels of an edge of a box or of the rim of a sphere selects it too, a double click opens its properties and a right click its menu. The area takes no click, a wall or a model in front hides the edge, and of several edges the nearest counts. The gizmo comes before an icon, and an icon before an edge. The outline that a click would select lights up in white. With "Allow selection in any room" off, only outlines in the current room count. Shift and Alt keep their meaning for sectors |
| looks different | The icon of a selected volume was as large as the others and covered the handles of the gizmo | It is at most 24 pixels large and is drawn below the gizmo |
| new | The fields for the scale in the "Transform edit" window were grey for a box volume | They take its three lengths, in units |
| behaves differently | A volume could be pasted, alone or in a room, into a level whose game has none. With "Draw volumes" off, such a volume could be neither seen nor selected, and the command to turn it on was off | It is left out when pasting. The icon of a volume that is there already, after a change of the game version, always shows and can be selected and deleted |
| looks different | All sides of a box volume had the same color, so its shape was hard to see | The sides have slightly different shades. The outline is as before |
| behaves differently | In the lighting mode of the 3D view, two rooms with different light met at a portal with a hard edge. The game has no such edge, because the build blends the light there | The view shows the blended light, worked out by the code of the build: the room setting for it, water beside dry rooms, solid portals, flip rooms and the fast build count as they do there. Light still never shines from one room into the next, and the built level is as before |
| behaves differently | In the lighting mode of the 3D view, room light above 1.0 made every texture milky, in the same way for all engines | It looks as in the game. Tomb Engine and TRX brighten the texture, so black stays black, up to 2.0 (TR1X and TR2X with their default contrast: 1.5). TR4, TRNG and TR5 add gray, less than the view did. In the old TR2, light above 1.0 changes nothing. Light up to 1.0 looks as before, and so do objects |
| new | In the lighting mode of the 3D view, an object had one color from its tint and the ambient light of the room, whatever lights stood beside it | "Show room lights on objects" in the View menu (also a command, and a button that the toolbar can hold) draws imported geometry with "Calculate from room lights", and static meshes that are merged into the room, with the light that the build gives each vertex. Moveables, Lara included, and the static meshes that Tomb Engine lights by their normals get the light that the game of the level gives them, each engine by its own rule. It needs "Show real tint for objects". It is off at first, because a dragged light costs more time: the light of the objects follows in the next frames. Other static meshes, and moveables that have their own light in the mesh or a tint in a classic engine, look as before |
| new | A floor, a ceiling or a wall was one or two flat faces | An extension can add finer faces to it, such as rounded ground or rubble. The 3D view and the game show them with light and texture, but nothing collides with them. They stay in the level without the extension too, and go along when sectors and rooms are copied. "Remove added faces" in the Rooms menu removes them from the selected rooms, with undo; it is only there when a selected room has some |
| new | Fog bulbs were only spheres in the 3D view, and nothing showed the fog in the distance | "Show fog bulbs" and "Show distance fog" in the View menu (also commands without a key) draw both in the lighting mode as the engine does, the distance fog while the camera flies or is previewed. The values come from the script of the game (`script.dat`, the game flow of TRX, `Gameflow.lua`). When the script does not give them, the default of the engine is shown and a line at the top of the view says so. Both are off at first and remembered. TR5 has no distance fog that could be proven, so that switch is grey there |
| behaves differently | The toolbar had a button for each effect of the 3D view | "Draw effects" beside "Draw objects" opens a menu with the animated textures, the extra blending modes, the transparency, the bilinear filter, the tint and the room lights of objects, the fog, and the particle effects. Both menus stay open while you tick. The toolbar starts with its new default buttons for everybody, once: neither the buttons of version 2.0.2 nor the ones of earlier builds of 3.0 are taken over. The single buttons are in "Customize..." of its context menu, and what is changed there is kept |
| behaves differently | TR4, TRNG and TR5: the 3D view drew teeth spikes upright at their position, whatever their OCB said | They stand where the game puts them: the lowest three bits of the OCB are the direction, and the next bit is the axis. New spikes have OCB 0, so they hang from a sector above their gizmo and point down; OCB 4 stands on the floor and points up. The gizmo, the label and the saved position stay at the object, and the built level is as before |
| behaves differently | The fly mode started with a speed of 5, which is very slow | It starts with 15, three times as fast. Settings taken over from an older version keep the speed that they hold, also the old 5. The option is "Fly Mode move speed", and Shift still doubles the speed while Ctrl halves it |
| fix | The fly mode did not start during the preview of a camera or a flyby sequence | Its button and Shift+Z end the preview and start it |
| fix | The floating toolboxes over the 3D view disappeared while another window was in front, and otherwise lay on top of all windows, also of the editor's own floating panels | They stay, and go behind other windows together with the main window, as in the classic editor |
| fix | The grip of the floating toolboxes was smaller and brighter than the one of the nodes | Both have the same one, as in the classic editor |

### Dialogs and event sets

| Kind | Before | Now |
| --- | --- | --- |
| fix | A node that named an object which was deleted or renamed took the first object of the list as soon as you opened its event | The list shows nothing chosen, and the node keeps the name until you pick another object |
| fix | The lists in the nodes of the event set editor kept the objects of the moment the window opened, so a node for a new object got another object | They follow the level |
| fix | Event sets could be dragged into folders only | They can be dragged between others and to the end of the list; a line shows the place |
| fix | The keys for nodes did nothing while the list of the event sets had the focus | They work. Delete and Backspace still belong to the selected event set there |
| fix | The function list of a node opened only with a right click on its function | It opens with a right click anywhere on the node |
| fix | Typing in the search for event sets already changed the event set of the volume | Only Enter does |
| behaves differently | Keyboard layout and sound source: Enter in the search went to the next match, with a button for it | The list shows only the matches. Down goes to them, a click selects one |
| behaves differently | Function list of a node: Enter in the search went to the next match, with a button for it, and Escape closed the list at once | The list shows only the matches and opens their sections. Down goes to them. Escape first clears the text, the next one closes the list |
| behaves differently | Level settings: the sounds were filtered after Enter or a click on the filter button | They are filtered while you type. The button is gone |
| fix | Keyboard layout: Delete in the search box took the keys away from the selected command | It deletes text. A command that the search hides keeps its keys |
| looks different | The grid of the node editor was bright and its lines two pixels thick | It is only just visible, with thin lines, as in the classic editor. This holds for every theme |
| fix | A sound that a node plays went on after the window was closed | It stops, also when another event is picked |
| fix | Shift had no larger step for the vector values of a node | It has |
| fix | A blue frame lay around the whole node editor after a key was pressed, on top of the edges of its buttons. The texture map, the flyby timeline and the frame bar of the animation editor had it too | The frame is gone, as in the classic editor |
| fix | The node editor and its buttons were cut off when the list of the event sets was wide, also when that width came from a larger window or from the classic editor | The list leaves the node editor the room that all its controls need, and has its width again in a larger window |
| fix | On a screen at 125 percent, the event set editor cut a pixel off its right edge, for example off the last letter of "Enable" | Everything is whole at 125, 150 and 175 percent |
| fix | The mouse wheel over a list, a check box or a text in a node scrolled the graph | It is for the control under the mouse: a list goes to its next or previous entry, as numbers did already. Over a control that does not use the wheel nothing moves |
| fix | Level settings: textures, object files, imported geometry, sound catalogs and sample paths could be added, but not deleted or moved. Delete in the imported geometry window did nothing either | The buttons and the Delete key work, on all selected rows |
| fix | The answers of the question before an imported geometry is deleted were reversed: Yes kept the model, and No or closing the question deleted it | Only Yes deletes it |
| fix | A double click on a model in the window of an imported geometry did nothing | It assigns the model, as the text of the window says and as in the classic editor |
| fix | An imported geometry could not be renamed | The name can be edited in the level settings and in the window of the object |
| behaves differently | A model that was just added had to be searched for in the list | It is selected, and the list scrolls to the selected model |
| fix | Level settings: the paths no longer showed their absolute path, the pictures not their full size or why they could not be loaded, and the sound buttons had no explanation | Tooltips show them |
| fix | Level settings: the preview of a texture or wad covered the rows and could leave the screen | It opens left of the button, inside the window |
| fix | Search: Delete did nothing while a result had the focus | It deletes the selected results |
| fix | Search: a further result that was added to the selection was not shown in the editor | It is shown |
| fix | Replace object: an item could not be dropped on the text boxes | It can |
| fix | Sound source and "Choose room": a double click on the scroll bar pressed OK | Only a double click on a row does |
| fix | Sound source: Play was off when the sound is missing | It says that the sound is missing |
| fix | Flyby camera: Shift changed the depth of field values by 10 | By 128, as before |
| fix | Toolbar layout: Remove, Move and Add always used the first separator | They use the separator that you picked |
| fix | Animated textures: Replace, Delete and Move used only one of several selected frames | All selected frames |
| fix | Animated textures: the largest numbers were lower than before (120 frames per second, 256 generated frames, whole degrees) | 1000, 32767 and two decimals. The captions name cycles and degrees for Tomb Engine |
| fix | Animated textures: a repeat count was lost when you pressed Tab and closed the window | It is kept |
| fix | The animated textures window, the material editor and the color picker did not keep or take over their old place | They do |
| fix | Trigger window: Shift changed a number by 10 | By 256, one step of the upper byte, as before |
| fix | Trigger window: importing a script line gave the objects that were shown before a script ID, even when you cancelled | Nothing changes before OK |
| fix | A new order of the event sets could not be undone | It is one undo step. OK without a change leaves the order in the level alone |
| fix | Level settings: a texture, object file, sound catalog or sample path that was just added was not selected | The last new one is selected and in view |
| fix | Animated textures, also in WadTool: the texture of a frame could not be picked in the list, which showed an empty box. Check boxes in lists turned into such a box while they were edited | The list of textures and the check boxes are shown |
| fix | Flyby camera: closing with X keeps the changes, but lost a number typed without Enter | It keeps that number too |
| fix | Closing the window of a moveable, a static or an imported geometry by its X kept the color that you had only tried out. Cancel took it back, but the 3D view kept showing it. The test sound of the sound source window went on after the X | The X does what Cancel does: the old color is back at once in the 3D view too, and the sound stops |
| fix | OK or Apply in the level settings, pressed while an added wad or sound catalog was still loading, dropped it without a word | OK and Apply are available again when the files have loaded |
| fix | The level settings closed with an error when the list of merged static meshes held one that its wad no longer had | The list names the slot of such a static mesh |
| fix | The windows of a trigger, camera, sink, sound source, memo and sprite made no undo step, so Ctrl+Z took back the step before | OK with a change is one undo step. OK without a change does nothing |
| fix | The windows of a moveable, a static and an imported geometry left a step after Cancel when a color was tried out, and two after OK from a double click. The transform window and the color of a light left one after Cancel as well | OK is one step and Cancel none |
| fix | The item properties panel made no undo step | Each change is one. Changes of one property that follow within a second are one step, and so is a visit to the color picker |
| fix | Changes in the animated textures window could not be undone | They are one undo step when the window closes, and one more each time you go back to the main window in between |
| fix | "Remap animated textures too" in the texture remap window could not be undone | Undo brings the rooms and the animated textures back together, and the text of the box no longer warns |
| fix | "Build level" added missing sound catalogs, sounds and sample paths to the level settings without an undo step and without marking the level as changed | It is one undo step, and closing asks to save |
| fix | A new or copied event set could get the name of another one, for example the second copy of a set. Nodes and the engine then found only the first of them, and a new name for one moved the nodes of both | Each gets a name of its own: a new set the next free number, a copy "(copy)", "(copy 2)" and so on, as rooms do. Levels that have two sets of one name already open as before |
| fix | "Replace object": a swap with only one object chosen left the old text in the emptied field and the old choices of what to compare | The emptied field asks for an object, and the choices are those of the object that is now the source |
| fix | Two event sets with the same name counted as one when they differed only in the activators, in the "else" nodes, in the kind, size or lock of a node, or in the names of arguments. A pasted volume then took the set that was there, and in the built Tomb Engine level a volume could run the other set | They count as one only when everything in them is the same. A pasted volume brings its own set when it differs |
| fix | An error in a file of the node catalogs dropped the rest of its nodes without a word | The window of the event sets warns when it opens, with the name of the file and the reason; the log has the same |

### Small sizes

| Window or panel | Smallest size before | Now |
| --- | --- | --- |
| Level Settings | 720 x 420 | 960 x 540 |
| Options | 520 x 420 | 640 x 420 |
| Replace Object | 540 x 270 | 600 x 270 |
| Memo | 300 x 250 | 320 x 250 |
| Animated Textures | 760 x 560 | 800 x 560 |
| Material editor | 537 x 724 | 537 x 480 |
| Texturing panel | 286 x 100 | 286 x 220 |
| Sector Options and Room Options | 285 wide | 290 wide |
| All other panels | none | between 140 x 90 and 360 x 120 |

### What the engines can do

| Kind | Before | Now |
| --- | --- | --- |
| fix | TR1X, TR2X and TR3X: warnings at the limits of the old games, such as 256 moveables, 20 lights or 2800 faces in a room, and 1800 texture infos | The limits of TRX count: 10240 moveables, 1024 rooms, 32767 lights, vertices and faces in a room, and 32768 texture infos |
| fix | TR1X, TR2X and TR3X: "Portal ... can't be added" for a floor or ceiling portal to one of the last rooms of a level with more than 255 rooms, although the portal works in the game | No warning. The order of the rooms in the level is as before |
| fix | TR3X, a level with more than 255 rooms: a sector with a floor or ceiling portal to one of the last rooms had a wrong pathfinding box. Enemies went wrong ways, and the game could crash. TR1X and TR2X were right | The box is right. Build the level again to get it |
| fix | TR1X and TR2X: the level settings said that Lara cannot crawl there | The tooltip of the box "Lara can crawl" says how it is: TRX lets her crawl by default, a player can switch crawling off or on, and `enable_crawling` under `enforced_config` in the game files decides it for your game. The check of where Lara can go counts without crawling until you tick the box |
| fix | TR2X: two light effects of a room were called "Move" and "Glow & Move" | They are called "Flicker" and "Sunset", as in TR2. The level is the same |
| fix | TombEngine: floors between two clicks and 36 degrees counted as slides in some places and not in others | Lara slides from 36 degrees on, which is a rise of 744 units over a sector, and everything in the editor says the same: the slide arrows and the mark for illegal slopes. Slopes in whole clicks are judged as before |
| fix | TombEngine: a water room with the light effect "Reflection" had no caustics | It has them, unless "No caustics" is on. Build the level again to get it |
| fix | TombEngine: on the back of a double-sided face of a room, or of a static mesh that is merged into the room, the light of moving lights changed with the view, and bump maps did not show | The back is lit like any other face. Build the level again to get it |
| fix | TombEngine: "Select all but shatters" in the level settings and the category "Shatterable" of the content browser went by the slot of a static mesh | They go by the option "Shatter" that the wad gives the static mesh, as the engine does. A static mesh that shatters is no longer merged into the room by that button |
| changed | TombEngine: the level settings offered a texture for the font, which the engine never uses | The field is off for TombEngine, as it is for TR1 to TR3. A path that is stored in the level stays there |
| new | TombEngine: nothing said that the engine loads 8192 samples at most | The level compiler warns when a level has more |
| fix | "Autodetect" and "From wads" in the list of the sounds of the level settings read the level as it was before the changes in the window | They read what the window shows: a wad that was just added or taken out counts, and so does another game version |
| fix | WadTool showed the Lua properties of TR1X, TR2X and TR3X mixed for the wads of every classic game | A TR1 wad shows those of TR1X, a TR2 wad those of TR2X and a TR3 wad those of TR3X. Wads of TR4 and TR5 show none, because their engines have none. Values that a wad already holds stay in it |
| fix | TombEngine: the flag "Vignette" of a flyby camera | It is called "Hide Lara (the vignette is not drawn yet)", because that is all it does today |
| fix | The last flag of a flyby camera, 15, was called "Unused" | It can keep a sequence from starting. The name says on which camera of the sequence: the last one in TRX, the first one in TR5 and TombEngine |
| fix | TRX: the reverb "Pipe" of a room | It is called "Pipe (as Large)", because TRX plays it so |

## Old levels

A level compiles as before, with these exceptions:

| Kind | Before | Now |
| --- | --- | --- |
| fix (Tomb Engine) | A trigger that runs an event set that no longer exists could run the triggers of another sector, for example "finish level" | The sector gets no trigger; the warning is the same as before |
| fix (TR4, Tomb Engine) | A wall textured with a group tool from an animated frame did not animate, or not in step | All parts animate in step |
| fix | In a build that animates the parts of an animated texture from a group tool, a part could lie turned to another side in the game and with "Animate textures and effects", by a quarter with a texture just as it is selected on the texture map | The part lies as in the editor, however its texture is turned or mirrored, on ceilings and on both sides of a face too. Whole frames were always right. Build the level again |
| fix (TR4, TR5, TRNG) | A scrolling texture stood still on a triangle whose texture was turned in the editor, while the faces around it scrolled | It scrolls |
| fix (TR4, TR5, TRNG) | Triangles of merged statics, imported geometry and objects, and the back of double-sided triangles, could show a scrolling texture turned to the wrong side | They show it as in the editor |
| fix | A picture at the right or lower edge of its image that a group tool spread over several faces could be black on some faces, or show another texture, for example 64 x 64 pixels over 7 sectors. The same happened to parts of animated frames | All faces show their part |
| fix | A level last saved in 2018 or earlier: a room with both mist and reflection opened with reflection only | It opens with mist, as it did up to version 1.2.8 |
| fix | A flip map fills or empties a pool, and the room above it has a flip room too: the room above took the water effects from the base state. A pool that is filled had no reflection and no moving surface, one that is emptied kept both | The flipped room above shows the effects of the flipped pool. A room above without a flip room still has those of the base state |
| fix | Where several pairs of rooms meet at one corner, the light at their portals ran together: a dark pair of rooms got bright corners from a bright pair beside it, without any opening between them | Only rooms that a portal joins at the corner fade into each other. Such corners change their light after the next build |
| fix | One square of a hall that lies lower than the pool, anywhere in the room, took the reflection, the mist and the movement of the water away from the whole surface. The same happened to a pool with one higher ceiling square | The surface of the water has its effects whatever the other squares do. A surface on several levels or on a slope has them everywhere. **Such rooms can look different after the next build** |
| fix (TR4, TRNG, Tomb Engine) | The lights of a room whose faces are all invisible did not light Lara and the objects in it | They do |
| fix | After a flip map, enemies still went by the old floors where their way led through a portal into a flipped room, or from a floor that stays onto one that the flip map moved. They did not cross a pit that the flip map had filled | They follow the floors of the flipped rooms. **Play the places where enemies walk after a flip map once** |
| fix | In a flip room, a wall under an opening in the ceiling led up only if the room above was open there before the flip map, not after it. In Tomb Engine the corner of a flip room had the same fault with the room behind the wall | The flip room above or behind counts |
| fix (TR3, TR4, TR5, TRNG) | The room effects "Glow" and "Mist" shimmered more from strength 1 to 3, but at strength 4 less than at 1 | Strength 4 swings as widely as strength 3 and is brighter, the most that the engines have. Strengths 0 to 3 are the same |
| fix (TR3, TR4, TR5, TRNG) | A room of effect strength 1 above water of effect strength 0 was drawn white at the shimmering vertices | It shimmers like a glow of strength 1 |
| fix (Tomb Engine) | The lens flare of the sun was not drawn while the camera was in a room without the horizon, also beside a room with it | It is drawn there too, when nothing hides the sun |
| fix (Tomb Engine) | Vertices of a merged static with a glow of their own did not move with a room or a water surface, and those with a movement of their own took that of the room | The static keeps its own glow and movement, and the room gives what it does not have |
| fix (TR1, TR2, TR4, TRNG) | The engines read the intensity of a light as a number that turns negative above 4. In TR4 a light of 5 lit Lara and the objects like one of 3, and one of 8 not at all | Every intensity above 4 counts as 4 there |
| fix | The warning about too many dynamic lights in a room counted effect lights with the dynamic option, which are not in the level | It counts the lights that the level gets |
| fix, looks different (classic engines) | Where two faces of an imported model with vertex colors met in two colors, the colors ran into each other | The edge between the colors stays hard, as in the file of the model. Such a model looks different after the next build |
| looks different | Hard edges of an imported model in a glTF or GLB file were smoothed when the file was read | They stay hard, because a newer library reads the models. Such a model gets more vertices, for example 24 instead of 20 for a box. A level reads its imported models again each time it is opened, so this also shows in levels that you have. Test models in OBJ, FBX, 3DS and X files were read as before |
| behaves differently | The meshes of a DAE file (Collada) had the names from the file, for example "Box" | The newer library adds a number, for example "Box_1" |
| fix (Tomb Engine) | An imported model lost its hard edges, unless "Force sharp edges" made all of its edges hard. With vertex colors, a smooth curve also got a hard edge wherever two colors met | Edges are hard or smooth as in the file of the model. Such a model looks different after the next build, and has more vertices |
| fix (Tomb Engine) | Flyby cameras with bit 15 set did not work | They work |
| fix | Enemies took the offsets of a ghost block for the height of the floor: on a floor that is not at height 0 of its room they saw a floor at the wrong height, and even a ghost block that had never been moved stood in their way | They see the floor that Lara stands on, the drawn floor with the offsets added. Enemies can now walk over such sectors, or no longer, so **play the places with ghost blocks where enemies walk once** |
| fix | Enemies did not see a ghost block that closes a floor portal, a bridge over a pit that Lara can stand on: they saw the floor of the room below and did not cross | They see the bridge. The boxes of existing levels with such bridges change, and enemies can cross them after the next build, so **play the places with such bridges once** |
| fix | A ghost block on a diagonal step or a diagonal wall closed the triangle portal of the sector, even without offsets: a hole that Lara could stand on. One that lowered only the corner of the raised half of a step by the height of the step opened the whole portal, and Lara fell through the raised half | Only offsets of the open half close the portal. A ghost block that levels a step opens the whole portal, any other one only the half that it brings into the plane of the portal. **Look at diagonal sectors with a ghost block over a floor or ceiling portal once** |
| new message | A ghost block on a diagonal wall had no effect in the game, whatever its offsets | It moves the floor and ceiling in front of the wall. So that an old level plays as before, its ghost blocks on diagonal walls lose their offsets when the level is opened, and a message lists their rooms and sectors. TombIDE does the same when it imports the level or finds it in the levels folder, and shows the same message. The ghost blocks and the drawn sectors stay. A new level that an older Tomb Editor saves again loses these offsets too, since the older one does not know them. Ghost blocks on full walls and on diagonal steps are not touched |
| fix (Tomb Engine) | The custom bump map of a texture (window "Bumpmaps") was never used, and every compile warned "Error while loading custom external bump map" | It is the normal map of the texture, unless the material of the texture has a normal map of its own. A file that is missing, damaged or of another size is still warned about, and the bump levels of the squares count then |
| fix | Two texture areas of one color with the same number of pixels but another shape, for example 64 x 16 and 32 x 32, took one place on the texture page. A face with one of them showed parts of the neighbouring textures. Not in fast mode | Each shape has its own place. Only levels with such areas change |
| fix (classic engines) | A state change to an animation that does not exist, and an animation command that only Tomb Engine knows, were left out of the level but still counted. The game then ran the state change or the command of the next animation | Only what is in the level is counted. Other levels do not change |
| new warning | A static object that is in no loaded wad was missing in the game and nothing said so | "Static mesh '...' is missing in the *.wad files, so the game will not show it" |
| new warning | A trigger that the engine does not have was left out and nothing said so | "Trigger '...' was not included in the level because its type, target or values are not supported by ..." |
| new warning | Selected sounds that no loaded sound catalog has were left out and nothing said so | A warning with their number and the names of the first ones |
| new warning (TRNG) | Settings of animated textures exist for 40 sets; a level with more said nothing | A warning with the number of sets. Sets that no face shows lose their settings first |
| new warning | Sounds whose samples were not found were left out and nothing said so | A warning with their number and the names of the first ten |
| fix (Tomb Engine) | When a newer catalog of nodes had lost or renamed an argument of a node, and not the last one, the node showed and built the values of the arguments after it at wrong places, and the next save kept that | Each value stays with the name of its argument. A level that was saved with values at wrong places already has to be put right by hand |
| fix (Tomb Engine) | An event set of an old level was lost when a node had fewer arguments in the present catalog than in the file, which has no names of arguments | The set opens. The values keep their order, those too many are left out and new ones get their default |

An old level can show these warnings for the first time. The level itself is the same as before.

### TRNG and TRNG Community Edition

Here the next build makes something else of an old level, because the engine read some values in another way than the editor
meant them:

| Kind | Before | Now |
| --- | --- | --- |
| fix | Condition 34, "Lara is touching the Static item": the engine also took the number of the static for the number of an object, and reset the timer of that object | The condition names the static only. The same goes for conditions of a plugin that name a static, a camera, a sink or a flyby camera |
| fix. **Look through your level** | In a sector with a condition that has no extra value, such as "Present inventory item", the doors and other objects, the flip maps and the sound tracks never started. These are the conditions 1, 2, 15, 17 to 19, 26 to 28, 30, 31, 33 to 35, 46 to 51, 56 to 59, 81 and 85 to 92 | They start when the condition is true. An object, flip map or track that you left in such a sector because it did nothing works now. The code bits of the condition count too, and a trigger beside it with other bits gets a warning |
| fix. **Look through your level** | An action whose extra value is odd (1, 3, 5 and so on) and that is the first trigger of its sector ran once and never again, and the other triggers of the sector worked once too | It runs each time, as long as Lara stands there, unless "One shot" is checked. If your level needs it once, check "One shot" |
| fix | A negative timer in the first trigger of a sector switched "One shot" and all code bits on, so a door did not wait for its other triggers | The timer changes nothing but the time |
| new warning | The engine reads the timer of a sector as a number from -128 to 127, so 200 is -56 for it, and 300 is 44. Nothing said so | A warning with both numbers. For a longer time add a trigger with the target type "TimerfieldNg" to the sector |
| fix. **Look through your level** | Action 45, "Activate or Untrigger the FlyBy camera sequence", started another sequence than the one of its camera: that with the number of the camera, counted over the whole level | It starts the sequence of the camera that it names. If you picked another camera to get the right sequence, pick a camera of the sequence itself now |
| behaves differently | Flip effects 77 and 80, "Force Animation of slot for Lara", offered every slot of the wads. The engine only reads slots up to 127: it played the animation of another slot, and often left out the other triggers of the sector | The list has the slots 0 to 127. A trigger that has a larger one stays as it is until you change it: when you open it, the list shows its first slot instead, and OK saves that |
| new warning | Nothing said that a flip effect or an action has an extra value that the engine cannot read | A warning with the number that the engine reads |
| behaves differently. **Look through your level** | The number of an animation range (flip effects 56, 57, 60 and 94, condition 32) counted the sequences of the finished level: every variant of a set (mirrored, additive, a part of a frame) took a number, and a set that no face shows took none | It counts the sets, as NGLE did: first those that scroll, then the others, each in the order of the "Animated textures" window. The trigger window shows the name of the set beside each number. A number that you found by trying may mean another set now |
| fix | With more than 40 sequences, a set could play at a wrong speed, and flip effect 59, "second p-range", did nothing when the first set had several variants | Only the sets count |
| fix. **Look through your level** | A scrolling texture that a level only shows additive or mirrored stood still, and other textures could flicker | It scrolls. If you added a plain face out of sight to make it move, you no longer need it |
| behaves differently | A scrolling set with more than 16 textures in the finished level, where each frame counts again as additive and as mirrored, damaged data of the engine | The textures above 16 stand still, with a warning |
| fix | More than 2048 textures in animated sequences overran a table of the engine. The parts that a group texturing tool makes get there fast: 129 parts of 16 frames are enough. The last parts could then play at a wrong speed | They play at the speed of their set |
| behaves differently | More than 1024 animated sequences overran another table, without a warning | The last ones stand still, with a warning |
| fix (every engine) | The warning about a sound that is too long measured its file. 20 seconds at 11 kHz and 8 bit passed without one, although they are four times as long in the level, and a long stereo file gave one for nothing | It measures the sound as it goes into the level. The limit is the same: 256 KB, which are about 6 seconds, and 32 MB for Tomb Engine |
| new warning | TRNG has room for 512 rooms, flip rooms included. A level with more overwrites other data of the engine, and saving a game in it can crash. The editor said that 1023 are fine | The build warns above 512, and the statistics bar shows 512. You can still make more rooms, and the level is built as before |
| new warning | The editor said that a room takes 65536 vertices. TRNG has the table of TR4 with 8192 places, and more overwrite its memory | The build warns above 8192, and the statistics bar shows 8192. The level is built as before |
| new warning | A level could have 32767 texture infos without a warning. As in TR4, the faces of rooms can name 16384 of them, and a face with a higher one shows another texture | The build warns above 16384, and the statistics bar shows 16384. For TRNG the warning names the setting of the script that gives room for 32767: `Settings= SET_ACCEPT_EXTRA_TAILINFOS` in the [Options] section. With it you can go on, but its help says that it can disturb animated textures, so look at those. TRNG Community Edition does nothing with this setting, so its warning does not name it. The level is built as before |
| new warning | A room in a slot above 511 cannot be found by its number in the script, and a static mesh in it can be mixed up with another one | The build names the first such room. A new room takes the lowest free slot, so a room that is copied and deleted moves down |

### TR1 to TR5

What the editor said about these engines was compared with their sources and with the original games. Where a level does something else after the next
build, the row says so. The levels of TRNG and TRX stay as they were, unless a row names them.

| Kind | Before | Now |
| --- | --- | --- |
| fix (every engine but TombEngine) | The build warned about 256 moveables, although 256 still fit, and a saved game takes them too | It warns from 257 on. In TRNG the warning about crashes comes from 1025 on |
| new warning (TR4 without TRNG) | The editor said that a room takes 65536 vertices. The game has places for 8192, and more overwrite its memory | The build warns above 8192, and the statistics bar shows it. The level is built as before |
| new warning (TR4 without TRNG) | The editor said that TR4 takes 1024 moveables. The game has places for 256, and more overwrite its memory | The build warns above 256 that the game may crash. The level is built as before |
| new warning (TR1, TR2) | The editor said that a room takes 65536 vertices. The game has places for 1500, and more overwrite its memory | The build warns above 1500, with the number that the room has. The statistics bar shows 1500. Faces share their corners, so only a room with much imported geometry or many merged static meshes gets there. The level is built as before |
| new warning (TR3) | The editor said that a room takes 65536 vertices. The original game has places for 1500, and more overwrite its memory | The build warns above 1500, and says that the TR3 exe which comes with Tomb Editor has room for 12000: if you ship that one, you can go on. The statistics bar shows 1500. The level is built as before. TR3X has no such limit |
| new warning (TR4 without TRNG, TR5) | A level could have 32767 texture infos without a warning. The faces of rooms can name 16384 of them, and a face with a higher one shows another texture | The build warns above 16384, and so does the statistics bar. The level is built as before |
| fix (TR5) | The 3D view did not find the sky object of the wad, because it looked for it in another slot | With "Horizon" on, the 3D view shows the horizon of a TR5 wad behind rooms with a sky. The level is the same |
| fix | With bilinear filtering, the soft edge of a see-through texture (a grate) showed the horizon or the background of the 3D view instead of the room behind it | It shows the room behind it. An object right behind a grate still has a thin edge in the color of the room |
| behaves differently | Without bilinear filtering, the icons of lights, cameras and other objects and the arrows of the sectors were drawn with hard pixels too | They stay smooth. The setting only changes the textures of the level, its objects and its sprites |
| fix | A horizon whose model reaches more than about 7,800 units from its origin had a black hole in the middle of the 3D view, because the editor enlarges the horizon and cuts off what is too far away | The horizon is drawn whole, whatever its size. In the game nothing changes |
| fix | Cancel in the windows of the volume and global event sets marked the level as changed when nothing was edited | The mark comes only when Cancel took something back |
| fix | A click into the level settings while the preview of a texture or wad was open brought the window of another program to the front | The preview closes and the level settings stay in front |
| fix (TR1, TR2, TR1X, TR2X, TombEngine) | The number of faces of a room in the statistics bar left out the second side of double-sided faces: in TombEngine everywhere, in the others on static meshes that are merged into the room | It counts the faces that the level gets, in the statistics bar |
| behaves differently | The editor did not agree with itself about a room of 32 sectors, the border walls included: "Resize room" and merging took it, and the build said that it is "very big". It works in the game | 32 is the largest size everywhere, also for the size of new rooms in the options. From 33 on the build says what happens: the far walls turn up on the wrong side of the room. The question before a merge names the size of the new room with its walls; it was one sector too low |
| fix (TR1, TR2, TR4 without TRNG, TR5) | A quicksand room that a level had from another engine was hidden in the room options, and its mark went into the level, where no engine reads it. Nothing said so | The mark is left out, and the build says that the room is dry in the game. If the light effect of the room is "Default", its vertices still move like those of a water room, as before (not in the original TR5, which moves no vertices) |
| fix (TR3, TR4, TR5) | The glide timer of a camera could not be changed, although the level had it and the games use it | It can. The view jumps to the new target with 0 and slides there with any other number. The original TR4 was tried; TR3 and TR5 were read. The level is built as before |
| new warning (TR3, TR4, TR5, TombEngine, TR1X, TR2X, TR3X) | These games read the timer of a sector as a number from -128 to 127, so 200 is -56 for them. Only TRNG levels had a warning | The build says both numbers. The level is built as before |
| fix (TR1 to TR5) | A camera that a level had from another engine kept values in the level that the game does not read: "Glide out" in TR1 to TR5, "Locked" and "Sniper" in TR3, and the second bit of "Sniper" in TR4 | The level has what the game reads: no glide out, a plain camera in TR3, and a locked camera for a sniper camera in TR4. The project keeps its values, and the game does the same as before |
| behaves differently (TR3, TR4 without TRNG) | The footstep sounds "Custom 1" and "Custom 2" were offered. The games have 14 sounds and no such ones: both played the sound of mud | They are not offered. A level that has them keeps them and is built as before, and the build says how many sectors have a sound that the engine does not have. The build says so for the sounds from "Custom 3" on as well, also for TR5, TRNG and TR3X |
| behaves differently (TR1, TR2, TR3) | A trigger that flips rooms took any number. The games have room for the flip maps 0 to 9, and a higher number makes them change other data of their own | The trigger window offers 0 to 9. A trigger with a higher number keeps it, also when you open it and press OK, and is built as before. The build says what is wrong with it |
| behaves differently (TR1X, TR2X, TR3X) | Rooms could get the flip maps 0 to 14, and triggers any number. The games have room for 0 to 9, and a trigger with a higher number changes other data of the game | The room options and the trigger window offer 0 to 9. A room or a trigger with a higher number keeps it and is built as before. The build names the triggers, and also the rooms when the level uses several flip maps |
| behaves differently (TR4 without TRNG) | Rooms could get the flip maps 0 to 14, and triggers any number. The game has room for 0 to 9, and a trigger with a higher number changes other data of the game | The room options and the trigger window offer 0 to 9. A room or a trigger with a higher number keeps it, the panel and the window still show it, and the level is built as before. The build names the rooms and the triggers |
| fix | The hints of the room options "Damage" and "Cold" said "TRNG only". TombEngine, TR1X, TR2X and TR3X have both | The hints say what each option does and where engines differ. An option that the engine does not have says so. What the levels hold was right and is the same |
| fix | A room option from another engine stayed checked and could not be taken off, because its box was disabled | It can be taken off, by the box and by the command, but not set again |
| behaves differently (TR1) | The commands and extensions could set "Skybox" and "Wind", and the invisible texture "Skybox", which the panel does not offer and TR1 does not know | They cannot. A room that has them keeps them until you take them off |
| new hint (TR3 to TR5, TRNG) | Nothing said that the original TR3, TR4 and TR5 for PC play no reverb, that TRNG needs patches of FLEP for it, that rain and snow in TRNG need the script and "Wind", and that the original TR5 shows no light effects | The hints of these boxes say so. All of it can still be set |
| behaves differently (TR1, TR2, TR3) | Rooms could get the flip maps 0 to 14, as if each could flip alone. These games flip all rooms with a flip room together, whatever the number | The room options offer one flip map, 0, and a tooltip says why. Triggers still have 0 to 9, because each number has its own code bits. A room with another flip map keeps it and is built as before. When the rooms of a level have several, the build says that they flip together |
| behaves differently (TR4 without TRNG, TR5) | A flyby sequence could have any number up to 255, and a level any number of flyby cameras. TR4 has room for the sequences 0 to 7 and 128 cameras, TR5 for 0 to 15 and 256. More change other data of the game | The flyby camera window and the timeline offer these sequences, and a room that is pasted from another level gets a free one of them. A camera with a higher sequence keeps it, and all cameras are built as before. The build says what is above the limits |
| new warning (TR4 without TRNG, TR5) | A flyby sequence whose first camera has the flag "Create tracking camera" could have any number of cameras. The game loads all of them at once and has room for 16; more change other data of the game | The build names such a sequence with more than 16 cameras. The level is built as before |
| behaves differently (TR1) | Antitriggers were offered. TR1 does not have them and takes them as plain triggers, so they turn their object on, not off | They are not offered, and an antipad is there to turn something off. An antitrigger that a level has stays, also when you open it and press OK, and is built as before. The build says what it does in the game. TR1X has antitriggers and keeps them |
| new warning (TR1) | Nothing told that the game has places for the static meshes 0 to 49 only. One in a higher slot shows another mesh or none, or the game crashes | The build and the level check name each such static mesh that is placed. Those that are only in the wads get into the level file too, so they have one warning together, which says how to leave them out. TR1X takes any slot |
| new warning (TR1) | A trigger took any flip effect. The game has 0 to 16. A higher one, or one that needs an object (0 to 3 and 14), can crash it. 12 and 13 never end: Lara cannot draw a weapon any more, or the rooms flip in every frame. It also starts a flip effect only when the same sector flips the rooms, so one that is alone does nothing | The build and the level check name such triggers. The level is built as before. The level check no longer reports a timer of a flip effect that another trigger overrides, because TR1 does not read it |
| fix (TR1) | A pickup without a tint had wrong colors in the original game when it was closer than 12 sectors. The level had the mark for "no light of its own", which the game takes as a light when it draws a sprite, and it is outside of its light table | Such a pickup has the light 1.0 after the next build. TR1X showed them right and is built as before |
| behaves differently (TR1) | A trigger that finishes the level took any number. TR1 does not read it and always goes to the next level | It offers "The next level" only. A trigger with another number keeps it, also when you open it and press OK, and is built as before. The build says what is wrong with it, and that the order of the levels is in their file names. TR1X goes to the level that the number names |
| behaves differently (TR5) | A trigger that finishes the level had a number and a timer, as in TR4, and secret triggers were offered. TR5 always goes to the next level of its script, and does nothing with a secret trigger: its secrets are the gold roses that Lara picks up | A trigger that finishes the level offers "The next level" only, and secret triggers are not offered. Triggers that a level has stay as they are, also when you open them and press OK, and are built as before. The build says what the game ignores |
| fix (TR3, TR3X) | Room sprites were not offered, and a level that had them from TR1 or TR2 lost them in the build without a word. The games draw them | They are offered, shown in the 3D view and written into the level, as in TR1 and TR2. TR3 tints a sprite with its color; TR1 and TR2 make a brightness of it, and TR3X shows the sprite as it is. The 3D view shows the same in the lighting mode. A sprite that no wad has is left out with a warning. A TR3 level that has sprites is built differently: they appear |
| behaves differently (TR4) | A placed object got a script ID, although TR4 does not read one and the editor did not show it. Copied and pasted rooms got IDs too, in every engine | Only TRNG and TRNG Community Edition give script IDs. IDs that a TR4 level has already stay in its project. The built level is the same |
| behaves differently (TRNG) | When a level became a TRNG level, an object without a script ID stayed without one, so a script or a trigger could not name it | Every object without an ID gets one, in the same undo step as the change of the engine. IDs that are there stay. When more than 6000 objects need one, a message says how many got none |

## WadTool

| Kind | Before | Now |
| --- | --- | --- |
| new | Only single meshes could be written to a 3D file, and animations only as `.anim` files | "Export 3D model" in the Selection menu and the right-click menu writes a whole moveable with its bones, meshes, textures and animations to glTF (recommended), FBX or Collada, or without animations to OBJ, MQO or X3D. "Export 3D model with animations" in the animation editor writes the selected animations or all. The window names what a 3D file has no place for: state changes, commands and speeds, and the skin of Tomb Engine models |
| new | Animations could be imported from FBX and Collada files | From glTF files too. The two presets "Model of WadTool" read back what WadTool exported, also with bones that are turned |
| new | Importing an `.anim` file replaced the whole animation, with its state changes and commands | "Import frames only" in the animation editor takes only the frames. The name, state, speeds, state changes, commands and links stay, and frame numbers stay the same. What is past a new, earlier end moves to the last frame, and a message says how much. A state change that covered the whole animation still does when it gets longer |
| fix | Animation editor: an animation imported from a 3D file ended at the wrong frame when its frame rate was not 1, lost its collision boxes, and state changes, commands and links could point past its end | It works as "Import frames only" now. A file with one frame for each game frame, as 3D programs write it, sets the frame rate to 1, so the animation is as long as before |
| fix | Animation editor: a file with its extension in capitals, such as `WALK.ANIM`, was read as a 3D model | It is read as an animation |
| fix | A rotation of exactly 90 degrees downwards from a 3D file got a wrong roll | It is right |
| new | A moveable or static could only change its size with every part scaled by hand | "Resize" in the Selection menu and the right-click menu scales the whole object by one factor, or by one each for width, height and depth: meshes, joints, key frame positions, boxes, spheres, skin and lights, as one undo step. A check box, on by default, takes the speeds, jumps and position changes along, so that the feet do not slide. A turned part stretches along its own axes, which the window says. A factor that the game files cannot hold is refused with the largest one that fits. The window opens beside the 3D view, which shows the new size with every change while the camera stays; the mouse still turns, moves and zooms the camera there, and nothing else of the main window works until the window closes. "Cancel" shows the object as it was, from where the camera is then. The object remembers its scale, also in the saved wad: the window opens with it, its factors count from the original size, and "Reset" goes back to that. Scaling in the static editor is remembered the same way. A WadTool without this feature opens such a wad with the object at its new size, warns about unknown data, and loses the scale when it saves |
| new | Static editor: every scale handle scaled the whole static | It still does while "Keep proportions" is on, which is the default. Turned off, each handle scales along its own axis. The handles turn with the static, so the static always changes in the direction that the handle is dragged |
| new | Static editor: the scale went from 1 to 128, so a static could not be made smaller | It goes from 1/128 to 128 |
| new | The arrows of the gizmo always pointed along the grid (#556, #1237) | A toolbar button in the animation editor and one beside undo and redo in the static editor point them along the axes of the turned root or static. Both editors share the choice, which is off by default and kept in the settings. The rings stay as they were |
| new | A drag of a gizmo showed only the present value, or nothing | While a handle is dragged, the text in the static, animation, skeleton and mesh editor tells the change since the press, such as "(moved by 128 along X)" |
| fix | Animations and states with a missing or wrong name: Lara in Tomb Engine, the husky of TR5, the diver of TR3 | They have the names of the engine |
| behaves differently | An object of an older game that Tomb Engine does not have, copied alone into a Tomb Engine wad, went without a question to the slot with the same number, which belongs to another object there | A message names the object, and you choose its slot. Cancel copies nothing |
| fix (Tomb Engine) | In a wad with the giant mutant, the double of Lara could be shown with body parts of the mutant | It is shown with its own body |
| behaves differently | A box typed the wrong way round was stored that way, and Lara walked through the object | The values are put in order when you press OK |
| new | Nothing showed that an object has an upside-down box | A line under the box says so, with the button "Put in order". Without a click, OK leaves the box alone |
| fix | Animation editor: inserting, deleting, pasting or resampling frames left a wrong end frame or moved sounds | The end frame follows the frames. Sounds follow when an animation is resampled or reversed, but not yet when key frames are inserted, deleted, pasted or interpolated. State changes follow only "Resample to the frame rate", so check them after the other edits |
| fix | Import of an animation from a model: when the name of one bone is the start of another one ("Bone_1" and "Bone_10", "Arm" and "ArmLeft"), a bone could get the movement of the other | Each bone gets the movement with its own name. Names with a prefix or a suffix are still found. When a movement fits several bones, it is left out and the log names them; before, the first of them took it |
| fix | Import of a skinned model: a place that more than four bones hold kept the four bones with the highest numbers, so the skin could bend wrongly | It keeps the four strongest. Import the model again to repair a skin |
| fix | Buttons at the end of a row were cut off in a narrow main window, mesh editor or animation editor | They go on in a second row |
| behaves differently | The side columns of the main window could be 150 wide | At least 190 |
| behaves differently | The static editor and the animation editor could not be made lower than a small screen | 700 x 500 and 906 x 600; what does not fit scrolls |
| fix | Mesh editor: button widths changed with the mode, and "all textures of the wad" was hidden | Fixed places, all visible |
| fix | Skeleton editor: OK after the warning about an unbalanced mesh tree dropped every edit | OK saves, Cancel goes back to the editor |
| behaves differently | The static, sprite and skeleton editors dropped edits on Cancel or X | They ask first, if something was changed |
| fix | Animation editor: undo after animations were deleted could overwrite another animation | Undo puts the deleted animations back first, with the links to them. If a filter hides all that are left, it is cleared |
| fix | Animation editor: with the state changes or the commands window open, picking another animation wrote old values back | The windows show the new values. Rows that were not saved there are dropped when the list of animations changes |
| behaves differently | "Convert to Tomb Engine" left out objects without a slot, animated texture sets and notes without a word, and replaced a wad with unsaved changes | It names what will be missing and asks. It also asks about unsaved changes |
| fix | WadTool did not start when the remembered reference project was damaged or in use | It starts and names the file |
| fix | The mesh search selected nothing in a closed branch | It opens the branch |
| looks different | The search of the mesh editor had a button beside it, and the search of the object lists a "Next" button | The buttons are gone. Enter goes to the next match, as before |
| behaves differently | Animation editor: the list was filtered after Enter or a click on the filter button, and the first animation that was left became the current one | It is filtered while you type, and the current animation stays, also when it is hidden. The cross clears the filter |
| behaves differently | Animation editor: undo of a change to an animation that the filter hides did not show it | The filter is cleared and the animation is selected |
| fix | Slot window: a search took the selection away, and it did not come back | The chosen slot is selected again |
| fix | State changes window: after Tab, a number was lost when you clicked another window, picked another animation or closed the window | It is saved when you leave its cell |
| fix | State changes window: OK or Apply without a change left an undo step that did nothing, and the editor asked to save | Nothing changes: no step, no question, and what was undone can still be redone |
| fix | State changes window: undo in the animation editor while a number was still typed there emptied the redo list | The number is dropped, and redo works |
| fix | Closing the commands window of an animation with X dropped the changes without a word | It asks whether to save them |
| fix | Closing the animation editor, also with OK, lost open changes of the commands window. A number typed without Enter was lost there too | OK saves them. X and Cancel ask |
| fix | Skeleton, static object, sprite, mesh and animation editors: a number typed without Enter was lost when you closed the window with X, without a question | It counts, so the question about unsaved changes comes |
| fix | The commands window selected nothing after another animation was picked | It selects the first command |
| fix | Animation editor: Up and Down jumped to the first or last frame while a list had the keyboard | They move through the list |
| fix | Animation editor: after a save, the next numbers typed for the same bone were lost without a question, and undo took back the saved change with them | They are a change of their own: Save is available again, closing asks, and undo goes back to what was saved |
| fix | Animation editor: a number that "Insert (n) frames after current one", "Delete every (n)th frame" or "Resample animation" refused left an undo step that did nothing, and the editor asked to save | Nothing changes: no step, no question, and what was undone can still be redone |
| fix | Animation editor: undo took back the name, state, numbers, collision box and root motion of an animation together, and after another step, such as "Reverse animation", a change of them had no step at all | Each change is a step of its own. What you type in one field before you leave it or press Enter stays one step |
| fix | Animation editor: a rotation or position that was typed for one frame and then for several selected ones changed only the first of them, with the values of the other frame | It changes all of them, and is a step of its own |
| fix | Animation editor: a change of the blend curve could not be undone, and a preset such as "Ease In" was not even saved without another change | A drag, a double click and a preset are one undo step each, and the editor asks to save |
| fix | Animation editor: adding, pasting, splitting, deleting and cutting animations could not be undone, and deleting one dropped all undo steps. After a batch import that added animations, undo was refused | Each of them is one undo step. It brings back the list, the links between the animations and the selection, and the steps before it stay |
| fix | Animation editor: a batch import that imported nothing left an undo step that did nothing, and the editor asked to save | Nothing changes |
| fix | Animated textures window: what you changed there could not be undone, and an earlier undo step of the animated textures was refused after it | It is one undo step after you close the window, also when you opened it from the mesh editor and cancel that |
| new | Sprite sequence editor: no undo. Only Cancel took changes back, and then all of them | Ctrl+Z and Ctrl+Y, and two buttons at the bottom left. Adding, deleting, moving, replacing and aligning sprites are one step each, and so is each alignment field that you type in. The number of steps is the setting of the animation editor |
| fix | Animation editor: a click on the timeline left the keyboard in the number box that was edited last | The timeline takes it, so its keys work at once |
| behaves differently | Animation editor: Shift changed rotations, velocities and the collision box in steps of 10 | Steps of 5, and of 16 for positions, as in the classic version |
| fix | Animation editor: the tooltips of the collision box, transform and blending controls were missing | They are back |
| fix | Skeleton editor: the right-click menu acted on the selected bone, not on the one you clicked | The click selects the bone first |
| fix | Skeleton editor: Ctrl+Up and Ctrl+Down did not move the bone while the tree or a number box had the keyboard | They always do |
| fix | Skeleton editor: the tooltips of the buttons were missing | They are back |
| fix | Mesh editor: after picking a vertex to remap you had to click the number box first | You can type the number at once |
| fix | The round handles of a blend curve were drawn over the border and the controls beside it, for example with "Ease In". In the classic version they were cut off there and nearly gone in a corner | The curve keeps a small distance to the border, so a handle is whole and can be grabbed anywhere, also in a corner |
| new | Skeleton editor: no undo. Only Cancel took changes back, and then all of them | Ctrl+Z and Ctrl+Y, and two buttons at the bottom left. Every change of a bone, its mesh or the skin is one step, and so is a drag or what you type in one field. Undoing a deletion brings the angles in the key frames back |
| fix | Skeleton editor: "Set to all" left out the bones that you had added since you opened the window, and so did "Hide unskinned meshes" | They reach every bone |
| new | Static editor: no undo. Only Cancel took changes back, and then all of them | Ctrl+Z and Ctrl+Y, and two buttons at the bottom left. Every change of the boxes, the transform, the lights, the mesh and the shattering is one step, and so is a drag or what you type in one field |
| fix | Skeleton and static editors: "Edit mesh" that you closed with OK and no change counted as a change, so closing the window asked to save | It counts only when the mesh changed |
| behaves differently | Static editor: vertex colours that "Recalculate normals" changed did not count, so closing the window dropped them without a question | It asks |
| fix | Mesh editor: selecting another mesh dropped the undo steps of the one before | The steps stay. Undo and redo select the mesh that they change |
| fix | Mesh editor: hiding a mesh, and replacing a texture in all meshes, could not be undone | Each is one undo step |
| fix | Mesh editor: when objects share a mesh, undo changed it only in the object that was selected | It changes the mesh in all of them, as the edit did |
| fix | Mesh editor: the backslash key did not rotate the texture on a US keyboard | It does, with Shift it mirrors |
| fix | Shift with an arrow key did not extend the selection in the object lists | It does |
| fix | Shift and a click over a closed group also selected the objects hidden in it, and Delete removed them | Only the rows that you see are selected |
| fix | The question before a deletion did not say how many objects are selected | It names the number |
| fix | Sprite sequence editor: sprites could not be dragged to another place | They can, several at once too |
| fix | Content browser: a search that hid the selected objects took the selection away, and the editor went to the first object of the wads | They stay selected and are shown again after the search |
| fix | Save wrote over a wad that another program, or a second WadTool, had changed on disk since it was opened, without a word | It asks first. No saves nothing, so you can use Save As and keep both |
| fix | Skeleton editor: setting the light type of a bone and then editing its mesh put the old light type back, and the view did not show the light type | Both are kept and shown |
| behaves differently | Skeleton editor, Lara with a skin: "Edit mesh" on a bone that shows a part of the skin opened that part, and OK wrote it into Lara | It opens the mesh of the bone itself, usually the placeholder. The skin stays in the view until the mesh of the bone changes |
| new | Skeleton and mesh editor: after a mesh was replaced or imported, the collision boxes in the animations stayed those of the old mesh, and nothing said so. The game collides with these boxes and puts a pickup down by them | A popup names the object and where to calculate the boxes again: "Calculate" in the "Bounding Box" panel of the animation editor. It comes only for boxes that lay around the old mesh and are now more than 64 units worse, so not for a door or an object without a collision |
| fix | Skeleton editor: after you added, moved or deleted a bone, the skin and other meshes with bone weights followed the wrong bones, because a weight names its bone by the number | Every vertex follows the same bone as before. The vertices of a deleted bone follow its parent, or the new first bone when you delete the root |
| fix | The window that asks for a slot opened without the keyboard in its search box | You can type the search at once |
| fix | When a wad could not be saved, only a popup with a long technical text told it, and it went away by itself | A message box says which file could not be saved and why, and stays until you close it. The technical details are in the log file |
| fix | "Find & replace anim commands" said as many animations as commands, for example "3 replacements in 3 animations" for two animations | Each animation counts once |
| fix | Animation editor, sound preview "Land with material": with exactly two footstep sounds in the reference level WadTool hung for good. The last footstep sound was never played, and a single one neither | The footsteps change between all footstep sounds of the level |
| fix | Mesh editor: painting the shades or the weights of vertices built the whole mesh again for each vertex, which is slow in large meshes | Only the colors change while you paint |
| fix | Animation editor, "Smooth reverse" and "Linear reverse": the change did not fade out over the selected key frames when the selection did not start at the first key frame | It fades from the key frame at the cursor to the last selected one, wherever the selection starts |
| fix | Animation editor: with several key frames selected and the cursor at the first of them, the modes "Smooth", "Linear" and the two symmetric ones did not change the key frame at the cursor, and the bone vanished from the view. With the cursor before the selection the first selected key frame went wrong too | The key frame at the cursor always changes in full, and so do those after it in the modes that do not fade out |
| fix | Skeleton editor, "Replace all bones from file": a bone with several materials, or with triangles and quads, counted as several meshes, so the bones after it got the wrong ones and a message said that there are too many (#824) | Each object of the file is one mesh, whatever its materials and faces |
| fix | A 3D file in which only some of the meshes or materials have colors at their vertices closed the import with an error | It is imported, without the colors |
| fix | A moveable of a Tomb Engine wad that was copied into a wad of TR1 to TR5 kept its number, which belongs to another object there: only Lara and a few others arrived in the right slot (#933) | It goes to the slot that the older game has for it. When there are several, you choose among them, and when there is none, a message names the object and you choose any slot. The copy that lets you choose the slot still offers every slot |
| fix | The footprints of a converted animation (a wad, a project or a single object of TR3 to TR5 that goes to Tomb Engine) were all left feet, because Tomb Engine has an effect of its own for the right foot (#933) | The right foot is converted to flip effect 33. A wad that was converted before gets the right foot when its level is compiled, where the command still has the condition "right foot". An object that is copied from Tomb Engine into an older game gets its feet and its sound numbers back |
| fix | Lara of an older game that was copied into a Tomb Engine wad without the reference Lara kept the sound numbers and the footprints of the old game (#933) | They are converted like those of every other object. Her meshes and animations stay hers |
| fix | A 3D file with a picture larger than 256 pixels, for example 1024 x 256, that was imported as UV-mapped into a wad of TR1 to TR5 gave a warning "has incorrect parent area" for each face when a level was compiled (#794) | The imported faces keep areas of their own, as the compiler treated them before, so the level is the same and the warnings are gone. In a wad that has such a mesh already, import the mesh again |

## TombIDE

| Kind | Before | Now |
| --- | --- | --- |
| fix | A level imported as a copy lost the wads and textures beside the original | The copy uses them where they are. They are not copied |
| fix | Giving a level another game folder lost the files that were stored relative to the old one | They are still found |
| behaves differently | A level saved by a newer Tomb Editor was rewritten, and what TombIDE did not know was dropped | The file is left alone and reported |
| behaves differently | Importing a project with a missing script folder went on | It is refused with the reason |
| fix | The AI agents page of the options could not scroll | It scrolls |
| fix | Two TR2 or TR3 projects that built at the same time could get the script of the other | One build waits for the other. If that takes longer than two seconds, the output says so: close the compiler window of the other project |
| fix | A level that got another file during a build stayed on "Building" | It shows the right state |
| fix | Plugin Manager: a zip file whose plugin library had an unusual name could put its files outside of the folder of the plugin | It is refused with the reason, and nothing is written |
| behaves differently | A damaged level was rewritten without the damaged parts when it was copied or imported | It is reported and left as it is |
| behaves differently | The window of the TR2 and TR3 script compiler closed right after a build, with its messages | It stays open until you press a key. The new script is in the project before that. The option "Keep the compiler window open after the build" turns that off |
| fix | The menu of a level resource did not offer the programs that you added to the sidebar | It does, below "Open With..." |
| fix | A level that TombIDE had added to the scripts of a TRX project kept its title there when you renamed it | It is renamed. Only the title changes, wherever it is on its line |
| fix | A level that was added to a TRX game flow file with Windows line ends got no comment with its name above it, unlike in a file with Unix line ends | It gets the comment |
| new message | When the scripts took only a part of a new level, for example because the strings file had no free place for its name, only the log said so | A message says so after the level is made. So it does when the scripts have no place for the level at all, or when they cannot follow a rename |
| fix | Renaming a Tomb Engine level in the scripts could change the name of an item that has the same name, such as "Torch" | Only the name of the level changes. With two levels of one name, neither changes |
| behaves differently | Script catalog: Up, Down and Enter in the search moved through the list and opened the description | Down goes to the list, where the keys work. Enter only searches at once |
| behaves differently | Enter in the search of the start page opened the selected project | It only searches at once. Down goes to the list, Enter opens there |
| behaves differently | Enter in the search of the options pressed OK | It only searches at once |
| fix | Options: a search lost the page that you were on, and a search without a match showed an empty window | The page is shown again after the search, and a message says that nothing was found |
| fix | List of the logo button: a search lost the selected row, Escape in the empty search box did nothing, and the hint named the wrong key for the projects in the Command Center | The row is selected again, Escape closes the list, and the hint names `project ` |
| fix | Start page: a search selected the first project that it found, so "Open Selected Project" opened another project than the one you had selected | A search selects nothing. While it hides the selected project the button is off. After the search the project is selected again |
| fix | Script catalog and problems: the selected row was lost after a search | It is selected again |
| fix | With two projects open, choosing a layout in the Scripting Studio of one could save its panels over your own layout that was in use in the other | Each project has its own active layout. A project that is opened for the first time still starts in the layout you chose last |
| fix | When an agent had made a file and you undid that, the tab of the file stayed open. What you typed in it had no unsaved mark, could not be saved and was gone when the tab closed, without a question | The tab closes with its file |
| fix | Game page: Undo right after the launcher was renamed could fail, because the page was still reading the launcher for its icon | The rename waits up to one and a half seconds until the launcher is free |

## All tools

| Kind | Before | Now |
| --- | --- | --- |
| looks different | Titles and menu entries in mixed spelling | Many are in sentence case, and "..." marks an entry that opens a window |
| fix | A double-click on the empty part or the scroll bar of some lists chose the selected row (SoundTool, WadTool) | Only a double-click on a row does |
| fix | A number that was typed without Enter went to another object when you then right-clicked a bone, turned the wheel over the timeline, searched the next sound or clicked in another window. Ctrl+S saved without it (WadTool, SoundTool) | It goes to the object that it was typed for, and is saved |
| fix | The texture maps of Tomb Editor and WadTool had no scroll bars | They have, as in the classic tools |
| fix | After Enter in the search of a drop-down list, the list opened again when it was closed | It closes at the first try |
| fix | When Tab went to an entry of an open drop-down list while the mouse rested, Enter could take the entry that was marked before | Tab marks the entry that it goes to, and Enter takes that one |
| looks different | The entry that the arrow keys reached in an open drop-down list was hard to see | It has a background |
| behaves differently | A search for one letter that no entry contains showed every entry | It shows none |
| fix | A search in one texture list of the texture remap window also filtered the other one | Each list searches for itself |
| fix | The arrow keys, Home and End did not go from page to page in the options and the level settings | They do, when the list of the pages has the focus |
| fix | The search of the item lists and the imported geometry list did not look at the names | It does |
| fix | Enter in the search of the function list of a node closed the list | It stays open and shows the matches. Down and Enter take one and close the list |
| fix | Letters typed on a drop-down list of a node added or linked nodes, and Delete deleted the node | These keys belong to the list |
| fix | Moving through a number box with Tab rounded its value to the digits shown | The value stays exact |
| fix | Escape after typing in a number box only took back the number, and a second Escape closed the window | One Escape closes a window that has a Cancel button. Elsewhere Escape takes back the number, as before |
| behaves differently | The next start deleted the log of a crash | The logs of the last three starts are kept. A batch build has a log of its own, `TombEditorBatchLog.txt` |
| looks different | Boxes without a title had a gap in their upper line (static editor of WadTool, main window of SoundTool) | The line is closed |
| new | Setup did not check the Visual C++ runtime | It installs it when it is missing, and Windows asks for administrator rights for that. The portable package does not |
| fix | An update always downloaded the whole program | It downloads the difference to the release before |
| fix | A touchpad changed numbers, drop-down lists and the zoom of the node editor much too fast: every small part of a wheel step counted as a whole one | They change once the parts are a whole step. A mouse wheel works as before |
| fix | A rotation box that passed its end lost the rest of the step: 0 minus 1 gave 360 | It gives 359 |
| fix | SoundTool: after a deletion the first sound of the list was selected | The next one is |
| behaves differently | SoundTool: Enter in the search went to the next sound, with a button for it | The list shows only the matches. Down goes to them. The command "Find next sound" still goes to the next one |
| behaves differently | SoundTool: Delete took every selected sound | Sounds that the search hides stay. SoundTool says so when the selected one is hidden |
| fix | SoundTool: the tooltips of the sound parameters were missing | They are back |
| looks different | The search icon and the cross of a search box were thicker and smaller than the icons of the buttons, and a notice had round outlined signs | They are the same icons as everywhere else |
| fix | The search icon of the box in the title bar or menu bar was cut off when the window was narrow | It is shown whole |
| fix | Import and export of models: when the file with your own presets was damaged or in use, they were gone from the list without a word, and saving a new preset overwrote the file | A message says so. A damaged file is kept under another name (`.corrupt-` and the time), and a file in use stays as it is until it can be read |
| fix | A preset that could not be saved was lost without a word | A message says so |
| fix | A save replaced the old file before the new one was complete, or wrote straight over it. A full disk, a crash or an error at that moment left a broken file or none. This went for levels, wads, compiled levels, sound catalogs, `.anim` files and the lists of the batch build | The old file stays as it is until the new one is written completely. When a save fails, nothing of the new file is left behind. Only a crash can leave a file whose name ends in `.tmp` |
| behaves differently | Saving a level or a wad through a symbolic link replaced the link with a file | The link stays, and the file that it points to is replaced |
| behaves differently | The file of a level or a wad got the access rights of its folder with every save | It keeps its own |
| behaves differently | A sound catalog or an `.anim` file could be saved into a folder where you may change files but not create any. When the file had a second name (a hard link), the other name showed the change too | Saving needs the right to create a file in the folder, as for levels and wads before. The other name keeps the old content |
| new | The About window named ten libraries, some with an old license | A table lists the libraries, copied code, themes and other components of the program, with "Not stated" where no license is known. Parts inside other programs that ship with TombIDE, such as the libraries in an engine, have no row of their own. "Read license" (or Enter, or a double-click) shows the text, and "Open website" goes to the project. The texts are in the new folder `Licenses` beside the programs |
| fix | SoundTool forgot its place when its window was on a monitor left of the main one or above it | The window opens where you left it, and comes back onto the screen when that monitor is gone |
| fix | A setting of SoundTool that could not be written (another program held the file) was lost when the window was closed while it was minimized | It is written again when the window closes, as in WadTool |

## Undocked panels and several monitors

Fixes of Windows run 6: the caption buttons work on a monitor with another scale, a maximized panel remembers its normal size
and place, and a window keeps its size when it opens on a monitor with a higher scale.

## Agents

Without a connected agent nothing here can be noticed.

| Kind | Before | Now |
| --- | --- | --- |
| behaves differently | The status of an agent was in the menu row, which grew | It is at the bottom right of the window of TombIDE, with a small Stop button. The tooltip explains the mode |
| new | TombIDE showed only the agents of the script editor | It shows every connection on every page, each with its own Stop |
| behaves differently | A project could be closed or changed while an agent imported a level or installed a plugin | It is busy until the agent is done: other pages do not open and the project does not close |
| new | An agent knew nothing of your game that is not in its scripts | Notes for agents: the last section on the Game page of TombIDE. They are the file `AGENTS.md` beside the project, so an agent with access to your files can write them for you. An agent reads them with the project |

TombIDE saves the notes while you write. When something else changes the file while you are writing, you are asked which
text stays. TombIDE asks once more before you leave the page or close the project; Cancel, Escape and the X go back to
the notes with both texts as they were. When the notes cannot be saved, the project does not close without asking. The
box has the font of the script editor, with its family and size from the options.

Agents also got a guide on each engine for the scripts ([engine-guides](engine-guides)) and more commands for projects,
levels, builds and scripts. The references are in [agents](agents).

## Different on purpose

These differ from the classic tools and stay that way. A report about one of them is no fault.

- **Diagonal steps, keys on a selection**: a click on a split sector in the 3D view selects one half, and the keys move that
  half ("Clicking a split sector selects the half under the cursor" in the options). Raising several sectors moves the
  diagonal halves that meet them at the same height ("Raise connected diagonal halves with the selection" in the options).
  Both are on at first.
- **Diagonal steps, large steps of a key**: a half that is raised or lowered whole stops where it meets the other half. It
  used to go past it and leave a hole, and the opposite key brought it back; now four clicks down and four up can end higher
  than before. Undo gives the old heights.
- **Undo and the event set editor**: undo and redo are off in the editor while the event set editor is open. Everything that
  you did in it is one undo step after you close it.
- **Panels**: the arrangement of the panels of the older version is not taken over. The first start shows the default
  arrangement, and saved layouts keep their names only.
- **Colors of the interface**: the highlight color and the brightness of the interface are gone from the options. Choose a
  theme instead.
- **Delete in the 2D map** deletes the selected object first when it is in the selected room, and only then the rooms.
- **Keys**: one key runs one command. Caps Lock, Num Lock and Scroll Lock cannot be keys of commands.
- **Search in the menu**: the command palette took its place, with the same keys.
- **Text boxes keep the keyboard** when the mouse moves over the 3D view or the 2D map. Click into the view to use its keys.
- **Alt while texturing**: a click with Alt picks the texture, also with Shift or Ctrl held. Shift or Ctrl alone rotates or
  mirrors.
- **Ctrl+Shift with a click or a drag** in the 3D view adds sectors to the selection or takes them out, so that sectors which
  are not next to each other can be selected. In the classic editor it did the same as Shift: rotate the sectors or the
  texture. Shift alone still does that, and Alt alone still flips the split.
- **Chinese, Japanese and Korean names in the 3D view** are a quarter larger than the letters around them, and at small font sizes
  always bold, because their thin strokes faded into the scene. On a Japanese, Korean or Taiwanese Windows they have the shapes
  of that language. Latin and Cyrillic text is unchanged.
- **Delete and Ctrl+A in the flyby timeline** act on the timeline alone. In the classic editor they also deleted the selected object
  or selected all sectors.
- **Ctrl with the mouse wheel in the node editor** zooms. It scrolled before.
- **F4 in the script editor of TombIDE** goes to the next search result while there are results. Otherwise it still starts the game.
- **Backups of a level that was never saved** are in the data folder of the tools, `TombEditor\Autosave`, and no longer
  beside the program.
- **Enter confirms** the level settings and the trigger window, also from a number field, as in all other windows.
- **UVRotate** of Tomb Engine also takes negative directions.
- **New trigger on a lock**: "Lock" and "Slot ... empty" objects start with the type Key too, alone and in a group.
- **An open drop-down list with a search**: the arrow keys move through it, and only Enter or a click takes an entry.
  Escape or a click elsewhere keeps the entry from before. The first click outside only closes the list, so OK needs a
  second one.
- **Deleting an object** also deletes the triggers that name it as timer or extra. The question before it counts them.
- **Split an animation** (WadTool) also divides the end frame, the speeds, the commands and the state changes, and links of
  other animations follow their frame. Commands without a frame are only in the second half. The first half still leads to
  the animation that followed before.
- **Keys of the script editor**: F9 no longer builds, F7 and Ctrl+Shift+B do. The keys of the bookmarks start with Ctrl+K. The
  preset "Classic TombIDE keys" brings the old ones back.
- **Script editor**: the font, the spacing, the colors and the bookmarks of the older version are not taken over.
- **F3 in TombIDE** finds the next match. The project folder opens with Shift+Alt+R. Both keys can be changed.
- **The list of projects** is in the order of the last opening. Projects cannot be moved up or down.
- **"Remember project"** is now "Open the last project at startup" in the options.

## Known and not fixed

- The panels of the Scripting Studio do not scroll when they are narrow.
- Single wrong light spots beside a portal between two rooms (the idea of PR #1210) are as before.
- Changing the level file inside the level settings (not with "Save as") does not adjust the other paths.
- Everything else that is known: [open-work.md](open-work.md).
