using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The setup that the tests of the image slot store share: the generated templates, a store over them, a recycler that records, and the changer that edits the script files.
/// </summary>
public abstract class ImageSlotStoreTestBase
{
	private GameWorkspace? _game;

	internal GameWorkspace Game => _game ?? throw new InvalidOperationException("The test has no workspace.");

	internal FakeRecycler Recycler { get; private set; } = null!;

	internal ImageSlotStore Store { get; private set; } = null!;

	internal IScriptReferenceChanger Scripts { get; set; } = new FileScriptReferenceChanger();

	[TestInitialize]
	public void CreateWorkspace()
	{
		_game = new GameWorkspace();
		Recycler = new FakeRecycler();
		Store = new ImageSlotStore(_game.Resources, Recycler);
		Scripts = new FileScriptReferenceChanger();
	}

	[TestCleanup]
	public void DeleteWorkspace()
		=> _game?.Dispose();

	internal static ImageSlot Slot(Project project, string id)
		=> project.Engine.Images.Find(id) ?? throw new AssertFailedException(project.Engine.Id + " has no slot " + id + ".");

	internal Task<ImageSlotState> ReadAsync(Project project, string slot)
		=> Store.ReadAsync(() => project, Slot(project, slot));

	/// <summary>Writes a file of the user outside the project and gives its path.</summary>
	internal string UserFile(string name, byte[] bytes)
	{
		string folder = Path.Combine(Game.Workspace.Root, "user files");

		_ = Directory.CreateDirectory(folder);

		string path = Path.Combine(folder, name);

		File.WriteAllBytes(path, bytes);

		return path;
	}

	/// <summary>Checks a picture of the user, applies the fixes that it offers, and uses it.</summary>
	internal async Task<ImageChange> UseAsync(Project project, string slotId, string name, byte[] bytes)
	{
		ImageSlot slot = Slot(project, slotId);
		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, UserFile(name, bytes));

		return await Store.UseAsync(() => project, slot, candidate.ApplyDefaultFixes(), Scripts);
	}

	internal static byte[] Bytes(string path)
		=> File.ReadAllBytes(path);

	internal static ImageInfo Info(byte[] picture)
		=> ImageInspector.Inspect(new ImageDecoder().Decode(picture));

	internal static RasterImage Pixels(byte[] picture)
		=> new ImageDecoder().Decode(picture).Pixels;
}
