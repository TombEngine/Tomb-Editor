using System.Reflection;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.ClassicScript;
using TombLib.Scripting.UI.GameFlowScript;
using TombLib.Scripting.UI.Lua;
using TombLib.Scripting.UI.TRX;

namespace TombIDE.ScriptingStudio;

public class ConfigurationCollection
{
	public ClassicScriptEditorConfiguration ClassicScript = ConfigurationBase.Load<ClassicScriptEditorConfiguration>();
	public LuaEditorConfiguration Lua = ConfigurationBase.Load<LuaEditorConfiguration>();
	public GameFlowEditorConfiguration GameFlowScript = ConfigurationBase.Load<GameFlowEditorConfiguration>();
	public TRXEditorConfiguration TRX = ConfigurationBase.Load<TRXEditorConfiguration>();

	public void SaveAllConfigs()
	{
		foreach (FieldInfo field in GetType().GetRuntimeFields())
			(field.GetValue(this) as ConfigurationBase)?.Save();
	}
}
