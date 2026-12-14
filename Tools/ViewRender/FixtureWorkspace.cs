namespace TombIDE.Fixtures;

/// <summary>
/// The workspace of the shell scenarios: the <c>FixtureWorkspace</c> of the tests, with a folder name that is the same in every run (a number, not a GUID), because the
/// shell shows the path of the fixture project and two renders of one build must draw the same text. The tool compiles this file in place of the one of the tests.
/// </summary>
/// <remarks>
/// Two renders at the same time (the three slots of a busy machine, two worktrees) must not share a folder: the first to start gets the slot 1, which numbers its folders 1, 2, 3 as
/// before, the next the slot 2 (1001, 1002, ...), and so on. A slot is a named mutex that the process holds until it ends, so a slot that a dead process held is free again. The number is
/// in the path that the shell shows, and the process id would not be: two renders of one build would draw different text.
/// </remarks>
public sealed class FixtureWorkspace : IDisposable
{
    private const int NumbersPerSlot = 1000;

    private static readonly Lazy<(int Slot, Mutex Held)> s_slot = new(TakeSlot);

    private static int s_next;

    /// <summary>Gets the slot of this process: 1 for the first render to start, a higher number while another render holds the lower ones.</summary>
    public static int Slot => s_slot.Value.Slot;

    /// <summary>Tells whether a folder of the fixtures belongs to this process: its number is in the range of its slot.</summary>
    /// <param name="folderName">The name of a folder below <c>ViewRender-fixtures</c>.</param>
    /// <returns><see langword="true"/> for a folder that this process made.</returns>
    public static bool IsOwnFolder(string folderName)
        => int.TryParse(folderName, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number)
            && number > (Slot - 1) * NumbersPerSlot && number <= Slot * NumbersPerSlot;

    /// <summary>Gets the folder of the workspace.</summary>
    public string Root { get; }

    /// <summary>Creates a workspace in a folder that is named by the order of creation, and empty.</summary>
    public FixtureWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "ViewRender-fixtures", (((Slot - 1) * NumbersPerSlot) + Interlocked.Increment(ref s_next)).ToString(System.Globalization.CultureInfo.InvariantCulture));

        if (Directory.Exists(Root))
            Directory.Delete(Root, recursive: true);

        Directory.CreateDirectory(Root);
    }

    /// <summary>Generates a project of the given engine in a new subfolder of the workspace.</summary>
    public FixtureProject CreateProject(string engineId, FixtureOptions? options = null, string name = FixtureProjects.DefaultName)
        => FixtureProjects.Create(this, engineId, options ?? new FixtureOptions(), name);

    /// <summary>A path inside the workspace.</summary>
    public string PathOf(string relativePath)
        => Path.Combine(Root, relativePath);

    private static (int Slot, Mutex Held) TakeSlot()
    {
        for (int slot = 1; ; slot++)
        {
            var mutex = new Mutex(initiallyOwned: false, @"Local\ViewRender-fixture-slot-" + slot.ToString(System.Globalization.CultureInfo.InvariantCulture));

            try
            {
                if (mutex.WaitOne(0))
                    return (slot, mutex);
            }
            catch (AbandonedMutexException)
            {
                // The process that held the slot ended without releasing it; the slot is ours now.
                return (slot, mutex);
            }

            mutex.Dispose();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // A scanner can hold a file for a moment; a leftover folder is emptied by the next workspace of that number.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
