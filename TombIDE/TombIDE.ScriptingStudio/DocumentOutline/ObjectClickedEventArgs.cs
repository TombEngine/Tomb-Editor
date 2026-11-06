#nullable enable

using System;
using Nickelony.CodeKit.LanguageFeatures.Navigation;

namespace TombIDE.ScriptingStudio.DocumentOutline;

public class ObjectClickedEventArgs : EventArgs
{
	public string ObjectName { get; }
	public DefinitionDiscriminator? IdentifyingObject { get; }

	public ObjectClickedEventArgs(string objectName, DefinitionDiscriminator? identifyingObject = null)
	{
		ObjectName = objectName;
		IdentifyingObject = identifyingObject;
	}
}
