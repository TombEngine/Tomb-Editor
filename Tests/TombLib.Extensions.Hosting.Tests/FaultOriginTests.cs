using System.Reflection;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// Whose fault an exception is: what an extension throws is its own, what the program throws stays that of the program, also when an extension has called it.
/// </summary>
[TestClass]
public sealed class FaultOriginTests
{
    private const string Code = """
        public sealed class Entry : IExtension
        {
            public void Register(IExtensionRegistration registration) { }

            public static void Call(Action action) => action();

            public static async Task CallLater(Action action)
            {
                await Task.Yield();
                action();
            }

            public static void Fail() => throw new FormatException("Of the extension.");

            public static void FailInside() => int.Parse("no number");
        }
        """;

    [TestMethod]
    public async Task TheCodeNearestToTheFaultDecides()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Faults", Code);
        await rig.StartAsync("test.Faults");

        RunningExtension running = rig.Host.Running.Single();
        Assembly library = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.Location == Path.Combine(running.Folder, "Faults.dll"));
        Type entry = library.GetType("Entry")!;
        var fail = entry.GetMethod("Fail")!.CreateDelegate<Action>();
        var failInside = entry.GetMethod("FailInside")!.CreateDelegate<Action>();
        var call = entry.GetMethod("Call")!.CreateDelegate<Action<Action>>();
        var callLater = entry.GetMethod("CallLater")!.CreateDelegate<Func<Action, Task>>();

        Assert.AreEqual("test.Faults", await FindAsync(fail));
        Assert.AreEqual("test.Faults", await FindAsync(failInside), "What .NET throws belongs to who called it.");
        Assert.AreEqual("test.Faults", await FindAsync(() => Wrap(fail)), "The exception inside is the fault.");
        Assert.AreEqual("test.Faults", await FindAsync(() => call(static () => throw new ArgumentException("The program refuses the call."))));
        Assert.AreEqual("test.Faults", await FindAsync(() => callLater(static () => throw new ArgumentException("The program refuses the call."))));

        Assert.AreEqual("program", await FindAsync(static () => throw new InvalidOperationException("Nobody else was there.")));
        Assert.AreEqual("program", await FindAsync(() => call(static () => throw new NullReferenceException())));
        Assert.AreEqual("program", await FindAsync(() => call(static () => Array.Empty<int>().First())), "The program has asked .NET for what is not there.");
        Assert.AreEqual("program", await FindAsync(() => callLater(static () => Wrap(static () => throw new FormatException()))));
        Assert.AreEqual(default, FaultOrigin.Find(new FormatException("It was never thrown.")));

        // What fails inside a step of the platform is not the fault of the program that asked for the step.
        static bool IsStep(MethodBase method) => method.DeclaringType == typeof(int) && method.Name == nameof(int.Parse);

        Assert.AreEqual("program", await FindAsync(static () => int.Parse("no number")));
        Assert.AreEqual("nobody", await FindAsync(static () => int.Parse("no number"), IsStep));
        Assert.AreEqual("nobody", await FindAsync(() => call(static () => int.Parse("no number")), IsStep), "The extension is farther away than the program.");
        Assert.AreEqual("test.Faults", await FindAsync(failInside, IsStep));
        Assert.AreEqual("program", await FindAsync(static () => throw new FormatException(), IsStep));
    }

    private static Task<string> FindAsync(Action action, Func<MethodBase, bool>? isStep = null)
        => FindAsync(() =>
        {
            action();
            return Task.CompletedTask;
        }, isStep);

    private static async Task<string> FindAsync(Func<Task> action, Func<MethodBase, bool>? isStep = null)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            FaultOrigin origin = FaultOrigin.Find(exception, isStep: isStep);

            return origin.IsProgram ? "program" : origin.Extension?.Id ?? "nobody";
        }

        return "no fault";
    }

    private static void Wrap(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            throw new IOException("Around it.", exception);
        }
    }
}
