using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Takes the exceptions that nobody caught and that are the fault of an extension, such as one in a click or a timer of its panel, so the user is not asked whether to close the program.
/// </summary>
/// <param name="contents">The panels and windows of the extensions.</param>
public sealed class ExtensionFaults(ExtensionContents contents)
{
    /// <summary>
    /// Handles an exception when it is the fault of an extension. The handler of the program for such exceptions asks this first, on the UI thread.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="false"/> when it is not the fault of an extension, so the program does what it does with its own.</returns>
    /// <remarks>
    /// A mistake such as a binding to a property that cannot be set shows only when WPF lays the content out, and then no code of the extension has failed. The element that WPF could not lay out tells whose it is.
    /// The content stays after a fault in a click or a timer. It is taken out when it fails again and again, and at once when it cannot be laid out or drawn, because WPF would try that again without end.
    /// </remarks>
    public bool TryHandle(Exception exception)
    {
        FaultOrigin origin = FaultOrigin.Find(exception, isStep: IsLayoutCall);
        bool isOfLayout = IsOfLayout(exception);

        if ((origin.Extension ?? (isOfLayout && !origin.IsProgram ? FindInLayout() : null)) is not { } extension)
            return false;

        // The extension gave up by itself, as a command can.
        if (exception.GetBaseException() is OperationCanceledException)
            return true;

        int count = contents.Report(extension, $"The extension {extension.Name} failed.", exception);

        if (count >= ExtensionContents.FaultLimit || isOfLayout)
            contents.TakeOut(extension);

        return true;
    }

    /// <summary>
    /// Tells whether a method is the one with which WPF lays out, or draws at the end of that, one element.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <returns><see langword="false"/> for any other method.</returns>
    internal static bool IsLayoutCall(MethodBase method)
        => method.DeclaringType == typeof(UIElement) && method.Name is nameof(UIElement.Measure) or nameof(UIElement.Arrange);

    // WPF forgets the element as soon as it lays out another one.
    private static ExtensionManifest? FindInLayout()
        => ExtensionContent.Find(LayoutInformation.GetLayoutExceptionElement(Dispatcher.CurrentDispatcher))?.Extension;

    private static bool IsOfLayout(Exception exception)
        => new StackTrace(exception).GetFrames().Any(static frame => frame.GetMethod() is { } method && IsLayoutCall(method));
}
