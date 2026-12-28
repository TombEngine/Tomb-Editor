# LevelTimes, how long opening and building a level takes

Opens a level, builds it with the compiler of its engine, and prints for each step the time on the clock, the time of all processors, the memory that was given out, and the
peak memory of the process. It works on Windows and on Linux, with any level.

```text
LevelTimes run <level.prj2> [<output file> [<report file>]]
LevelTimes open <level.prj2> [<report file>]
LevelTimes compare <old program folder> <new program folder> <level.prj2> [<pairs> [<result file>]]
LevelTimes compare-open <old program folder> <new program folder> <level.prj2> [<pairs> [<result file>]]
LevelTimes generate <folder> TRNG|TombEngine large|middle
```

Build it in Release: `dotnet build Tools/LevelTimes -c Release -p:Platform=x64`.

- **run** measures one opening and one build. The level file goes to a temporary file unless a path is given, so the game folder keeps its level.
- **open** measures one opening without a build.
- **compare** measures two builds of this program, each with its own libraries: the program copied from the older commit and the program of this tree. The two run by turns in
  processes of their own, one pair to warm up and then five pairs, and the medians are printed side by side. It also compares the level files byte by byte and the messages of the compilers, and
  ends with 1 when anything differs. Two level files that differ are kept in the folder for temporary files, in `level-times-different-...`, which the last lines name. The step `Build: Sounds` is nearly all conversion of samples. (A TombEngine file holds a number of the computer that is another one in each process; it is left out.)
- **compare-open** compares only the opening. Both programs must know `open`, so neither can be older than that command; `compare` measures the opening too. There is no file to compare then, only the messages of the loader. Most of an opening is work that the program does for the first time, so each
  opening needs a process of its own, as here.
- Both write their result to the console and to a text file: the one that is named, or one beside the level with the name of the level, `level.times.txt` or `level.open-times.txt` (then `level.times-2.txt`
  and so on). The last line on the console names it. No result replaces another file.
- **generate** writes a level from fixed formulas. It has the size of a big custom level, but the mix of work in it is a guess: a number from it has to say "generated level". The large
  level has 155 rooms, 12 textures, 100,000 polygons in 3 wads and 800 samples; the middle one about a third.

A TombEngine build empties the folder `Scripts/Engine/NodeCatalogs` of the game and copies its node scripts there. **run** and **compare** copy the files of that folder aside and put them back at the end,
also after an error, Ctrl+C or a request of the system to end. The copies lie in the folder for temporary files (`%TEMP%` on Windows), in `level-times-scripts-...`, and the name is printed at the start.
When a file cannot be put back, the others still are, and the program names the file and the folder with the copies, which stays.

A program that is ended by force puts nothing back: from the Task Manager, by a loss of power, and often also by closing its window, since Windows gives it only a few seconds. Do not redirect its output with
`>` or `|` in PowerShell either, which then ends it by force at Ctrl+C. The scripts of the last build are in the game folder afterwards, and the files as they were in the folder with the copies. The next **run**
or **compare** with the same game folder says so, names both folders and what to do, and ends before it changes anything.

Besides the node scripts and the result, nothing in the project is written. While one **run** or **compare** works with a game folder, another one with the same folder ends with a message before it changes
anything.

The loader reads the wads, textures, sound catalogs and imported geometry while it reads the rooms, so their work is in the steps of the rooms. What is not read by then is the step `Open: Rest of the files`.
An older program reads one kind after the other and has a step for each, so compare the lines `Open, all`.

The packing of the texture pages in 16 bit runs together with the compression, so both are in one step. The samples of a generated level are in the format of the engine already, so the
conversion of samples, which needs Windows, is not measured with it.

On Linux the pictures need the Unix build of System.Drawing.Common 6.0 beside the program and `libgdiplus`; see [linux-builds.md](../../docs/linux-builds.md).

## Comparing two commits with a real level on Windows

The first commit with this tool, `3c03f909c`, has the compilers and the loader as they were before the work on their speed, so the old program is built from it. The new one is built from the commit that is
measured. Both need Git and the .NET SDK 10.

1. Close Tomb Editor and other large programs, plug a laptop in, and choose the power mode for the best performance. Leave the virus scanner as it is and write down which one it is: it looks at every file that
   is opened, so it is a part of the times.
2. Copy the whole project with its wads, textures, sounds and game folder, and use only the copy. A level can name its game folder with a full path, and then its copy still builds in the real one: open the
   copied level in the Tomb Editor that it was saved with, look at the game folder in the level settings, set it to the copied folder when it lies outside of the copy, save, and close Tomb Editor.
3. In PowerShell, in an empty folder, build both programs and copy them out of the clone:

   ```text
   git clone https://github.com/TombEngine/Tomb-Editor.git clone
   cd clone

   git checkout 3c03f909c
   dotnet build Tools/LevelTimes -c Release -p:Platform=x64
   Copy-Item -Recurse Tools/LevelTimes/bin/x64/Release/net10.0 ../old

   git checkout claude/speed
   dotnet build Tools/LevelTimes -c Release -p:Platform=x64
   Copy-Item -Recurse Tools/LevelTimes/bin/x64/Release/net10.0 ../new

   cd ..
   ```

   `claude/speed` is the branch to measure; the result names its commit.
4. See whether the level builds at all:

   ```text
   dotnet new/LevelTimes.dll run "C:/copy/level.prj2"
   ```

   For a TombEngine level the first line names the folder of the node scripts. It has to lie in the copy. Never start the program in `old` by itself: it does not put the node scripts back. Step 5 does.
5. Compare the two with one pair. One command measures the opening and the building, each step on its own:

   ```text
   dotnet new/LevelTimes.dll compare old new "C:/copy/level.prj2" 1
   ```

   The last number is the number of pairs. Each pair runs both programs once, and one more pair, the warm-up, runs before them. The line `warm-up, old` says how long the old program takes for the level. Below a
   minute, compare again with 5 pairs instead of 1; below ten minutes, again with 3; above that, one pair is enough. Do nothing else on the computer meanwhile, and do not close the window: that can end the program by
   force, see above. Ctrl+C stops it and puts everything back.
6. Do steps 2, 4 and 5 for each level. Send back:
   - the text files `level.times.txt`, `level.times-2.txt` and so on, which lie beside the copied level. Each names the computer, both commits and the level, has the table, and says below it whether the level
     files and messages of all runs were the same;
   - the numbers of rooms, wads and textures of each level, and the name of the virus scanner;
   - only when a text file says `DIFFERENT`: the two level files from the folder that it names in the next line.
