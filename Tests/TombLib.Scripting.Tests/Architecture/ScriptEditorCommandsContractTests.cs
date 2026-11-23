using System.Reflection;
using TombLib.Scripting.Editing;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The command interface of the editor is neutral (plan section 2.1): the studio's view models hold it, so none of its members may name a
/// WPF, AvalonEdit or WinForms type, or a second host could not implement it.
/// </summary>
[TestClass]
public class ScriptEditorCommandsContractTests
{
	private static readonly string[] s_forbiddenAssemblies =
	[
		"PresentationFramework",
		"PresentationCore",
		"WindowsBase",
		"System.Windows.Forms",
		"System.Xaml",
		"ICSharpCode.AvalonEdit"
	];

	[TestMethod]
	public void TheInterface_IsInTheUiFreeCore()
		=> Assert.AreEqual(ScriptingAssemblies.Core, typeof(IScriptEditorCommands).Assembly.GetName().Name);

	[TestMethod]
	public void NoMemberOfTheInterface_NamesAUiType()
	{
		string[] offending = [.. GetMemberTypes(typeof(IScriptEditorCommands))
			.Select(static type => type.Assembly.GetName().Name ?? string.Empty)
			.Where(static name => s_forbiddenAssemblies.Contains(name, StringComparer.Ordinal))
			.Distinct(StringComparer.Ordinal)];

		Assert.AreEqual(0, offending.Length, "The command interface names types of " + string.Join(", ", offending));
	}

	[TestMethod]
	public void TheInterface_HasTheCommandsOfTheStudio()
	{
		string[] names = [.. typeof(IScriptEditorCommands).GetMethods().Select(static method => method.Name)];

		foreach (string command in new[] { "GoToDefinitionAsync", "FormatDocumentAsync", "CommentLines", "UncommentLines", "ToggleLineComment", "ToggleBookmark", "ResetZoom", "ZoomIn", "OpenFindBar" })
			CollectionAssert.Contains(names, command);

		Assert.IsNotNull(typeof(IScriptEditorCommands).GetEvent("ZoomChanged"));
		Assert.IsNotNull(typeof(IScriptEditorCommands).GetProperty("ZoomLevel"));
	}

	private static IEnumerable<Type> GetMemberTypes(Type type)
	{
		foreach (MemberInfo member in type.GetMembers())
		{
			switch (member)
			{
				case MethodInfo method:
					foreach (Type used in Flatten(method.ReturnType).Concat(method.GetParameters().SelectMany(static parameter => Flatten(parameter.ParameterType))))
						yield return used;

					break;

				case PropertyInfo property:
					foreach (Type used in Flatten(property.PropertyType))
						yield return used;

					break;

				case EventInfo eventInfo when eventInfo.EventHandlerType is { } handler:
					foreach (Type used in Flatten(handler))
						yield return used;

					break;
			}
		}
	}

	private static IEnumerable<Type> Flatten(Type type)
	{
		yield return type;

		foreach (Type argument in type.GetGenericArguments())
		{
			foreach (Type inner in Flatten(argument))
				yield return inner;
		}
	}
}
