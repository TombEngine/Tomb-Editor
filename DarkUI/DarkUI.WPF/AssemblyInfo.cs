using System.Windows;
using System.Windows.Markup;

[assembly: ThemeInfo(
	ResourceDictionaryLocation.None, //where theme specific resource dictionaries are located
									 //(used if a resource is not found in the page,
									 // or application resource dictionaries)
	ResourceDictionaryLocation.SourceAssembly //where the generic resource dictionary is located
											  //(used if a resource is not found in the page,
											  // app, or any theme specific resource dictionaries)
)]

// One XAML namespace for the whole public API of DarkUI.WPF: a view writes xmlns:darkUI="http://schemas.darkui.wpf/xaml" and reaches the controls,
// the attached properties, the converters and the extensions with that one prefix. The clr-namespace prefixes that views already use keep working.
[assembly: XmlnsDefinition("http://schemas.darkui.wpf/xaml", "DarkUI.WPF")]
[assembly: XmlnsDefinition("http://schemas.darkui.wpf/xaml", "DarkUI.WPF.CustomControls")]
[assembly: XmlnsDefinition("http://schemas.darkui.wpf/xaml", "DarkUI.WPF.Extensions")]
[assembly: XmlnsDefinition("http://schemas.darkui.wpf/xaml", "DarkUI.WPF.Converters")]
[assembly: XmlnsDefinition("http://schemas.darkui.wpf/xaml", "DarkUI.WPF.Behaviors")]
[assembly: XmlnsPrefix("http://schemas.darkui.wpf/xaml", "darkUI")]
