using System.Windows.Threading;
using TombEditor.LevelProblems;

namespace TombEditor.Tests.Infrastructure;

/// <summary>Runs the checks of the level to their end, as a test needs it that looks at what they found.</summary>
internal static class LevelCheckRuns
{
    /// <summary>Checks the open level.</summary>
    /// <param name="workspace">The level.</param>
    public static void CheckLevel(this Workspace workspace)
        => Assert.AreEqual(LevelCheckEnd.Done, Await(workspace.Get<ILevelProblemList>().CheckAsync()));

    /// <summary>Waits for a run, and lets the UI thread work meanwhile when the test runs on one, because the run comes back to it.</summary>
    /// <typeparam name="T">The result.</typeparam>
    /// <param name="run">The run.</param>
    /// <returns>The result of the run.</returns>
    public static T Await<T>(Task<T> run)
    {
        if (Dispatcher.FromThread(Thread.CurrentThread) is not null && !run.IsCompleted)
        {
            var frame = new DispatcherFrame();

            run.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            Dispatcher.PushFrame(frame);
        }

        return run.GetAwaiter().GetResult();
    }
}
