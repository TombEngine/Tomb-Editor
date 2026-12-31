using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TestSupport;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>Every binding of the window of the animation editor and of its panels leads to a member that is there: WPF leaves a field empty without a word when it does not.</summary>
[TestClass]
public sealed partial class AnimationEditorBindingTests
{
    [TestMethod]
    public void EveryBinding_LeadsToAMember()
    {
        string features = Path.Combine(Golden.RepositoryRoot, "WadTool", "Features");
        string[] files =
        [
            Path.Combine(features, "Dialogs", "AnimationEditor", "AnimationEditorWindow.xaml"),
            .. Directory.GetFiles(Path.Combine(features, "DockableViews", "AnimationEditor"), "*Panel.xaml")
        ];

        List<string> broken = [];
        int count = 0;

        foreach (string file in files)
        {
            foreach (XElement element in XDocument.Load(file).Descendants())
            {
                foreach (XAttribute attribute in element.Attributes().Where(static attribute => attribute.Value.StartsWith("{Binding", StringComparison.Ordinal)))
                {
                    if (attribute.Value.Contains("ElementName=", StringComparison.Ordinal) || attribute.Value.Contains("RelativeSource=", StringComparison.Ordinal))
                        continue;

                    count++;

                    if (FindFault(ContextOf(element), attribute) is { } fault)
                        broken.Add($"{Path.GetFileName(file)}: {element.Name.LocalName}.{attribute.Name.LocalName} {attribute.Value}: {fault}");
                }

                if (element.Attribute("DisplayMemberPath") is { } member && typeof(AnimListItem).GetProperty(member.Value) is null)
                    broken.Add(Path.GetFileName(file) + ": " + member);
            }
        }

        Assert.AreEqual(9, files.Length);
        Assert.IsTrue(count > 100, "Bindings found: " + count);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, broken));
    }

    // The columns of a grid show its rows, which are the bones; everything else shows the editor.
    private static Type ContextOf(XElement element)
        => element.Ancestors().Any(static ancestor => ancestor.Name.LocalName == "DataGrid.Columns") ? typeof(MeshBoneItem) : typeof(AnimationEditorWindowViewModel);

    private static string? FindFault(Type context, XAttribute binding)
    {
        string path = BindingPath().Match(binding.Value).Groups[1].Value;
        PropertyInfo? property = null;

        foreach (string name in path.Split('.'))
        {
            property = (property?.PropertyType ?? context).GetProperty(name, BindingFlags.Instance | BindingFlags.Public);

            if (property?.GetMethod is not { IsPublic: true })
                return "there is no " + name;
        }

        return binding.Value.Contains("Mode=TwoWay", StringComparison.Ordinal) && property!.SetMethod is not { IsPublic: true } ? "it can not be written" : null;
    }

    [GeneratedRegex(@"^\{Binding\s+(?:Path=)?([\w.]+)")]
    private static partial Regex BindingPath();
}
