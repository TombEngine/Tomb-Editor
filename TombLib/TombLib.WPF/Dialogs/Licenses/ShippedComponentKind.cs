namespace TombLib.WPF.Dialogs.Licenses;

/// <summary>Tells where a component of other authors is in the suite.</summary>
public enum ShippedComponentKind
{
    /// <summary>A NuGet package, or a library that is referenced as a file.</summary>
    Package,

    /// <summary>A native library that is inside one of the packages.</summary>
    Inside,

    /// <summary>Code or data of others in the sources of the suite.</summary>
    Source,

    /// <summary>Icons, color themes and other pictures, sounds and objects.</summary>
    Asset,

    /// <summary>A program, an engine or a control that ships as it is.</summary>
    Program
}
