using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using TestSupport;

namespace SoundTool.Tests;

/// <summary>The main window of the SoundTool shows every control at its smallest size.</summary>
[TestClass]
[DoNotParallelize]
public class SmallestSizeTests
{
    [TestMethod]
    public void TheMainWindowShowsAllItsControlsAtItsSmallestSize()
        => StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            // Without a sound a picture covers the fields.
            _ = host.ViewModel.CreateSound(7, "A sound");

            var window = host.Provider.GetRequiredService<MainWindow>();
            using var shown = new ShownContent(window, window.MinWidth - 16.0, window.MinHeight - 39.0);
            List<string> faults = LayoutFit.Problems(shown.Content);

            Assert.AreEqual(0, faults.Count, string.Join(Environment.NewLine, faults));
        });
}
