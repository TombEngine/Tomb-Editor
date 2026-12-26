using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using Nickelony.Toolkit.Dialogs;
using TombEditor.Features.Dialogs;
using TombLib.WPF.Dialogs;
using WadTool.Features.Dialogs;

namespace ViewRender;

/// <summary>One view that the tool can draw: the type, the host it needs and the name of its picture.</summary>
/// <param name="Name">The full name of the type, which names the picture.</param>
/// <param name="Host">The host that runs the view.</param>
/// <param name="Type">The type of the view.</param>
/// <param name="Scene">The name of the studio scene that makes the view (<see cref="StudioHost"/>), or <see langword="null"/> for a view that the tool makes on its own.</param>
/// <param name="Factory">What makes the view, or <see langword="null"/> for a view that the catalog makes from its type (a scene of <see cref="IdeScenes"/> makes its own, with data).</param>
/// <param name="Scenario">The scenario that sets the view up after it is made (<see cref="ViewFactories.Scenarios"/>), or <see langword="null"/> for the view as it is made.</param>
internal sealed record ViewEntry(string Name, HostKind Host, Type Type, string? Scene = null, Func<FrameworkElement>? Factory = null, string? Scenario = null);

/// <summary>A view that the tool does not draw, and why.</summary>
/// <param name="Name">The full name of the type.</param>
/// <param name="Host">The host that would run the view.</param>
/// <param name="Reason">The reason, as a short sentence.</param>
internal sealed record SkippedView(string Name, HostKind Host, string Reason);

/// <summary>
/// Finds the views of the applications and creates them. A view is any concrete element that a XAML file declares (it has an <c>InitializeComponent</c>) and that has a
/// constructor without parameters; the others are listed as not covered, with the constructor that stops them. A view that has a view model of the same name with a
/// constructor without parameters gets it as its data context.
/// </summary>
internal static class ViewCatalog
{
    // The assemblies of each host. The Scripting Studio and the Workbench options run inside the TombIDE shell, so they use its host.
    private static readonly (string Assembly, HostKind Host)[] s_assemblies =
    [
        ("TombEditor", HostKind.Suite),
        ("WadTool", HostKind.Suite),
        ("SoundTool", HostKind.Suite),
        ("TombLib.WPF", HostKind.Suite),
        ("TombLib.Workbench.Wpf", HostKind.Ide),
        ("TombIDE", HostKind.Ide),
        ("TombIDE.ScriptingStudio", HostKind.Ide)
    ];

    private static readonly Lazy<Dictionary<string, List<Type>>> s_typesByName = new(IndexTypes);

    private static readonly Lazy<Dictionary<string, (double Width, double Height)>> s_dialogMinimums = new(ReadDialogMinimums);

    /// <summary>Finds the views of a host, ordered by name so that two runs list them alike.</summary>
    /// <param name="host">The host.</param>
    /// <param name="filters">The words that a name must contain (any of them), or none.</param>
    /// <param name="skipped">Receives the views that cannot be drawn.</param>
    /// <returns>The views.</returns>
    public static List<ViewEntry> Discover(HostKind host, IReadOnlyList<string> filters, List<SkippedView> skipped)
    {
        var views = new List<ViewEntry>();

        foreach ((string assemblyName, HostKind assemblyHost) in s_assemblies)
        {
            if (assemblyHost != host)
                continue;

            Assembly? assembly = TryLoad(assemblyName);

            if (assembly is null)
            {
                skipped.Add(new SkippedView(assemblyName, host, "The assembly did not load."));

                continue;
            }

            foreach (Type type in LoadableTypes(assembly).OrderBy(static type => type.FullName, StringComparer.Ordinal))
            {
                if (!IsView(type) || (filters.Count > 0 && !filters.Any(filter => type.FullName?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)))
                    continue;

                string name = type.FullName ?? type.Name;

                if (!ViewFactories.Has(type) && type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) is null)
                {
                    // A view that needs the services of a running studio is made by the scenes of the studio, in each of its states.
                    if (host == HostKind.Ide && StudioHost.ScenesOf(name).ToList() is { Count: > 0 } scenes)
                    {
                        views.AddRange(scenes.Select(scene => new ViewEntry(scene, host, type, scene)));

                        continue;
                    }

                    string needs = string.Join(", ", type.GetConstructors().OrderBy(static ctor => ctor.GetParameters().Length)
                        .Take(1).SelectMany(static ctor => ctor.GetParameters().Select(static parameter => parameter.ParameterType.Name)));

                    skipped.Add(new SkippedView(name, host, "No constructor without parameters; it needs " + needs + "."));

                    continue;
                }

                views.Add(new ViewEntry(name, host, type));

                // A view that hides its content behind an overlay in the state it is made in is drawn again in each scenario that shows it (name@scenario).
                views.AddRange(ViewFactories.Scenarios(type).Select(scenario => new ViewEntry(name + "@" + scenario, host, type, Scenario: scenario)));
            }
        }

        return views;
    }

    /// <summary>Creates a view with its data context, if it has one the tool can make.</summary>
    /// <param name="entry">The view.</param>
    /// <param name="dataContext">Receives the type name of the data context, or <c>-</c>.</param>
    /// <returns>A new element, which has no parent.</returns>
    public static FrameworkElement Create(ViewEntry entry, out string dataContext)
    {
        // The radio buttons of one group name that are not in a tree yet share a registry of weak references, so what an earlier view left behind decides whether a radio of this view
        // is checked, and whether the earlier view has been collected depends on when the garbage collector last ran. A full collection first makes that the same for every run.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        if (entry.Scene is not null)
            return StudioHost.Create(entry.Scene, out dataContext);

        if (entry.Factory is not null)
        {
            FrameworkElement made = entry.Factory();

            dataContext = made.DataContext?.GetType().Name ?? "-";

            return made;
        }

        var element = ViewFactories.Has(entry.Type)
            ? ViewFactories.Create(entry.Type)
            : (FrameworkElement)(Activator.CreateInstance(entry.Type, nonPublic: true) ?? throw new InvalidOperationException("The constructor returned nothing."));

        EditorPanels.Attach(element);
        dataContext = "-";

        if (element.DataContext is null && TryCreateViewModel(entry.Type) is { } viewModel)
        {
            element.DataContext = viewModel;
            dataContext = viewModel.GetType().Name;
        }

        if (entry.Scenario is not null)
            ViewFactories.ApplyScenario(element, entry.Scenario);

        return element;
    }

    /// <summary>Gets the smallest size that the window of a dialog has (the options of its registration), or <see langword="null"/> for a view that is no registered dialog.</summary>
    /// <param name="view">The type of the view.</param>
    /// <returns>The smallest size, or <see langword="null"/>.</returns>
    public static (double Width, double Height)? GetDialogMinimum(Type view)
        => s_dialogMinimums.Value.TryGetValue(view.FullName + "ViewModel", out (double Width, double Height) size) ? size : null;

    private static bool IsView(Type type)
        => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
            && typeof(FrameworkElement).IsAssignableFrom(type)
            && type.GetMethod("InitializeComponent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) is not null;

    private static Assembly? TryLoad(string name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (Exception exception) when (exception is IOException or BadImageFormatException)
        {
            return null;
        }
    }

    private static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.OfType<Type>();
        }
    }

    // The convention of the repository: CameraWindow has CameraWindowViewModel, ProblemsView has ProblemsViewModel.
    private static object? TryCreateViewModel(Type view)
    {
        if (ViewFactories.TryMakeViewModel(view) is { } special)
            return special;

        foreach (string name in new[] { view.Name + "ViewModel", view.Name.EndsWith("View", StringComparison.Ordinal) ? view.Name + "Model" : string.Empty })
        {
            if (name.Length == 0 || !s_typesByName.Value.TryGetValue(name, out List<Type>? candidates))
                continue;

            Type? viewModel = candidates.FirstOrDefault(candidate => candidate.Namespace == view.Namespace && candidate.Assembly == view.Assembly)
                ?? candidates.FirstOrDefault(candidate => candidate.Assembly == view.Assembly)
                ?? (candidates.Count == 1 ? candidates[0] : null);

            if (viewModel is not { IsAbstract: false } || ViewModels.TryCreate(viewModel) is not { } made)
                continue;

            return made;
        }

        return null;
    }

    private static Dictionary<string, List<Type>> IndexTypes()
    {
        var index = new Dictionary<string, List<Type>>(StringComparer.Ordinal);

        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies().Where(static assembly => IsRepositoryAssembly(assembly.GetName().Name)))
        {
            foreach (Type type in LoadableTypes(assembly).Where(static type => type.IsClass))
            {
                if (!index.TryGetValue(type.Name, out List<Type>? list))
                    index[type.Name] = list = [];

                list.Add(type);
            }
        }

        return index;
    }

    private static bool IsRepositoryAssembly(string? name)
        => name is not null && (name.StartsWith("Tomb", StringComparison.Ordinal) || name is "WadTool" or "SoundTool");

    // The options of a dialog are those of its registration, which the catalog gives for a view model; the view models here are only asked their type, so they are not constructed.
    private static Dictionary<string, (double Width, double Height)> ReadDialogMinimums()
    {
        var result = new Dictionary<string, (double Width, double Height)>(StringComparer.Ordinal);

        try
        {
            var catalog = new DialogCatalog();

            EditorDialogCatalog.Register(catalog);
            WadToolDialogCatalog.Register(catalog);

            foreach (string assemblyName in new[] { "TombEditor", "WadTool", "TombLib.WPF" })
            {
                if (TryLoad(assemblyName) is not { } assembly)
                    continue;

                foreach (Type type in LoadableTypes(assembly).Where(static type => type is { IsClass: true, IsAbstract: false } && typeof(IDialogViewModel).IsAssignableFrom(type)))
                {
                    var viewModel = (IDialogViewModel)RuntimeHelpers.GetUninitializedObject(type);
                    DialogOptions options = catalog.OptionsFor(viewModel);
                    double width = Convert.ToDouble((object?)options.MinWidth ?? 0.0, CultureInfo.InvariantCulture);
                    double height = Convert.ToDouble((object?)options.MinHeight ?? 0.0, CultureInfo.InvariantCulture);

                    result[type.FullName ?? type.Name] = (double.IsFinite(width) ? width : 0.0, double.IsFinite(height) ? height : 0.0);
                }
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Console.Error.WriteLine("The dialog options could not be read: " + exception.Message);
        }

        return result;
    }
}
