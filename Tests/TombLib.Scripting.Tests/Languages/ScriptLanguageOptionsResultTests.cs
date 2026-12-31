using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Tests.Languages;

[TestClass]
public class ScriptLanguageOptionsResultTests
{
	[TestMethod]
	public void Success_HasTheOptionsAndNoIssues()
	{
		var options = new object();

		ScriptLanguageOptionsResult result = ScriptLanguageOptionsResult.Success(options);

		Assert.IsTrue(result.Succeeded);
		Assert.AreSame(options, result.Options);
		Assert.AreEqual(0, result.Issues.Count);
	}

	[TestMethod]
	public void Failure_HasTheIssuesAndNoOptions()
	{
		ScriptLanguageOptionsIssue[] issues = [new("tabSize", "Too large."), new("dialect", "Unknown.")];

		ScriptLanguageOptionsResult result = ScriptLanguageOptionsResult.Failure(issues);

		Assert.IsFalse(result.Succeeded);
		Assert.IsNull(result.Options);
		CollectionAssert.AreEqual(issues, result.Issues.ToArray());
	}

	[TestMethod]
	public void Failure_NoIssues_Throws()
		=> Assert.ThrowsException<ArgumentException>(() => ScriptLanguageOptionsResult.Failure([]));

	[TestMethod]
	public void Succeeded_TellsTheCompilerThatOptionsIsSet()
	{
		PropertyInfo? succeeded = typeof(ScriptLanguageOptionsResult).GetProperty(nameof(ScriptLanguageOptionsResult.Succeeded));
		var attribute = succeeded?.GetCustomAttribute<MemberNotNullWhenAttribute>();

		Assert.IsNotNull(attribute);
		Assert.IsTrue(attribute.ReturnValue);
		CollectionAssert.AreEqual(new[] { nameof(ScriptLanguageOptionsResult.Options) }, attribute.Members);
	}

	[TestMethod]
	public void SuccessAndFailure_AreMutuallyExclusive()
	{
		ScriptLanguageOptionsResult[] results =
		[
			ScriptLanguageOptionsResult.Success(new object()),
			ScriptLanguageOptionsResult.Failure([new("option", "Wrong.")])
		];

		foreach (ScriptLanguageOptionsResult result in results)
			Assert.AreEqual(result.Succeeded, result.Options is not null && result.Issues.Count == 0);
	}
}
