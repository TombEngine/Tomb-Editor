# LevelTimes, how long opening and building a level takes

Opens a level, builds it with the compiler of its engine, and prints for each step the time on the clock, the time of all processors, the memory that was given out, and the
peak memory of the process. It works on Windows and on Linux, with any level.

```text
LevelTimes run <level.prj2> [<output file> [<report file>]]
LevelTimes open <level.prj2> [<report file>]
LevelTimes compare <old program folder> <new program folder> <level.prj2> [<pairs>]
LevelTimes compare-open <old program folder> <new program folder> <level.prj2> [<pairs>]
LevelTimes generate <folder> TRNG|TombEngine large|middle
```

Build it in Release: `dotnet build Tools/LevelTimes -c Release -p:Platform=x64`.

- **run** measures one opening and one build. The level file goes to a temporary file unless a path is given, so the game folder keeps its level. A TombEngine build still copies the node
  scripts into the script folder of the level.
- **open** measures one opening without a build.
- **compare** measures two builds of this program, each with its own libraries: the program copied from the older commit and the program of this tree. The two run by turns in
  processes of their own, one pair to warm up and then five pairs, and the medians are printed side by side. It also compares the level files byte by byte and the messages of the compilers, and
  ends with 1 when anything differs. (A TombEngine file holds a number of the computer that is another one in each process; it is left out.)
- **compare-open** compares only the opening. There is no file to compare then, only the messages of the loader. Most of an opening is work that the program does for the first time, so each
  opening needs a process of its own, as here.
- **generate** writes a level from fixed formulas. It has the size of a big custom level, but the mix of work in it is a guess: a number from it has to say "generated level". The large
  level has 155 rooms, 12 textures, 100,000 polygons in 3 wads and 800 samples; the middle one about a third.

The packing of the texture pages in 16 bit runs together with the compression, so both are in one step. The samples of a generated level are in the format of the engine already, so the
conversion of samples, which needs Windows, is not measured with it.

On Linux the pictures need the Unix build of System.Drawing.Common 6.0 beside the program and `libgdiplus`; see [linux-builds.md](../../docs/linux-builds.md).
