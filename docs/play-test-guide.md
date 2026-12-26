# Playing a level on the side

How to test a level in the real game while the user goes on working. The game runs on a desktop of its own, where it
takes no screen, keyboard or mouse from them, and its sound is muted. The short rules are in `rules.guide` under
"Playing the level"; this guide tells how to do it.

All of this is for a test of your own that the user does not see. A game that you show to the user is started in a
normal window and keeps its sound.

- **Tried** means that more than sixty runs did it with TombEngine 2.0.2 on Windows.
- **Not tried** means that it is only an assumption or was only read in the source of the engine.
- **The scripts at the end** ran as they stand here on Windows 11 with the same engine, also for two games at the same
  time.

## When it is worth it

- **For what no check of the editor can tell**: whether a jump works, a door opens in time, a trap hits, a script
  runs, a flip or a camera does what it should.
- **Not for the shape or the look of a room.** `space.route`, `level.playability`, `seams.list` and `view.look` answer
  that in seconds; one run in the game takes about a minute.
- **Collect several questions** for one run.

## What it needs

- **Windows** with Windows PowerShell 5.1, which every Windows 10 and 11 has. Nothing else needs to be installed.
- **A copy of the game folder.** Play only the copy: then the logs, saves and pictures of the user stay as they are,
  and the changed scripts are only in the copy. The script here deletes the logs of its folder, so it refuses a folder
  without the file `PLAY-TEST-COPY.txt`. Never put that file into the folder of the user.
- **One copy for each game** that runs at the same time, and a `-Desktop` name for each. Four at once ran well
  (tried).
- **Unchanged options.** TombEngine keeps its options in one file in the user profile, for all copies, so change none
  in the game.

## The steps

1. **Prepare the copy.** Compile the level, copy the game folder to a place for tests, and put an empty file
   `PLAY-TEST-COPY.txt` into the copy. After a later change copy only the level file and its script again.
2. **Write the four files** of "The scripts" into one folder outside of the copy.
3. **Add the robot.** Put `robot.lua` at the end of the level script in the copy, and write the test at its end.
4. **Get past the title.** Put the lines of `title.lua` into the title script of the copy, in place of its `OnLoop`
   (tried). Shorter, but not tried: `-Arguments '-level Data\mylevel.ten'` starts a level that the game flow names
   (read in `Specific/EngineMain.cpp`).
5. **Run it.** The first frame of the level came 10 to 13 seconds after the start, so give it time for that:

   ```
   powershell -NoProfile -ExecutionPolicy Bypass -File play-test.ps1 -Folder C:\test\game -Seconds 50
   ```

6. **Read the answer**: why it ended, the sound, the pictures, and all lines of the robot and all errors of the log.

## The robot

The robot is a piece of Lua at the end of the level script. In each frame it presses keys with `TEN.Input.PushKey`.
Lara then moves by the rules of the engine: she stumbles, falls and dies as she does for a player (tried).

- **Steps.** Each one ends with `OK` or `BAD` and has a limit of time. Without a limit, a robot that is stuck waits
  forever.
- **Script errors.** `pcall` around each step writes an error to the log. Without it the script of the level stops.
- **Steering.** Compare the way to the target with her yaw, turn her by 12 degrees at most in a frame, hold forward,
  and walk the last bit. Do not turn her during a jump (tried).
- **Skipping ahead.** `Lara:SetPosition` with `false`, then the room with `Lara:SetRoomNumber`, then a standing
  animation (tried).
- **The room in `put`** is the one that holds the place. With the name of another one she falls through the floor and
  every later step fails (tried). Let a `picture` follow `put`: its line shows the height and the room.
- **Water.** The robot only walks. When Lara starts in water, the test at the end of the file answers
  `BAD did not arrive` (tried): put her on dry ground first, or write steps that swim.
- **Crawlspaces.** Pushed keys do not turn her there (tried).
- **Inventory items.** To see what an item does, call `TEN.Inventory.UseItem` with its slot while she has it. It does
  the same as choosing it (read in `Game/gui.cpp`). In the inventory itself a key that the script pushed counts as
  held, and the item is not used (tried).
- **Letters.** A key that is a letter, pushed with `PushKey`, is not seen by `IsKeyHit` and `IsKeyHeld` (tried). When
  a script waits for letters, let the robot write a line for each and press the real key from outside, as
  `play-test.ps1` does for F12.
- **Saving and loading.** `TEN.Flow.SaveGame(slot)`, then `TEN.Flow.LoadGame(slot)`. Loading starts the script and the
  robot from the first step again, so set a value in `LevelVars` before you save, and ask for it at the start (tried).
- **Death.** After it the game goes back to the title. Put what may kill her last, or into a run of its own.
- **Useful states** of `Lara:GetState()`: 1 runs, 2 stands, 3 jumps forward, 8 is dead, 10 hangs, 30 and 31 shimmy.

## Pictures and the log

- **The log.** `TEN.Util.PrintLog(text, TEN.Util.LogLevel.INFO, true)` writes to the folder `Logs`; `true` lets the
  same line come twice in a row. One line with place, yaw, state, health and room tells more than a picture. Read a
  long log whole by a script, and print only the lines that matter.
- **Pictures** come from F12, the picture key of the engine: it writes a png to `Screenshots`. The robot writes
  `ROBOT PICTURE`, and the script presses the key in the window of the game with `PostMessageW` (tried). The picture
  comes a few frames later, so let her stand still meanwhile.
- **More than a second between two pictures.** The name of a picture is the time in seconds, so one of two in the same
  second is lost (tried).
- **A view from a free place.** Move a camera of the level with `SetPosition` and call `Play` in each frame (tried).
  Give that camera the move timer 1 when it glides; `rules.engine-guide` says why.
- **A dark room.** `TEN.Effects.EmitLight` beside the camera in each frame shows the shape of a model (tried). Judge
  its colors without that light, which washes them out.
- **An even camera.** To see whether a camera moves evenly, write `TEN.View.GetCameraPosition()` in each frame and
  compare the steps.
- **What does not work.** `PrintWindow` gives an empty picture (tried). `SendInput` belongs to the desktop of the
  user, so do not use it (not tried).

## Muting

Windows keeps a session for the sound of each program (`IAudioSessionManager2`), the one that the volume mixer shows.
The script finds the session with the process id of the game and mutes it with `ISimpleAudioVolume.SetMute`. The
volume of the computer, other programs and the settings of the game stay as they are.

- **When.** The session appears when the game first opens the sound, 1.4 to 1.9 seconds after the start (tried), so
  the script looks for it until it is there. When it cannot mute the game, it ends the run, so that the user does not
  hear it.
- **Taking it back.** Windows remembers the mute for the path of the program, also for the next start (tried). So the
  script takes it back at the end, also after an error. When the script itself was killed, run it once more: that run
  takes the mute back.
- **Not in the settings of the game.** An engine whose sound is switched off may play none at all, and then a check of
  a sound or of its trigger means nothing.
- **Whether it played.** The level of a session is measured before the mute, so the answer tells whether the game
  played anything at all. What only an ear can judge goes on a list for the user.

## Closing

- **By process.** The script closes the game by the process that it started, not by a name: the user may have the same
  game open.
- **Also when the script is killed.** The game is in a job of Windows that ends with the script (tried).
- **The desktop** is gone when its last program and its last handle are gone.
- **A game that hangs** is seen with `IsHungAppWindow` from a thread on that desktop, after some seconds.
  `Process.Responding` keeps saying true there (tried).
- **A level that stands still** while the window answers is no hang for Windows: only `-Seconds` ends it.

## Limits

- **Tried with TombEngine 2.0.2 only.** Nothing here was tried with another engine.
- **Other engines on Windows** (not tried): the desktop, the job, the mute and the closing belong to Windows, so they
  should be the same for every engine.
- **TRNG and the original games** (not tried) have no Lua, so all keys would have to come from outside, and an engine
  that reads the keyboard through DirectInput does not see posted messages.
- **TRX** (not tried) has its own picture key and log, but no place for this robot.
- **Folders.** The script looks for the log in `Logs` and for pictures in `Screenshots`, as TombEngine names them, and
  gives up when no log appears in 30 seconds. Another engine needs other places.

## What cost the most time

- **A weak robot proves nothing.** A robot that jumps too early falls short, and the gap looks too wide to jump. One
  that started at the back edge and jumped 0.1 sectors before the front edge got across the same gap. Try several
  take-off points and angles.
- **False alarms.** The robot walks in a straight line, into pillars and holes. It stands a little too far from an
  item and reports that it cannot be taken. Look at a picture and try from several places before you call something a
  fault.
- **A fault after a change can be older than the change.** Play the same steps with the version before it. When that
  one fails in the same way, look at the test first.
- **Old saved games.** After a change of the rooms, the models, the textures or the sounds the game refuses a saved
  game of the level: make a new one for a test of loading.
- **Skipping ahead leaves out triggers.** Spikes that a trigger in the room before switches on look harmless then.
  Start before that trigger.
- **Picture before verdict.** A line of the log says what she did, not why.

## The scripts

Four files for one folder outside of the copy, and the lines for the title script.

**`play-test.ps1`**

```powershell
# Plays a copy of a game on a desktop of its own, mutes only this game and closes it at the end.
param(
    [Parameter(Mandatory = $true)][string]$Folder,
    [string]$Program = 'Bin\x64\TombEngine.exe',
    [string]$Arguments = '',
    [int]$Seconds = 50,
    [string]$Desktop = 'PlayTest'
)

$ErrorActionPreference = 'Stop'

# The logs of the folder are deleted below, so it must be marked as a copy.
if (-not (Test-Path -LiteralPath (Join-Path $Folder 'PLAY-TEST-COPY.txt'))) {
    throw "$Folder is not marked as a copy. Copy the game folder and put an empty file PLAY-TEST-COPY.txt into the copy."
}

$Folder = (Resolve-Path -LiteralPath $Folder).ProviderPath
$logs = Join-Path $Folder 'Logs'
$screenshots = Join-Path $Folder 'Screenshots'

Add-Type -Path (Join-Path $PSScriptRoot 'TestGame.cs')
Add-Type -Path (Join-Path $PSScriptRoot 'TestSound.cs')

if (Test-Path -LiteralPath $logs) {
    Get-ChildItem -LiteralPath $logs -Filter '*.txt' | Remove-Item -Force
}

$started = Get-Date
$end = 'the time is up'
$failed = $false
$muted = $false
$sound = 'never found'
$left = 'nothing to take back'
$loudest = 0.0
$inFront = 0
$read = 0

try {
    [TestGame]::Start((Join-Path $Folder $Program), $Arguments, $Folder, $Desktop)

    while ($true) {
        Start-Sleep -Milliseconds 40
        $passed = ((Get-Date) - $started).TotalSeconds

        if ($passed -gt $Seconds) { break }
        if ([TestGame]::HasEnded()) { $end = "the game ended by itself, code $([TestGame]::ExitCode())"; break }
        if ([TestGame]::Hangs()) { $end = 'the game hangs'; break }
        if ([TestGame]::IsInFront()) { $inFront++ }

        # The game opens its sound some time after the start, so look until it is there.
        if ($muted) {
            $loudest = [Math]::Max($loudest, [double][TestSound]::Level())
        }
        elseif ([TestSound]::Find([TestGame]::Id) -gt 0) {
            [TestSound]::Mute($true)
            $muted = $true
            $sound = [TestSound]::State()
        }

        $log = Get-ChildItem -LiteralPath $logs -Filter '*.txt' -ErrorAction SilentlyContinue | Select-Object -First 1

        if (-not $log) {
            if ($passed -gt 30) { $end = 'the game wrote no log in 30 seconds'; break }
            continue
        }

        # The game holds the log open, so open it with leave for the game to write.
        $reader = New-Object IO.StreamReader ([IO.File]::Open($log.FullName, 'Open', 'Read', 'ReadWrite'))
        try { $lines = $reader.ReadToEnd() -split "`n" } finally { $reader.Dispose() }

        $over = $false

        # The last piece has no line end yet, so it waits for the next turn.
        for (; $read -lt $lines.Count - 1; $read++) {
            if ($lines[$read] -match 'ROBOT PICTURE') { [void][TestGame]::PressKey(0x7B, 0x58, 150) } # F12
            if ($lines[$read] -match 'ROBOT END') { $over = $true }
        }

        if ($over) { $end = 'the robot is done'; break }
    }
}
catch {
    # Kept for the end, so that nothing below can hide it.
    $failed = $true
    $end = "error: $($_.Exception.Message) $($_.InvocationInfo.PositionMessage)"
}
finally {
    # Each step stands alone: when one fails, the next one still runs.
    try {
        # An earlier run that was killed can have left the mute behind, so look for the sound here too.
        if ($muted -or [TestSound]::Find([TestGame]::Id) -gt 0) {
            [TestSound]::Mute($false)
            $left = [TestSound]::State()
        }
    }
    catch {
        $failed = $true
        $left = "NOT TAKEN BACK: $($_.Exception.Message)"
    }

    try { [TestGame]::Close() }
    catch {
        $failed = $true
        Write-Warning "The game was not closed: $($_.Exception.Message)"
    }
}

"Ended: $end"
"Sound: $sound; loudest level $([Math]::Round($loudest, 2)); mute at the end: $left"
"In front of the user: $inFront times"

Get-ChildItem -LiteralPath $screenshots -ErrorAction SilentlyContinue |
    Where-Object { $_.LastWriteTime -ge $started } |
    ForEach-Object { "Picture: $($_.FullName)" }

Get-ChildItem -LiteralPath $logs -Filter '*.txt' -ErrorAction SilentlyContinue |
    Get-Content |
    Where-Object { $_ -match 'ROBOT|\[error\]' }

if ($failed) { exit 1 }
```

**`TestGame.cs`**

```csharp
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Runs one game on a desktop of its own and presses keys in its window.
public static class TestGame
{
    private const uint GenericAll = 0x10000000;
    private const uint SuspendedWithoutConsole = 0x08000004;
    private const uint KillWhenJobCloses = 0x2000;
    private const int ExtendedLimits = 9;
    private const uint StillActive = 259;
    private const uint KeyDown = 0x100;
    private const uint KeyUp = 0x101;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public string Reserved, Desktop, Title;
        public int X, Y, Width, Height, CharsX, CharsY, Fill, Flags;
        public short Show, ReservedSize;
        public IntPtr ReservedData, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public IntPtr Process, Thread;
        public int ProcessId, ThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobLimits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public UIntPtr MinimumMemory, MaximumMemory;
        public uint ProcessCount;
        public UIntPtr Affinity;
        public uint Priority, Scheduling;
        public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes;
        public UIntPtr ProcessMemory, JobMemory, ProcessPeak, JobPeak;
    }

    private delegate bool WindowVisitor(IntPtr window, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")] private static extern bool EnumDesktopWindows(IntPtr desktop, WindowVisitor visitor, IntPtr data);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr window, uint message, IntPtr key, IntPtr details);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessW(string program, StringBuilder command, IntPtr processSecurity, IntPtr threadSecurity, bool inherit,
        uint flags, IntPtr environment, string folder, ref StartupInfo startup, out ProcessInfo process);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32.dll")] private static extern bool TerminateProcess(IntPtr process, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObjectW(IntPtr security, string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimits limits, int size);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    private static IntPtr s_desktop, s_job, s_process;

    // 0 while no game runs.
    public static int Id { get; private set; }

    public static void Start(string program, string arguments, string folder, string desktop)
    {
        s_desktop = CreateDesktopW(desktop, IntPtr.Zero, IntPtr.Zero, 0, GenericAll, IntPtr.Zero);
        Check(s_desktop != IntPtr.Zero, "make the desktop");

        // The job closes the game when this script ends, also when somebody kills the script.
        s_job = CreateJobObjectW(IntPtr.Zero, null);
        Check(s_job != IntPtr.Zero, "make the job");

        JobLimits limits = new JobLimits();
        limits.Flags = KillWhenJobCloses;
        Check(SetInformationJobObject(s_job, ExtendedLimits, ref limits, Marshal.SizeOf(typeof(JobLimits))), "set up the job");

        StartupInfo startup = new StartupInfo();
        startup.Size = Marshal.SizeOf(typeof(StartupInfo));
        startup.Desktop = "WinSta0\\" + desktop;

        ProcessInfo process;
        StringBuilder command = new StringBuilder("\"" + program + "\" " + arguments);
        Check(CreateProcessW(program, command, IntPtr.Zero, IntPtr.Zero, false, SuspendedWithoutConsole, IntPtr.Zero, folder, ref startup, out process),
            "start " + program);

        s_process = process.Process;
        Id = process.ProcessId;

        try
        {
            // The game does not run yet, so nothing of it can escape the job.
            Check(AssignProcessToJobObject(s_job, s_process), "put the game into the job");
            Check(ResumeThread(process.Thread) != uint.MaxValue, "let the game run");
        }
        catch
        {
            TerminateProcess(s_process, 1);
            throw;
        }
        finally
        {
            CloseHandle(process.Thread);
        }
    }

    public static bool HasEnded()
    {
        return ExitCode() != StillActive;
    }

    public static uint ExitCode()
    {
        uint code;
        Check(GetExitCodeProcess(s_process, out code), "ask for the state of the game");
        return code;
    }

    public static bool Hangs()
    {
        bool hangs = false;
        OnDesktop(delegate(IntPtr window) { hangs = IsHungAppWindow(window); });
        return hangs;
    }

    // Presses a key by its virtual key code and its scan code. Answers false when the game has no window yet.
    public static bool PressKey(int key, int scanCode, int milliseconds)
    {
        bool pressed = false;

        OnDesktop(delegate(IntPtr window)
        {
            pressed = PostMessageW(window, KeyDown, (IntPtr)key, (IntPtr)(1 | (scanCode << 16)));
            Thread.Sleep(milliseconds);
            PostMessageW(window, KeyUp, (IntPtr)key, (IntPtr)(unchecked((int)0xC0000001) | (scanCode << 16)));
        });

        return pressed;
    }

    // Whether a window of the game stands in front of the user, which must never happen.
    public static bool IsInFront()
    {
        uint process;
        GetWindowThreadProcessId(GetForegroundWindow(), out process);
        return Id != 0 && process == (uint)Id;
    }

    // Ends the game and closes its desktop. May be called after a start that failed.
    public static void Close()
    {
        bool closed = true;

        if (s_process != IntPtr.Zero)
        {
            TerminateProcess(s_process, 1);
            closed = WaitForSingleObject(s_process, 5000) == 0;
            CloseHandle(s_process);
            s_process = IntPtr.Zero;
        }

        if (s_job != IntPtr.Zero)
        {
            CloseHandle(s_job);
            s_job = IntPtr.Zero;
        }

        if (s_desktop != IntPtr.Zero)
        {
            CloseDesktop(s_desktop);
            s_desktop = IntPtr.Zero;
        }

        if (!closed)
            throw new TimeoutException("The game with the id " + Id + " did not end in 5 seconds.");

        Id = 0;
    }

    // Window calls must come from a thread that stands on the desktop of the window. The thread of the script cannot move there.
    private static void OnDesktop(Action<IntPtr> action)
    {
        Exception error = null;

        Thread thread = new Thread(delegate()
        {
            try
            {
                Check(SetThreadDesktop(s_desktop), "go to the desktop");
                IntPtr window = FindWindow();

                if (window != IntPtr.Zero)
                    action(window);
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });

        thread.Start();
        thread.Join();

        if (error != null)
            throw new InvalidOperationException(error.Message, error);
    }

    // The widest visible window of the game.
    private static IntPtr FindWindow()
    {
        IntPtr widest = IntPtr.Zero;
        int width = 0;

        EnumDesktopWindows(s_desktop, delegate(IntPtr window, IntPtr data)
        {
            uint process;
            Rect rect;
            GetWindowThreadProcessId(window, out process);

            if (process == (uint)Id && IsWindowVisible(window) && GetClientRect(window, out rect) && rect.Right > width)
            {
                width = rect.Right;
                widest = window;
            }

            return true;
        }, IntPtr.Zero);

        return widest;
    }

    private static void Check(bool worked, string what)
    {
        if (!worked)
        {
            int error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException("Could not " + what + ": " + new Win32Exception(error).Message + " (" + error + ")");
        }
    }
}
```

**`TestSound.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Mutes one program as the volume mixer of Windows does. All other sound stays as it is.
public static class TestSound
{
    private const int Output = 0;
    private const int Active = 1;
    private const int AllContexts = 23;

    // The methods that are not used here only hold their place in the interface.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int states, out IDevices devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        [PreserveSig] int Activate(ref Guid id, int contexts, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionManager
    {
        void Unused1();
        void Unused2();
        [PreserveSig] int GetSessionEnumerator(out ISessions sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessions
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionControl
    {
        void Unused1();
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        void Unused6();
        void Unused7();
        void Unused8();
        void Unused9();
        void Unused10();
        void Unused11();
        [PreserveSig] int GetProcessId(out uint process);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionVolume
    {
        void Unused1();
        void Unused2();
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid sender);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionMeter
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }

    // Kept, because the mute can be taken back through them even after the game is gone.
    private static readonly List<object> s_sessions = new List<object>();

    // Looks for the sound of a program on all outputs and answers how many sessions of it are known.
    public static int Find(int processId)
    {
        // The sounds of Windows itself have the id 0.
        if (processId == 0)
            return 0;

        IDevices devices;
        Marshal.ThrowExceptionForHR(((IDeviceEnumerator)new DeviceEnumerator()).EnumAudioEndpoints(Output, Active, out devices));

        List<object> found = new List<object>();
        uint deviceCount;
        Marshal.ThrowExceptionForHR(devices.GetCount(out deviceCount));

        for (uint i = 0; i < deviceCount; i++)
        {
            IDevice device;
            object manager;
            ISessions sessions;
            int sessionCount;
            Guid id = typeof(ISessionManager).GUID;

            // An output can vanish while this runs, so one that does not answer is left out.
            if (devices.Item(i, out device) != 0 || device.Activate(ref id, AllContexts, IntPtr.Zero, out manager) != 0)
                continue;

            if (((ISessionManager)manager).GetSessionEnumerator(out sessions) != 0 || sessions.GetCount(out sessionCount) != 0)
                continue;

            for (int k = 0; k < sessionCount; k++)
            {
                object session;
                uint owner;

                if (sessions.GetSession(k, out session) == 0 && ((ISessionControl)session).GetProcessId(out owner) >= 0 && owner == (uint)processId)
                    found.Add(session);
            }
        }

        if (found.Count > 0)
        {
            s_sessions.Clear();
            s_sessions.AddRange(found);
        }

        return s_sessions.Count;
    }

    public static void Mute(bool muted)
    {
        int firstError = 0;

        foreach (object session in s_sessions)
        {
            Guid sender = Guid.Empty;
            int result = ((ISessionVolume)session).SetMute(muted, ref sender);

            if (firstError == 0)
                firstError = result;
        }

        // Only now, so that one session that fails does not keep the others from changing.
        if (firstError < 0)
            Marshal.ThrowExceptionForHR(firstError);
    }

    public static string State()
    {
        List<string> states = new List<string>();

        foreach (object session in s_sessions)
        {
            bool muted;
            int result = ((ISessionVolume)session).GetMute(out muted);
            states.Add(result < 0 ? "unknown" : muted ? "muted" : "open");
        }

        return string.Join(", ", states.ToArray());
    }

    // What the game plays, from 0 to 1. Windows measures it before the mute.
    public static float Level()
    {
        float loudest = 0;

        foreach (object session in s_sessions)
        {
            float peak;

            if (((ISessionMeter)session).GetPeakValue(out peak) >= 0 && peak > loudest)
                loudest = peak;
        }

        return loudest;
    }
}
```

**`robot.lua`**

```lua
-- For the end of the level script of the test copy: presses keys as a player does and writes down what happens.
local Keys = TEN.Input.ActionID
local STANDS = 2
local STAND_ANIMATION = 103
local steps, current, frames = {}, 1, 0

local function say(text)
	TEN.Util.PrintLog("ROBOT " .. text, TEN.Util.LogLevel.INFO, true)
end

local function where()
	local place = Lara:GetPosition()

	return string.format("x %.0f y %.0f z %.0f yaw %.0f state %d health %d room %s", place.x, place.y, place.z,
		Lara:GetRotation().y, Lara:GetState(), Lara:GetHP(), Lara:GetRoom():GetName())
end

-- A step runs once in each frame until it answers true.
local function step(action)
	steps[#steps + 1] = action
end

local function wait(count)
	step(function() return frames > count end)
end

-- Stands still for a while, because the picture is taken some frames after the line.
local function picture(name)
	step(function()
		if frames == 1 then say("PICTURE " .. name .. " " .. where()) end
		return frames > 40
	end)
end

-- Puts Lara somewhere at once. Triggers on the way there do not go off.
local function put(room, x, y, z, yaw)
	step(function()
		Lara:SetPosition(TEN.Vec3(x, y, z), false)
		Lara:SetRoomNumber(TEN.Objects.GetRoomByName(room):GetRoomNumber())
		Lara:SetRotation(TEN.Rotation(0, yaw, 0))
		Lara:SetAnim(STAND_ANIMATION)
		return true
	end)
end

-- Runs in a straight line to a place on the same floor and walks the last bit.
local function go(x, z)
	step(function()
		local place, yaw = Lara:GetPosition(), Lara:GetRotation().y
		local dx, dz = x - place.x, z - place.z
		local distance = math.sqrt(dx * dx + dz * dz)

		if distance < 150 and Lara:GetState() == STANDS then
			say("OK arrived " .. where())
			return true
		end

		if frames > 300 then
			say("BAD did not arrive " .. where())
			return true
		end

		if distance < 150 then return false end

		local turn = (math.deg(math.atan(dx, dz)) - yaw + 540) % 360 - 180
		Lara:SetRotation(TEN.Rotation(0, yaw + math.max(-12, math.min(12, turn)), 0))

		if math.abs(turn) < 20 then
			TEN.Input.PushKey(Keys.FORWARD)
			if distance < 700 then TEN.Input.PushKey(Keys.WALK) end
		end

		return false
	end)
end

LevelFuncs.PlayTestRobot = function()
	if not steps[current] then return end

	frames = frames + 1

	-- A script error ends the step and stands in the log; without pcall it would stop the script of the level.
	local worked, done = pcall(steps[current])

	if not worked then say("BAD script error " .. tostring(done)) end
	if done or not worked then current, frames = current + 1, 0 end

	-- After her death the game goes back to the title, so nothing that follows would mean anything.
	if Lara:GetHP() <= 0 then
		say("BAD Lara died " .. where())
		steps = {}
	end

	if not steps[current] then say("END " .. where()) end
end

TEN.Logic.AddCallback(TEN.Logic.CallbackPoint.PRE_LOOP, LevelFuncs.PlayTestRobot)

-- The test itself: one sector ahead of the place where she starts.
wait(60)
picture("start")
step(function()
	local place, yaw = Lara:GetPosition(), math.rad(Lara:GetRotation().y)

	go(place.x + math.sin(yaw) * 1024, place.z + math.cos(yaw) * 1024)
	picture("one sector further")
	return true
end)
```

**`title.lua`**

```lua
-- For the title script of the test copy: starts the level by itself.
local frames = 0

LevelFuncs.OnLoop = function()
	frames = frames + 1

	if frames > 40 and frames % 20 == 0 then
		TEN.Input.PushKey(TEN.Input.ActionID.SELECT)
		TEN.Input.PushKey(TEN.Input.ActionID.ACTION)
	end
end
```
