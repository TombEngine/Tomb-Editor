using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The reference group plumbing (plan T18, 2.6): the code group, creating and reusing the reference group, the memory of its side, and keeping
/// code tabs and reference tabs apart.
/// </summary>
[TestClass]
public class ReferenceGroupTests
{
	private static ReferenceTabContent Content(string title)
		=> new(new TextBlock { Text = title }, title);

	private static Nickelony.Toolkit.LocalPaths.DocumentUri Uri(string key)
		=> ReferenceUri.Create("Mnemonic Constants", key);

	[TestMethod]
	public void TheFirstLookupOpensAGroupBesideTheCodeAndLeavesTheFocusThere() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		EditorTab code = documents.Layout.ActiveTab!;

		Assert.IsNull(references.ReferenceGroup);

		EditorTab reference = references.Open(Uri("ENEMY_DAMAGE"), Content("ENEMY_DAMAGE"));

		Assert.AreEqual(2, documents.Layout.Groups.Count);
		Assert.AreSame(reference.Group, references.ReferenceGroup);
		Assert.AreNotSame(references.CodeGroup, references.ReferenceGroup);
		Assert.IsTrue(reference.IsPreview, "A reference is a preview tab until the user keeps it.");
		Assert.AreSame(code, documents.Layout.ActiveTab, "The focus stays in the code.");
		Assert.AreEqual(EditorSplitDirection.Right, references.Side);
		Assert.AreEqual("ENEMY_DAMAGE", DocumentSession.GetTitle(reference));
		Assert.IsNotNull(DocumentSession.GetContent(reference));
	});

	[TestMethod]
	public void ALaterLookupReusesTheGroupAndReplacesThePreviewTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();

		EditorTab first = references.Open(Uri("ONE"), Content("ONE"));
		EditorGroup group = references.ReferenceGroup!;
		EditorTab second = references.Open(Uri("TWO"), Content("TWO"));

		Assert.AreSame(group, references.ReferenceGroup);
		Assert.AreSame(group, second.Group);
		Assert.IsFalse(first.IsOpen, "The preview tab was replaced.");
		CollectionAssert.AreEqual(new[] { "TWO" }, group.Tabs.Select(DocumentSession.GetTitle).ToArray());
		Assert.AreEqual(2, documents.Layout.Groups.Count);

		// The tab of the group is the one that is shown, and a kept reference stays beside the next lookup.
		documents.Layout.KeepOpen(second);

		EditorTab third = references.Open(Uri("THREE"), Content("THREE"));

		Assert.IsTrue(second.IsOpen);
		CollectionAssert.AreEqual(new[] { "TWO", "THREE" }, group.Tabs.Select(DocumentSession.GetTitle).ToArray());
		Assert.AreSame(third, group.ActiveTab);
	});

	[TestMethod]
	public void ALookupNeverReplacesACodeTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();

		// The user is looking through results: the notes are a preview tab of the code group.
		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.Root, "Notes.txt")), new NavigationOptions(Preview: true));

		EditorTab notes = documents.Layout.ActiveTab!;

		Assert.IsTrue(notes.IsPreview);

		_ = references.Open(Uri("A"), Content("A"));

		Assert.IsTrue(notes.IsOpen, "The preview tab of the code is still there.");
		Assert.IsTrue(notes.IsPreview, "It stays a preview tab: the reference took a group of its own.");
		Assert.AreSame(references.CodeGroup, notes.Group);
	});

	[TestMethod]
	public void OpeningAFileWhileTheReferenceGroupIsActiveLandsInTheCodeGroup() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		EditorGroup code = references.CodeGroup;

		EditorTab reference = references.Open(Uri("A"), Content("A"));

		documents.Layout.Activate(reference);

		Assert.AreSame(reference.Group, documents.Layout.ActiveGroup, "The reference group is the active group.");
		Assert.AreSame(code, references.CodeGroup, "The code group stays the code group while it is not active.");

		EditorTab? opened = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		Assert.AreSame(code, opened!.Group, "The file opened in the code group.");
		Assert.IsFalse(references.ReferenceGroup!.Tabs.Any(static tab => tab.Tag is not ReferenceTabContent));
	});

	[TestMethod]
	public void TheGroupClosesWithItsLastTabAndTheClosingAsksNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();

		EditorTab reference = references.Open(Uri("A"), Content("A"));

		Assert.AreEqual(2, documents.Layout.Groups.Count);

		// The closer never asks about a reference: it has no entry in the document store, so the message box service is never used.
		EditorTabCloseResult closed = await documents.Closer.CloseAsync(reference);

		Assert.IsTrue(closed.Succeeded);
		Assert.IsNull(references.ReferenceGroup);
		Assert.AreEqual(1, documents.Layout.Groups.Count);
	});

	[TestMethod]
	public void CodeTabsAndReferenceTabsNeverMixInAGroup() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		EditorTab code = documents.Layout.ActiveTab!;
		EditorTab notes = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		EditorTab reference = references.Open(Uri("A"), Content("A"));

		// A code tab is dragged into the reference group: it goes back to the code group.
		documents.Layout.Move(notes, reference.Group!);

		Assert.AreSame(references.CodeGroup, notes.Group);
		Assert.IsTrue(reference.Group!.Tabs.All(static tab => tab.Tag is ReferenceTabContent));

		// A reference tab is dragged into the code group: it goes to the reference group.
		documents.Layout.Move(reference, references.CodeGroup);

		Assert.AreSame(references.ReferenceGroup, reference.Group);
		Assert.IsTrue(references.CodeGroup.Tabs.All(static tab => tab.Tag is not ReferenceTabContent));
		Assert.IsTrue(code.IsOpen);
	});

	[TestMethod]
	public void TheSideIsRememberedAndComesBackAfterARestart() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();

		var documents = first.Services.GetRequiredService<DocumentSession>();
		var references = first.Services.GetRequiredService<ReferenceGroupService>();

		EditorTab reference = references.Open(Uri("A"), Content("A"));

		// The user drags the group to the left of the code.
		documents.Layout.MoveGroup(reference.Group!, references.CodeGroup, EditorSplitDirection.Left);

		Assert.AreEqual(EditorSplitDirection.Left, references.Side);

		// A reference closes and the next lookup opens on the same side.
		_ = await documents.Closer.CloseAsync(reference);

		EditorTab again = references.Open(Uri("B"), Content("B"));

		Assert.AreEqual(0, again.Group!.Parent!.Children.ToList().IndexOf(again.Group), "The group stands left of the code.");

		string root = await first.StopAsync();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		Assert.AreEqual(EditorSplitDirection.Left, second.Services.GetRequiredService<ReferenceGroupService>().Side);
		Assert.IsFalse(File.ReadAllText(Path.Combine(root, ".tide", "state", "tabs.json")).Contains("reference", StringComparison.OrdinalIgnoreCase), "A reference tab is not a file tab and is not saved as one.");
	});

	[TestMethod]
	public void TheUriOfAReferenceEncodesItsPartsAndRefusesBlanks()
	{
		var uri = ReferenceUri.Create(@"Old Commands\List", "A B/C");

		Assert.IsTrue(ReferenceUri.IsReference(uri));
		StringAssert.StartsWith(uri.ToString(), "reference:Old%20Commands%5CList/");
		Assert.IsFalse(uri.ToString().Contains(' ', StringComparison.Ordinal));
		Assert.IsFalse(ReferenceUri.IsReference(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(@"C:\x.txt")));
		Assert.ThrowsException<ArgumentException>(() => ReferenceUri.Create(" ", "k"));
	}
}
