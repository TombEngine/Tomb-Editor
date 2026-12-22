using System.Text;
using SoundTool.Agent;
using TestSupport;
using TombEditor.Agent;
using TombIDE.Agent;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge.Reference;
using WadTool.Agent;

namespace AgentReference;

/// <summary>
/// Writes the command reference of every agent bridge of the suite into <c>docs/agents</c>, or checks that the committed references are current.
/// </summary>
internal static class Program
{
    private static readonly Func<AgentToolReference>[] s_references =
    [
        TombEditorAgentReference.Create,
        WadToolAgentReference.Create,
        SoundToolAgentReference.Create,
        ProjectAgentReference.Create,
        StudioAgentReference.Create
    ];

    private static int Main(string[] args)
    {
        bool check = args is ["--check"];

        if (!check && args.Length > 0)
        {
            Console.Error.WriteLine("Usage: AgentReference [--check]");
            return 2;
        }

        string folder = Path.Combine(RepositoryLocator.FindRoot(), "docs", "agents");
        int stale = 0;

        Directory.CreateDirectory(folder);

        foreach (Func<AgentToolReference> create in s_references)
        {
            AgentToolReference reference = create();
            string path = Path.Combine(folder, AgentCommandReferenceWriter.FileName(reference.Tool));
            string text = AgentCommandReferenceWriter.Write(reference);
            bool current = File.Exists(path) && string.Equals(Normalize(File.ReadAllText(path)), text, StringComparison.Ordinal);

            if (current)
            {
                Console.WriteLine("Current: " + path);
            }
            else if (check)
            {
                Console.Error.WriteLine("Stale: " + path);
                stale++;
            }
            else
            {
                File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                Console.WriteLine("Written: " + path);
            }
        }

        return stale == 0 ? 0 : 1;
    }

    // A checkout on Windows can hold the file with CRLF line endings.
    private static string Normalize(string text)
        => text.Replace("\r\n", "\n");
}
