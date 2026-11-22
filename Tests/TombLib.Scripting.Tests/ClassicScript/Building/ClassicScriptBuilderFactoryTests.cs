using TombLib.Scripting.Building;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;

namespace TombLib.Scripting.Tests.ClassicScript.Building;

[TestClass]
public class ClassicScriptBuilderFactoryTests
{
	[TestMethod]
	public void Create_NgScripterBuilder_IsTheDefaultForTrng()
	{
		using var project = new NgProjectFixture();
		var factory = new ClassicScriptBuilderFactory(() => new ClassicScriptBuildSettings());

		Assert.AreEqual(ClassicScriptIds.NgScripterBuilder, factory.GetEffectiveBuilderId(ClassicScriptIds.NgScripterBuilder));
		Assert.IsInstanceOfType(factory.Create(ClassicScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgScripterBuilder));
	}

	[TestMethod]
	public void Create_NgCenterOption_SelectsTheNgCenterBuilderForTheNgScripterBinding()
	{
		using var project = new NgProjectFixture();
		var factory = new ClassicScriptBuilderFactory(() => new ClassicScriptBuildSettings(UseNgCenter: true));

		Assert.AreEqual(ClassicScriptIds.NgCenterBuilder, factory.GetEffectiveBuilderId(ClassicScriptIds.NgScripterBuilder));
		Assert.IsInstanceOfType(factory.Create(ClassicScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgCenterBuilder));
	}

	[TestMethod]
	public void Create_FollowsTheOptionEachTimeItIsAsked()
	{
		using var project = new NgProjectFixture();
		var settings = new ClassicScriptBuildSettings();
		var factory = new ClassicScriptBuilderFactory(() => settings);

		Assert.IsInstanceOfType(factory.Create(ClassicScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgScripterBuilder));

		settings = settings with { UseNgCenter = true };

		Assert.IsInstanceOfType(factory.Create(ClassicScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgCenterBuilder));

		settings = settings with { UseNgCenter = false };

		Assert.IsInstanceOfType(factory.Create(ClassicScriptIds.NgScripterBuilder, project.CreateWorkspace()), typeof(NgScripterBuilder));
	}

	[TestMethod]
	public void Create_Tr4Builder_IgnoresTheNgCenterOption()
	{
		using var project = new NgProjectFixture();
		var factory = new ClassicScriptBuilderFactory(() => new ClassicScriptBuildSettings(UseNgCenter: true));

		Assert.AreEqual(ClassicScriptIds.Tr4ScriptBuilder, factory.GetEffectiveBuilderId(ClassicScriptIds.Tr4ScriptBuilder));
		Assert.IsInstanceOfType(factory.Create(ClassicScriptIds.Tr4ScriptBuilder, project.CreateWorkspace()), typeof(Tr4ScriptBuilder));
	}

	[TestMethod]
	public void Create_ExplicitNgCenterBinding_IsNgCenterWithoutTheOption()
	{
		using var project = new NgProjectFixture();
		var factory = new ClassicScriptBuilderFactory(() => new ClassicScriptBuildSettings());

		Assert.IsInstanceOfType(factory.Create(ClassicScriptIds.NgCenterBuilder, project.CreateWorkspace()), typeof(NgCenterBuilder));
	}

	[TestMethod]
	public void Create_UnknownBuilder_ReturnsNull()
	{
		using var project = new NgProjectFixture();
		var factory = new ClassicScriptBuilderFactory(() => new ClassicScriptBuildSettings());

		Assert.IsNull(factory.Create(new ScriptBuilderId("gameFlow3"), project.CreateWorkspace()));
	}

	[TestMethod]
	public void CanBuildOnSave_IsUnavailableWhileNgCenterIsSelected()
	{
		var settings = new ClassicScriptBuildSettings();
		var factory = new ClassicScriptBuilderFactory(() => settings);

		Assert.IsTrue(factory.CanBuildOnSave(ClassicScriptIds.NgScripterBuilder));

		settings = settings with { UseNgCenter = true };

		Assert.IsFalse(factory.CanBuildOnSave(ClassicScriptIds.NgScripterBuilder));
	}

	[TestMethod]
	public void SupportsBuildOnSave_OnlyTheInProcessBuilderDoes()
	{
		Assert.IsTrue(ClassicScriptBuilderFactory.SupportsBuildOnSave(ClassicScriptIds.NgScripterBuilder));
		Assert.IsFalse(ClassicScriptBuilderFactory.SupportsBuildOnSave(ClassicScriptIds.NgCenterBuilder));
		Assert.IsFalse(ClassicScriptBuilderFactory.SupportsBuildOnSave(ClassicScriptIds.Tr4ScriptBuilder));
	}
}
