using System.Reflection;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class IrisScriptBuilderFactoryTests
{
	[TestMethod]
	public void Create_NgScripterBuilder_IsTheDefaultForTrng()
	{
		using var project = new NgProjectFixture();
		var factory = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings());

		Assert.AreEqual(IrisScriptIds.NgScripterBuilder, factory.GetEffectiveBuilderId(IrisScriptIds.NgScripterBuilder));
		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgScripterBuilder));
	}

	[TestMethod]
	public void Create_NgCenterOption_SelectsTheNgCenterBuilderForTheNgScripterBinding()
	{
		using var project = new NgProjectFixture();
		var factory = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings(UseNgCenter: true));

		Assert.AreEqual(IrisScriptIds.NgCenterBuilder, factory.GetEffectiveBuilderId(IrisScriptIds.NgScripterBuilder));
		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgCenterBuilder));
	}

	[TestMethod]
	public void Create_FollowsTheOptionEachTimeItIsAsked()
	{
		using var project = new NgProjectFixture();
		var settings = new IrisScriptBuildSettings();
		var factory = new IrisScriptBuilderFactory(() => settings);

		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgScripterBuilder));

		settings = settings with { UseNgCenter = true };

		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgCenterBuilder));

		settings = settings with { UseNgCenter = false };

		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgScripterBuilder));
	}

	[TestMethod]
	public void Create_Tr4Builder_IgnoresTheNgCenterOption()
	{
		using var project = new NgProjectFixture();
		var factory = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings(UseNgCenter: true));

		Assert.AreEqual(IrisScriptIds.Tr4ScriptBuilder, factory.GetEffectiveBuilderId(IrisScriptIds.Tr4ScriptBuilder));
		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.Tr4ScriptBuilder, project.CreateWorkspace()), typeof(Tr4ScriptBuilder));
	}

	[TestMethod]
	public void Create_ExplicitNgCenterBinding_IsNgCenterWithoutTheOption()
	{
		using var project = new NgProjectFixture();
		var factory = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings());

		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.NgCenterBuilder, project.CreateWorkspace()), typeof(NgCenterBuilder));
	}

	// Parity recheck P7: "Use New #INCLUDE Method" is on unless the user turns it off, and only NG Center ever reads it.
	[TestMethod]
	public void TheNewIncludeMethod_IsOnByDefault()
	{
		Assert.IsTrue(new IrisScriptBuildSettings().UseNewIncludeMethod);
		Assert.IsFalse(new IrisScriptBuildSettings().UseNgCenter, "NG Center itself stays opt-in.");
	}

	[TestMethod]
	public void Create_NgCenter_TakesTheNewIncludeMethodFromTheSettings()
	{
		using var project = new NgProjectFixture();
		var on = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings(UseNgCenter: true, UseNewIncludeMethod: true));
		var off = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings(UseNgCenter: true, UseNewIncludeMethod: false));

		Assert.IsTrue(ReadNewIncludeMethod(on.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace())));
		Assert.IsFalse(ReadNewIncludeMethod(off.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace())));
		Assert.IsTrue(ReadNewIncludeMethod(on.Create(IrisScriptIds.NgCenterBuilder, project.CreateWorkspace())), "Also for the explicit NG Center binding.");
	}

	[TestMethod]
	public void Create_EveryOtherBuilder_IgnoresTheNewIncludeMethod()
	{
		using var project = new NgProjectFixture();
		var factory = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings(UseNgCenter: false, UseNewIncludeMethod: true));

		Assert.AreEqual(IrisScriptIds.NgScripterBuilder, factory.GetEffectiveBuilderId(IrisScriptIds.NgScripterBuilder), "The flag does not pick NG Center.");
		Assert.AreEqual(IrisScriptIds.Tr4ScriptBuilder, factory.GetEffectiveBuilderId(IrisScriptIds.Tr4ScriptBuilder));
		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgScripterBuilder));
		Assert.IsInstanceOfType(factory.Create(IrisScriptIds.Tr4ScriptBuilder, project.CreateWorkspace()), typeof(Tr4ScriptBuilder));
		Assert.IsNull(factory.Create(new ScriptBuilderId("gameFlow3"), project.CreateWorkspace()));

		// Neither of the two in-process builders has a place to put the flag, so it cannot reach them.
		Assert.IsNull(typeof(NgScripterBuilder).GetField("_useNewIncludeMethod", BindingFlags.NonPublic | BindingFlags.Instance));
		Assert.IsNull(typeof(Tr4ScriptBuilder).GetField("_useNewIncludeMethod", BindingFlags.NonPublic | BindingFlags.Instance));
	}

	private static bool ReadNewIncludeMethod(IScriptBuilder? builder)
		=> (bool)(typeof(NgCenterBuilder).GetField("_useNewIncludeMethod", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(builder) ?? false);

	[TestMethod]
	public void Create_UnknownBuilder_ReturnsNull()
	{
		using var project = new NgProjectFixture();
		var factory = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings());

		Assert.IsNull(factory.Create(new ScriptBuilderId("gameFlow3"), project.CreateWorkspace()));
	}

	[TestMethod]
	public void CanBuildOnSave_IsUnavailableWhileNgCenterIsSelected()
	{
		var settings = new IrisScriptBuildSettings();
		var factory = new IrisScriptBuilderFactory(() => settings);

		Assert.IsTrue(factory.CanBuildOnSave(IrisScriptIds.NgScripterBuilder));

		settings = settings with { UseNgCenter = true };

		Assert.IsFalse(factory.CanBuildOnSave(IrisScriptIds.NgScripterBuilder));
	}

	[TestMethod]
	public void SupportsBuildOnSave_OnlyTheInProcessBuildersDo()
	{
		Assert.IsTrue(IrisScriptBuilderFactory.SupportsBuildOnSave(IrisScriptIds.NgScripterBuilder));
		Assert.IsFalse(IrisScriptBuilderFactory.SupportsBuildOnSave(IrisScriptIds.NgCenterBuilder));
		Assert.IsTrue(IrisScriptBuilderFactory.SupportsBuildOnSave(IrisScriptIds.Tr4ScriptBuilder));
	}
}
