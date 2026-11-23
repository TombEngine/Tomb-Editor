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
	public void SupportsBuildOnSave_OnlyTheInProcessBuilderDoes()
	{
		Assert.IsTrue(IrisScriptBuilderFactory.SupportsBuildOnSave(IrisScriptIds.NgScripterBuilder));
		Assert.IsFalse(IrisScriptBuilderFactory.SupportsBuildOnSave(IrisScriptIds.NgCenterBuilder));
		Assert.IsFalse(IrisScriptBuilderFactory.SupportsBuildOnSave(IrisScriptIds.Tr4ScriptBuilder));
	}
}
