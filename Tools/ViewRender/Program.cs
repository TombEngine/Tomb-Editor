using ViewRender;

// ViewRender render --output <folder> [--themes Dark,Light] [--filter text,text] [--host Suite|Ide] [--states none|collapse|collapse-all|toggle] [--size 800x600]
// ViewRender compare <baseline folder> <changed folder> [--diff <folder>] [--report <file>]
// ViewRender list [--filter text]
// See README.md. The commands that touch WPF run on an STA thread.
if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("Usage: ViewRender render|compare|list ... (see Tools/ViewRender/README.md)");

    return args.Length == 0 ? 2 : 0;
}

string[] rest = args[1..];

switch (args[0])
{
    case "render":
        return RenderRun.Run(rest);

    case "compare":
        return RunSta(() => Compare.Run(rest));

    case "list":
        return RunSta(() => ListRun.Run(rest));

    default:
        Console.Error.WriteLine("Unknown command: " + args[0]);

        return 2;
}

static int RunSta(Func<int> command)
{
    int result = 2;
    var thread = new Thread(() => result = command());

    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    return result;
}
