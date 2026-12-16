using DarkUI.WPF;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using WadTool.Controls;

namespace WadTool.Tests;

[TestClass]
[DoNotParallelize]
public class BezierCurveEditorThemeTests
{
    [TestMethod]
    public void RedrawsWhenTheThemeChanges()
    {
        StaUiThread.Run(() =>
        {
            var editor = new CountingEditor();
            var window = ShowOffscreen(editor);

            try
            {
                Flush();

                int before = editor.RenderCount;

                ThemeManager.Reapply();
                Flush();

                Assert.IsTrue(editor.RenderCount > before, "The editor did not redraw after the theme changed.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void StopsListeningOnceItLeftTheWindow()
    {
        StaUiThread.Run(() =>
        {
            var editor = new CountingEditor();
            var window = ShowOffscreen(editor);

            Flush();
            window.Close();
            Flush();

            int before = editor.RenderCount;

            ThemeManager.Reapply();
            Flush();

            Assert.AreEqual(before, editor.RenderCount);
        });
    }

    [TestMethod]
    public void IsNotKeptAliveByTheThemeEventAfterItsWindowClosed()
    {
        StaUiThread.Run(() =>
        {
            var reference = ShowAndCloseWindowOf();

            Flush();

            for (int i = 0; i < 3 && reference.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Flush();
            }

            Assert.IsFalse(reference.IsAlive, "The theme event keeps the editor alive.");
        });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ShowAndCloseWindowOf()
    {
        var editor = new CountingEditor();
        var window = ShowOffscreen(editor);

        Flush();
        window.Close();

        return new WeakReference(editor);
    }

    private static Window ShowOffscreen(FrameworkElement content)
    {
        var window = new Window
        {
            Width = 120.0,
            Height = 120.0,
            Left = -30000.0,
            Top = -30000.0,
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Content = content
        };

        window.Show();

        return window;
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private sealed class CountingEditor : BezierCurveEditor
    {
        public int RenderCount { get; private set; }

        protected override void OnRender(System.Windows.Media.DrawingContext drawingContext)
        {
            RenderCount++;
            base.OnRender(drawingContext);
        }
    }
}
