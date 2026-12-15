using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The radius rule in host XAML (R8 plan, section 2.2): a primitive (Button, ToggleButton, RepeatButton, RadioButton, TextBox, PasswordBox, ComboBox,
/// CheckBox, ScrollBar, Thumb, ListBoxItem) takes its radius from the <c>Metric_CornerRadius_*</c> tokens, so a style or template of one of them in a
/// host has no literal radius. Other literal radii (frames, badges, chips, tiles) are a ratchet that the badge, chip and tile metrics bring to 0.
/// </summary>
[TestClass]
public class HostCornerRadiusTests
{
    [TestMethod]
    public void NoHostStyleOrTemplateOfAPrimitive_HasALiteralCornerRadius()
        => HostRatchets.Check(
            "HostCornerRadiusPrimitive",
            HostScans.PrimitiveCornerRadii(),
            "Read {StaticResource Metric_CornerRadius_Control} (or the radius token of the family) instead of a literal.");

    [TestMethod]
    public void TheOtherLiteralCornerRadii_StayWithinTheCeilingOfEachProject()
        => HostRatchets.Check(
            "HostCornerRadiusOther",
            HostScans.OtherCornerRadii(),
            "Use a radius metric (Metric_CornerRadius_Badge, _Chip, _Tile) instead of a literal.");
}
