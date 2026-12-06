using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A host does not carry its own <c>ControlTemplate</c> for a control that DarkUI.WPF themes (R8 plan, section 2.2): the copy drifts from the theme.
/// The templates that exist today are in <c>Goldens/host-allowlists.json</c> with the reason and the slice that removes them; an entry goes in the
/// commit of that slice, and the count of an entry must match, so a new template or a stale entry fails.
/// </summary>
[TestClass]
public class HostLocalTemplateTests
{
    [TestMethod]
    public void EveryLocalTemplateOfAPrimitive_IsInTheAllowList()
    {
        var found = HostScans.LocalTemplates();
        var allowed = HostAllowList.Templates();
        var problems = new List<string>();

        foreach (((string file, string target), int count) in found)
        {
            int expected = allowed.Where(entry => entry.File == file && entry.Target == target).Sum(static entry => entry.Count);

            if (expected != count)
                problems.Add($"{file} has {count} template(s) for {target} and the allow-list says {expected}.");
        }

        foreach (HostAllowList.TemplateEntry entry in allowed)
        {
            if (!found.ContainsKey((entry.File, entry.Target)))
                problems.Add($"The allow-list names {entry.File} / {entry.Target}, which has no such template any more: delete the entry.");

            if (string.IsNullOrWhiteSpace(entry.Reason))
                problems.Add($"The allow-list entry of {entry.File} / {entry.Target} has no reason.");
        }

        Assert.AreEqual(
            0,
            problems.Count,
            "Style the control with a DarkUI.WPF style or a new generic control; a template that has to stay is entered in host-allowlists.json with its reason."
            + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }
}
