using System.Reflection;
using System.Windows;

namespace TombEditor.Tests;

/// <summary>
/// Makes <see cref="Application.Current"/> <see langword="null"/> while it lives, and puts the application back afterwards.
/// </summary>
/// <remarks>
/// <para>
/// The view tests start one WPF application on the thread of <c>StaUiThread</c> and keep it for the rest of the run. <see cref="Application.Current"/> is a
/// process wide static, so every test that runs later on another thread sees that application too, and the editor code that reads its windows
/// (<c>WPFUtils.GetWindowOwner</c>, the dialog owner lookup of <c>CustomMessageBox</c>) fails with "the calling thread cannot access this object because a
/// different thread owns it". Without the application, the same code finds no window and returns an empty owner or fails in a way of its own, as it does in a
/// filtered run. A test that runs editor code on a thread of its own, and does not need a window, uses this scope to get that headless state in every run.
/// </para>
/// <para>
/// The scope is for tests that run one after another; it does not protect the user interface thread against a callback that reads the application meanwhile.
/// Use it only in classes that are <c>[DoNotParallelize]</c>, and never around <c>StaUiThread.Run</c>: the view tests need the application. An application that
/// is created inside the scope still fails, because a process holds one application only ("more than one Application"), and the scope does not hide it
/// again.
/// </para>
/// </remarks>
internal sealed class NoApplicationScope : IDisposable
{
    private static readonly FieldInfo s_instance = typeof(Application).GetField("_appInstance", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("The field that holds Application.Current was not found; WPF changed and the scope has to follow.");

    private static readonly object s_gate = new();
    private static int s_depth;
    private static Application? s_hidden;

    private bool _disposed;

    /// <summary>Hides the application of the process, if there is one.</summary>
    public NoApplicationScope()
    {
        lock (s_gate)
        {
            if (s_depth++ == 0)
            {
                s_hidden = Application.Current;
                s_instance.SetValue(null, null);
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (s_gate)
        {
            if (_disposed)
                return;

            _disposed = true;

            if (--s_depth > 0)
                return;

            var hidden = s_hidden;
            s_hidden = null;

            // Writing the hidden application back over another one would drop that one for the rest of the run.
            if (hidden is not null && s_instance.GetValue(null) is not null)
                throw new InvalidOperationException("An Application became current while NoApplicationScope was open, so the hidden application was not put back. Do not create or show an Application inside the scope.");

            if (hidden is not null)
                s_instance.SetValue(null, hidden);
        }
    }
}
