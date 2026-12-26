# Fourth feedback of an agent that builds levels

- Tomb Editor and WadTool: commit `a300a5dff25606c07e1ff2f026b31e2f0dc0c405`, Release x64.
- Target engine: Tomb Engine 2.0.2.
- Date: 2026-12-26. The work goes on; more entries will follow.

The work: a finished level is changed in small groups of rooms, without building it again. Only what the third
feedback does not have yet is written here.

How to read the entries:

- **FAULT**: the tool did something wrong. **GUIDE**: a hint is missing, wrong or misleading. **WISH**: it works,
  but could be better. **OK**: tried on purpose, and right. **ENGINE**: about Tomb Engine, not about the editor.
- *Editor*: seen in the editor. *Game*: seen in the running game. *Read*: read in the public source of the engine.
  *Suspected*: not proved.

## The entries that matter most

1. `space.jump` promises a grab at an edge that has no wall below it (1.1).
2. A diagonal wall that becomes floor keeps half of its ceiling (1.2).
3. The answers of `sectors.get` leave out the turns of a texture, so a tile cannot be read and put back (2.1).
4. `objects.move` takes a distance, and says nothing when an object leaves its room (3.1).
5. A camera with a move timer of 0 stutters when a script moves it (4.1).

## 1. Shape and jumps

### 1.1 FAULT: `space.jump` promises a grab at the top of a slope

- Wanted: a pit that Lara can cross only along a crack in the wall. A steep slope before the far ledge sends
  everybody who jumps into the pit.
- Command: `space.jump` from the last pillar to the far ledge. Between them lie two sectors of pit and one steep
  slope whose top is as high as the ledge.
- Expected: out of reach. The guide says that she grabs only an edge with a wall below it.
- Got: `outcome: needsGrab`, `obstacle: none`, `gap: 3`. The same at a second place. Asked for the slope itself, the
  answer is `lands`, without a word that she slides off. *Editor.*
- In the game: 12 running jumps from 3 places. The best ones reach the slope, and she slides back each time. *Game.*
- Wanted besides: a way to ask whether an obstacle can be skipped, for example `level.playability` with one way
  taken out. My first shape could be jumped over. The person who plays the level noticed it before I did.

### 1.2 FAULT: a diagonal wall that becomes floor keeps half of its ceiling

- Command: `sectors.set-kind` with `floor` on a sector with a diagonal wall, then new heights.
- Expected: a plain sector. Got: the floor is plain, the ceiling still has a diagonal half (`stepHalf`).
- `geometry.join-halves` answers that there are no detached halves, `geometry.reset` leaves it, `geometry.raise`
  refuses its corner. Only `sectors.set-kind` with `ceiling` removes it. *Editor.*

### 1.3 WISH: moving a doorway, and setting a sector as it was read

- Wanted: a doorway one sector further along the wall, with its frame and its tiles.
- Needed: `objects.delete` on both portals, `sectors.set-kind`, about 290 `geometry.raise` calls with one corner
  each, `geometry.add-portal`, `textures.apply-faces`.
- Wish: "move this strip of sectors by one", or a command that takes corner heights and splits just as `sectors.get`
  answers them. Now each height must first become a distance and the name of a corner. *Editor.*
- GUIDE: `rooms.build` says that it cannot spell uneven sectors. A pointer to `geometry.raise` with `arrow` would
  help.

### 1.4 WISH: no command takes away one split that nothing needs

- I found none in the list of commands. `geometry.reset` sets back the whole sector. *Editor.*

### 1.5 OK: `seams.list` after each change of a shape

- Room, face, corner and height in the answer were enough to close every crack without a needless split. Where a
  slope meets the wall of a pit, it named the one missing split at once. *Editor.*

## 2. Textures

### 2.1 FAULT: `sectors.get` does not answer quarter turns and mirroring

- Command: `textures.apply-faces` with `quarterTurns: 1, mirror: true`, then `sectors.get` with `faces: true`.
- Expected: both values. Got: texture, area, blend mode and double-sided only. So a turned tile cannot be read,
  compared or put back. Only `textures.copy-room` keeps it. *Editor.*

### 2.2 FAULT: a square floor lists a second triangle that is not there

- `sectors.get` with faces names `floor_Triangle2` with `drawn: true` and `texture: 0` on every flat floor. A script
  that looks for bare faces finds hundreds. `textures.check` calls such a half "turned", too. *Editor.*

### 2.3 FAULT: a floor of two triangles that becomes flat again has a smeared tile

- After `geometry.raise` has made the floor flat, the tile keeps three corners. The answer does not say so.
  `textures.check` finds it (stretched, ratio 1000). Cure: the same tile on `floor` and `floor_Triangle2` again.
  *Editor.*

### 2.4 WISH: `textures.check` is too loud for rough walls and slopes

- 122 findings in four rooms, nearly all "turned" or "misaligned", where a painted frieze or a block meets plain
  stone. None that I looked at was a fault. `kinds: ["stretched"]` was the useful question. *Editor.*
- "Stretched" names every steep floor (ratio 1.6 to 1.9) and thin slanted strips (ratio 3) that look right. Their
  tile cannot be better, so the answer could keep them apart. *Editor.*

## 3. Objects, triggers, checks

### 3.1 GUIDE: `objects.move` takes a distance

- `x`, `y`, `z` are a distance; in `view.look` and `objects.add` they are places. I passed places. Six objects
  landed far outside of their rooms, and the answer had no warning. Wish: a title like "move by", or a value `to`,
  or a warning when an object leaves its room. *Editor.*

### 3.2 WISH: a pickup on a plinth (OCB 68) stands right in the editor and floats in the game

- The engine lifts the item by the lower edge of its bounds. The editor could show the place that the game will use,
  or a check could name it. *Editor and game.*

### 3.3 WISH: a lever with a timer can lock Lara out

- A `LEVER_SWITCH` with a timer opens a door for a while. The door shuts, the lever stays down and cannot be pulled
  again. `level.playability` could name it, and the guide could say so. *Game.*

### 3.4 WISH: `level.check` for one room does not know the ways of `level.playability`

- It says that Lara cannot get into rooms behind a monkey swing or a flip map, and it takes neither `links` nor
  `flipMaps`. *Editor.*
- `level.playability` says `finishable: true` without `flipMaps`, although a needed item is out of reach, because a
  script may open the last door. The answer has both facts, but the first one is easy to misread. *Editor.*

### 3.5 FAULT: a low way under water counts as closed

- The opening is 320 units high, `swimHeight` is 400. In the game Lara swims through it. *Editor and game.*

### 3.6 Small things

- `textures.check` takes `rooms`, `seams.list` and `level.check` take `room`. *Editor.*
- After one `triggers.edit` all other triggers of the room must be listed again. The message is clear, but six
  triggers need six lists. *Editor.*
- WadTool after a restart: "No WadTool is selected; running now: 1". With one running it could choose it itself.
  *Editor.*
- `view.look` with light draws static meshes nearly black where the game shows them grey with detail. *Editor and
  game.*
- OK: `objects.delete` on a moveable takes its triggers along and says how many. *Editor.*
- OK: `sprite.add` from a png and `wad.save` in WadTool; Tomb Editor took the changed wad with the next compile.
  *Editor.*

## 4. Tomb Engine

### 4.1 GUIDE: a camera with a move timer of 0 stutters when a script moves it

- `Camera:SetPosition` and `Camera:Play` in each frame. With move timer 0 the engine turns the smoothing between
  frames off (`RefreshFixedCamera`), so on a screen with 60 or more pictures a second it stutters hard. With 1 it
  glides. Neither the camera window nor the guide says so. *Game, cause read.*

### 4.2 ENGINE: smaller facts that a guide on scripts could have

- `EmitFire` has no colour. Grey sprites of my own and `EmitParticle` with colours did it. *Read, game.*
- `Inventory.SetUsedItem` does not call `LevelFuncs.OnUseItem`; choosing the item in the inventory does. *Game.*
- `Static:GetScale` answers a `Vec3`. A script that takes it for a number stops the whole loop of the level. *Game.*
- `TEETH_SPIKES` are neither seen nor dangerous until a trigger has switched them on. A test that puts Lara right
  into the room misses that trigger, and the pit seems harmless. *Game.*

## Playing the level on the side

The game runs on a Windows desktop of its own. The person keeps screen, keyboard and mouse, and hears nothing of it.
Used for more than 60 test runs in this work, up to four at the same time. **Tried** means that I did it;
**assumed** means that I did not.

Rules for the agent:

- Say in one sentence that you test on the side, then carry on. When the person wants to see the game, close it and
  start it in a normal window, or show pictures.
- Mute only the process of the game, never the main volume, another program or the settings of the game.
- Take the mute back and close every game you started, also after an error.
- What must be judged by ear goes on a list for the person.
- Play a copy of the game folder. The logs, saves and pictures of the person stay as they are, and a changed script
  is only in the copy. (Tried. The settings are not in that folder: Tomb Engine 2.0.2 reads and writes one
  `ten.conf` in the user profile for all copies, so do not change options in the game.)

### 1. The desktop and the start of the game (tried)

- `CreateDesktopW` makes the desktop, `CreateProcessW` starts the game with `lpDesktop = "WinSta0\<name>"`. Nothing
  switches to it, so the person never sees it. Each game that runs at the same time gets its own name.
- The game starts suspended, joins a job object with `KILL_ON_JOB_CLOSE`, and only then runs. So Windows closes the
  game when the script ends, even when somebody kills the script. (Tried: script killed, game gone.)
- In all runs the script checked whether a window of the game was in front of the person. It never was.
- Four copies at the same time ran well on this computer. From the start to the first frame of the level: 10 to 13
  seconds.
- To get past the title menu, the title script of the copy pushes `SELECT` and `ACTION` every 20 frames. (Tried.)

### 2. Keys, steering, pictures

- **Inside the game (tried, the main way):** a small robot at the end of the level script of the copy. In each frame
  it calls `TEN.Input.PushKey(TEN.Input.ActionID.FORWARD)` and the like. Lara then moves by the rules of the engine:
  she stumbles, falls and dies as she does for a player.
- **Steering (tried):** each frame, compare the way to the target with her yaw, turn her by 12 degrees at most with
  `Lara:SetRotation`, and hold forward. Walk for the last bit. During a jump I keep her yaw as it is.
- **Skipping ahead (tried):** `Lara:SetPosition` and `Lara:SetRoomNumber`, then `Lara:SetAnim(103)`. I always set
  the room number too. Assumed: without it the game takes her for being in the old room.
- **From outside (tried):** `PostMessageW` with `WM_KEYDOWN` and `WM_KEYUP` to the window of the game, from a thread
  that has called `SetThreadDesktop`. It works for F12, the arrow keys and Enter in the inventory. The scan code
  must be in `lParam`.
- `SendInput` was not tried. Assumed: it reaches the desktop of the person, not the hidden one, so do not use it.
- **Pictures (tried):** F12, the picture key of the engine. It writes a png to `Screenshots`. The robot writes `BOT
  PICTURE` to the log, the script reads it and presses F12. For a view from a free place, the robot moves a camera
  of the level with `SetPosition` and calls `Play` each frame.
- **Does not work (tried):** `PrintWindow` with the flags 0, 1, 2 and 3 gives an empty picture of the right size.

### 3. Where Lara is and what happened (tried)

- `TEN.Util.PrintLog(text, TEN.Util.LogLevel.INFO, true)` writes to `Logs`. The last `true` allows many lines in a
  row, says the script reference. I never left it out.
- One line per event with place, height, yaw, state, animation, health and room tells more than a picture. Useful
  states: 2 stands, 1 runs, 3 jumps forward, 10 hangs, 30 and 31 shimmy, 8 is dead.
- Each step ends with `OK` or `BAD` and a time limit. Without the limit a robot that is stuck waits for ever.
- `pcall` around each step writes script errors to the log instead of stopping the loop of the level.
- Lines with `[error]` belong to the result as well.
- To check an even camera, write `TEN.View.GetCameraPosition()` in each frame and compare the steps.

### 4. Muting (tried)

- Each active output has a list of audio sessions (`IAudioSessionManager2`). The one with the process id of the game
  gets `ISimpleAudioVolume.SetMute`.
- It works: the session of the game showed a level of 0.375 while the default output showed 0. The level of a
  session is measured before the mute, so a script can still see whether the game plays something.
- The session appears 1.4 to 1.9 seconds after the start, so look for it all the time. In the one run in which I
  measured it, the output showed 0 until then.
- Windows remembers the mute, for each path of a program. Tried: game killed without unmuting, and the next start
  was muted from the beginning.
- Keep the session object. `SetMute(false)` works on it even after the game has crashed or was killed, and the next
  start is then open again. (Tried both ways.)
- If the script itself is killed, the mute stays. The next run of the script takes it back at its end. (Tried.) So
  after a killed script run it once more.

### 5. Closing (tried)

- In `finally`: mute off, `Stop-Process` by the id that the script got at the start, wait, `CloseDesktop`. The
  desktop is gone as soon as its last program and its last handle are gone.
- Crash: `HasExited` with the exit code. The log has the rest.
- Hang: `IsHungAppWindow` from a thread on that desktop. It says yes after some seconds. `Process.Responding` keeps
  saying true there, so do not use it. (Tried with a frozen process.) A frozen game can be stopped like any other.
- A level that stands still while the window still answers is not a hang for Windows. Only the time limit helps.

### 6. Engines

- Tried with Tomb Engine 2.0.2 only.
- Assumed for all others: desktop, job, mute and closing stay the same, because they belong to Windows.
- Assumed for TRNG and the original engines: no Lua, so all keys must come from outside. They may read the keyboard
  with DirectInput, which posted messages do not reach. A plugin or a script of the engine would have to press the
  keys.
- Assumed for TRX: it has its own picture key and log, but no such robot. Its keys may come from posted messages.
- Try F12 or the key of that engine first, and whether `PrintWindow` gives more than an empty picture.

### 7. What did not work, what is unreliable, what cost the most time

- **False alarms by the robot cost the most time.** It walks in a straight line, into pillars and holes. It stands a
  little too far from an item and reports that it cannot be taken. Before calling something a fault, look at a
  picture and try from several places.
- **A weak robot proves nothing.** My first running jump took off too early, fell short, and I took the pit for
  safe. A robot that starts at the back edge and jumps 0.1 sectors before the front edge got across. Try jumps with
  several take-off points and angles.
- Skipping ahead leaves out triggers on the way. Spikes that a trigger raises in the room before looked harmless.
- After a death the scene is over. Put tests that may kill her last, or into runs of their own.
- Pictures have the time in seconds as a name. Six in a second and a half gave two files. Leave a second between them.
- The pictures come a few frames late, because the script reads the log every 40 milliseconds.
- Print only the last lines of a long log to yourself, but measure on the whole file. I once measured on a cut one.
- In one PowerShell process, two classes for the same COM class (here the list of outputs) end in "Unable to cast".
  Keep the sound code in one class.

### 8. The scripts

Four files in one folder. All four were run exactly as they stand here, except for the last lines of the robot,
which depend on the level. Windows PowerShell 5.1.

```
powershell -NoProfile -ExecutionPolicy Bypass -File play-aside.ps1 -Dir C:\test\game -Seconds 50
```

Before that, copy the game folder to `C:\test\game`, add `robot.lua` to the end of the level script of the copy, and
use a title script that starts the level by itself:

```lua
local n = 0
LevelFuncs.OnLoop = function()
	n = n + 1
	if n > 40 and n % 20 == 0 then
		TEN.Input.PushKey(TEN.Input.ActionID.SELECT)
		TEN.Input.PushKey(TEN.Input.ActionID.ACTION)
	end
end
```

The other functions of the title script (`OnStart`, `OnLoad`, `OnSave`, `OnEnd`, `OnUseItem`, `OnFreeze`) stay empty.

**`play-aside.ps1`**

```powershell
# Plays a test copy of the game on the side: desktop of its own, only this game muted, everything closed at the end.
param([Parameter(Mandatory)][string]$Dir, [int]$Seconds = 50, [string]$Name = 'GameAside')
Add-Type -Path "$PSScriptRoot\GameAside.cs"; Add-Type -Path "$PSScriptRoot\GameSound.cs"
Remove-Item "$Dir\Logs\*" -Force -ErrorAction SilentlyContinue
$game = Get-Process -Id ([Aside]::Start("$Dir\Bin\x64\TombEngine.exe", '', $Dir, $Name)); $null = $game.Handle
$from = Get-Date; $sound = ''; $before = ''; $level = 0.0; $read = 0; $over = 0; $why = 'time is up'
try {
    while (((Get-Date) - $from).TotalSeconds -lt $Seconds) {
        Start-Sleep -Milliseconds 40
        if ($game.HasExited) { $why = "the game ended by itself, code $($game.ExitCode)"; break }
        if ([Aside]::Hangs()) { $why = 'the game hangs'; break }
        if ([Aside]::OverTheUser()) { $over++ }
        # the sound session appears some time after the start, so look for it until it is there
        if ($sound) { $level = [Math]::Max($level, [double][GameSound]::Level()) }
        elseif ([GameSound]::Find($game.Id) -gt 0) { $before = [GameSound]::State(); $sound = [GameSound]::Mute($true) }
        # the log is open in the game, so it must be read with sharing
        $log = Get-ChildItem "$Dir\Logs" -Filter *.txt -ErrorAction SilentlyContinue | Select-Object -First 1
        if (-not $log) { continue }
        $file = [IO.File]::Open($log.FullName, 'Open', 'Read', 'ReadWrite')
        $reader = New-Object IO.StreamReader $file
        $lines = $reader.ReadToEnd() -split "`n"; $reader.Close()
        for (; $read -lt $lines.Count - 1; $read++) {
            if ($lines[$read] -match 'BOT PICTURE') { $null = [Aside]::Key(0x7B, 0x58, 150) } # F12
            if ($lines[$read] -match 'BOT END') { $why = 'the test is over' }
        }
        if ($why -eq 'the test is over') { break }
    }
} finally {
    $after = [GameSound]::Mute($false) # always, also after an error
    if (-not $game.HasExited) { Stop-Process -Id $game.Id -Force; $null = $game.WaitForExit(5000) }
    [Aside]::Leave()
}
"ended: $why; sound before '$before', then '$sound', game level $([Math]::Round($level, 2)), at the end '$after'"
$pictures = @(Get-ChildItem "$Dir\Screenshots" -ErrorAction SilentlyContinue).Count
"in front of the user: $over times; pictures: $pictures"
Get-ChildItem "$Dir\Logs" -Filter *.txt | Get-Content | Where-Object { $_ -match 'BOT|\[error\]' }
```

**`GameAside.cs`**

```csharp
using System; using System.Runtime.InteropServices; using System.Text; using System.Threading;

// Runs one game on a desktop of its own, presses keys in its window.
public static class Aside
{
    const string U = "user32.dll", K = "kernel32.dll";
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SI { public int cb; public string a, desktop, title; public int x, y, w, h, cx, cy, fill, flags;
        public short show, r2; public IntPtr r3, i, o, e; }
    [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr process, thread; public int pid, tid; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct JOB { public long a, b; public uint flags; public UIntPtr c, d;
        public uint e; public UIntPtr f; public uint g, h; public ulong i, j, k, l, m, n; public UIntPtr o, p, q, r; }
    delegate bool Each(IntPtr h, IntPtr l);
    [DllImport(U, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktopW(string n, IntPtr a, IntPtr b, uint f, uint access, IntPtr s);
    [DllImport(U)] static extern bool CloseDesktop(IntPtr h);
    [DllImport(U, SetLastError = true)] static extern bool SetThreadDesktop(IntPtr h);
    [DllImport(U)] static extern bool EnumDesktopWindows(IntPtr d, Each e, IntPtr l);
    [DllImport(U)] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport(U)] static extern bool IsWindowVisible(IntPtr h);
    [DllImport(U)] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport(U)] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport(U)] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport(U)] static extern IntPtr GetForegroundWindow();
    [DllImport(K, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string exe, StringBuilder cmd, IntPtr x, IntPtr y, bool inherit, uint f,
        IntPtr env, string dir, ref SI s, out PI p);
    [DllImport(K)] static extern uint ResumeThread(IntPtr t);
    [DllImport(K, CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr a, string n);
    [DllImport(K)] static extern bool SetInformationJobObject(IntPtr j, int kind, ref JOB info, int size);
    [DllImport(K)] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
    static IntPtr desk, job; static uint pid;

    public static int Start(string exe, string args, string dir, string name)
    {
        desk = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000 /* GENERIC_ALL */, IntPtr.Zero);
        if (desk == IntPtr.Zero) throw new Exception("no desktop, error " + Marshal.GetLastWin32Error());
        // the job closes the game when this script ends, even if somebody kills the script
        job = CreateJobObjectW(IntPtr.Zero, null);
        JOB limits = new JOB(); limits.flags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(typeof(JOB)));
        SI s = new SI(); s.cb = Marshal.SizeOf(typeof(SI)); s.desktop = "WinSta0\\" + name; PI p;
        if (!CreateProcessW(exe, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false,
            0x08000004 /* suspended, no console */, IntPtr.Zero, dir, ref s, out p))
            throw new Exception("no start, error " + Marshal.GetLastWin32Error());
        AssignProcessToJobObject(job, p.process); ResumeThread(p.thread); pid = (uint)p.pid; return p.pid;
    }
    static IntPtr Window()
    {
        IntPtr best = IntPtr.Zero; int width = 0;
        EnumDesktopWindows(desk, delegate(IntPtr h, IntPtr l) {
            uint p; RECT r; GetWindowThreadProcessId(h, out p);
            if (p == pid && IsWindowVisible(h)) { GetClientRect(h, out r); if (r.R > width) { width = r.R; best = h; } }
            return true; }, IntPtr.Zero);
        return best;
    }
    // window calls must come from a thread that stands on that desktop, and such a thread must not own a window
    static string There(Func<IntPtr, string> f)
    {
        string answer = "";
        Thread t = new Thread(delegate() {
            if (!SetThreadDesktop(desk)) { answer = "error " + Marshal.GetLastWin32Error(); return; }
            IntPtr h = Window(); answer = h == IntPtr.Zero ? "no window" : f(h); });
        t.Start(); t.Join(); return answer;
    }
    public static string Key(int vk, int scan, int ms)
    {
        return There(delegate(IntPtr h) {
            bool ok = PostMessageW(h, 0x100, (IntPtr)vk, (IntPtr)(1 | (scan << 16))); Thread.Sleep(ms);
            PostMessageW(h, 0x101, (IntPtr)vk, (IntPtr)(unchecked((int)0xC0000001) | (scan << 16)));
            return ok ? "pressed" : "not pressed"; });
    }
    public static bool Hangs() { return There(h => IsHungAppWindow(h) ? "yes" : "no") == "yes"; }
    public static bool OverTheUser()
    { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p == pid; }
    public static void Leave() { CloseDesktop(desk); }
}
```

**`GameSound.cs`**

```csharp
using System; using System.Collections.Generic; using System.Runtime.InteropServices;

// Mutes one process in Windows: its own audio session, as in the volume mixer. Nothing else is touched.
public static class GameSound
{
    const ComInterfaceType T = ComInterfaceType.InterfaceIsIUnknown; const UnmanagedType Unk = UnmanagedType.IUnknown;
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(T)] interface IDevEnum {
        [PreserveSig] int EnumAudioEndpoints(int flow, int states, out IDevs list); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(T)] interface IDevs {
        [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IDev d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(T)] interface IDev {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(Unk)] out object o); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(T)] interface IManager {
        void a(); void b(); [PreserveSig] int GetSessionEnumerator(out ISessions s); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(T)] interface ISessions {
        [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(Unk)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(T)] interface IControl2 {
        void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k();
        [PreserveSig] int GetProcessId(out uint pid); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(T)] interface IVolume {
        void a(); void b(); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(T)] interface IMeter {
        [PreserveSig] int GetPeakValue(out float p); }
    // the sessions are kept: so the mute can be taken back even after the game is gone
    static readonly List<object> mine = new List<object>();

    public static int Find(int game) // how many sessions the game has now, on all active outputs
    {
        IDevs devs; ((IDevEnum)new DeviceEnumerator()).EnumAudioEndpoints(0, 1, out devs);
        uint n; devs.GetCount(out n); List<object> found = new List<object>();
        for (uint i = 0; i < n; i++) {
            IDev d; object o; ISessions list; int count; Guid iid = typeof(IManager).GUID; devs.Item(i, out d);
            if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) continue;
            if (((IManager)o).GetSessionEnumerator(out list) != 0) continue;
            list.GetCount(out count);
            for (int k = 0; k < count; k++) {
                object s; uint pid; if (list.GetSession(k, out s) != 0) continue;
                ((IControl2)s).GetProcessId(out pid); if (pid == game) found.Add(s); } }
        if (found.Count > 0) { mine.Clear(); mine.AddRange(found); }
        return mine.Count;
    }
    public static string State()
    {
        string r = ""; foreach (object s in mine) { bool m; ((IVolume)s).GetMute(out m); r += m ? "muted " : "open "; }
        return r == "" ? "no session" : r.Trim();
    }
    public static string Mute(bool on)
    {
        Guid g = Guid.Empty; foreach (object s in mine) ((IVolume)s).SetMute(on, ref g); return State();
    }
    public static float Level() // what the game plays; it is measured before the mute
    {
        float top = 0, p; foreach (object s in mine) if (((IMeter)s).GetPeakValue(out p) == 0 && p > top) top = p;
        return top;
    }
}
```

**`robot.lua`**

```lua
-- Added to the end of the level script of the TEST COPY. Presses keys as a player would and writes what happens.
local KEY = TEN.Input.ActionID
local steps, now, t = {}, 1, 0
local function say(m) TEN.Util.PrintLog("BOT " .. m, TEN.Util.LogLevel.INFO, true) end
local function step(f) steps[#steps + 1] = f end -- f runs each frame until it answers true
local function where()
	local p = Lara:GetPosition()
	return string.format("x %.0f y %.0f z %.0f yaw %.0f state %d health %d room %s", p.x, p.y, p.z,
		Lara:GetRotation().y, Lara:GetState(), Lara:GetHP(), Lara:GetRoom():GetName())
end
local function wait(n) step(function() return t > n end) end
local function picture(name)
	step(function() if t == 1 then say("PICTURE " .. name .. " " .. where()) end return t > 40 end)
end
-- puts her somewhere at once: the room is set too
local function put(room, x, y, z, yaw)
	step(function()
		Lara:SetPosition(TEN.Vec3(x, y, z), false)
		Lara:SetRoomNumber(TEN.Objects.GetRoomByName(room):GetRoomNumber())
		Lara:SetRotation(TEN.Rotation(0, yaw, 0))
		Lara:SetAnim(103) -- standing still
		return true
	end)
end
-- steers Lara to a place on the same floor: turn her a little each frame and hold forward, walk for the last bit
local function go(x, z)
	step(function()
		local p = Lara:GetPosition()
		local dx, dz = x - p.x, z - p.z
		local d, yaw = math.sqrt(dx * dx + dz * dz), Lara:GetRotation().y
		if d < 150 and Lara:GetState() == 2 then say("OK there " .. where()) return true end
		if t > 300 then say("BAD stuck " .. where()) return true end
		if d < 150 then return end
		local turn = (math.deg(math.atan(dx, dz)) - yaw + 540) % 360 - 180
		Lara:SetRotation(TEN.Rotation(0, yaw + math.max(-12, math.min(12, turn)), 0))
		if math.abs(turn) < 20 then
			TEN.Input.PushKey(KEY.FORWARD)
			if d < 700 then TEN.Input.PushKey(KEY.WALK) end
		end
	end)
end
LevelFuncs.Robot = function()
	local f = steps[now]
	if not f then return end
	t = t + 1
	local fine, done = pcall(f)
	if not fine then say("ERROR " .. tostring(done)) end
	if done or not fine then now, t = now + 1, 0 end
	if not steps[now] then say("END " .. where()) end
end
TEN.Logic.AddCallback(TEN.Logic.CallbackPoint.PRELOOP, LevelFuncs.Robot)

-- the test itself
wait(60)
picture("start")
step(function() -- one sector ahead of where she stands
	local p, a = Lara:GetPosition(), math.rad(Lara:GetRotation().y)
	go(p.x + math.sin(a) * 1024, p.z + math.cos(a) * 1024)
	picture("one sector further")
	return true
end)
```
