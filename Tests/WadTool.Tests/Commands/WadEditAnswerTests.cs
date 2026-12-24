using System.IO;
using WadTool.Commands;

namespace WadTool.Tests.Commands;

/// <summary>
/// A command that changes the destination wad says in its answer that the file does not hold the change yet, because Tomb Editor reads the file. A read, and a command that leaves the wad as
/// its file has it, say nothing.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadEditAnswerTests : WadCommandTestBase
{
    private static readonly WadObjectIdArgument s_static = new(WadObjectIdArgument.Static, 5);

    [TestMethod]
    public void AChangeSaysThatItIsNotInTheFile_UntilTheWadIsSaved()
    {
        string file = Path.Combine(Path.GetTempPath(), "wad-edit-" + Guid.NewGuid().ToString("N") + ".wad2");

        try
        {
            StringAssert.Contains(SetBox(100).NotSaved, WadToolCommandIds.WadSave);
            Assert.IsNull(Get<ObjectDetails>(WadToolCommandIds.ObjectGet, new ObjectArguments(s_static)).NotSaved, "A read changes nothing.");

            _ = Get<WadFileResult>(WadToolCommandIds.WadSave, new SaveWadArguments(file));

            Assert.IsNull(SetBox(100).NotSaved, "The static has the box already, so the file is up to date.");
            Assert.IsNotNull(SetBox(200).NotSaved);
            Assert.IsNotNull(Get<ConversionResult>(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([s_static])).NotSaved);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private ObjectDetails SetBox(int size)
        => Get<ObjectDetails>(WadToolCommandIds.StaticSetProperties, new SetStaticPropertiesArguments(s_static, CollisionBox: new BoxValue(0, 0, 0, size, size, size)));
}
