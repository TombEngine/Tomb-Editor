using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

[TestClass]
public class DiskFileStampTests
{
    [TestMethod]
    public void AFileBehindALink_IsTheSameFileByBothPaths()
    {
        string folder = Directory.CreateTempSubdirectory("stamp").FullName;

        try
        {
            string file = Path.Combine(folder, "Cellar.wad2");
            string link = Path.Combine(folder, "Short.wad2");

            File.WriteAllText(file, "first");

            try
            {
                File.CreateSymbolicLink(link, file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Assert.Inconclusive("Links cannot be made here: " + exception.Message);
            }

            if (File.ResolveLinkTarget(link, true) is null)
                Assert.Inconclusive("Links are not told apart here.");

            Assert.IsFalse(DiskFileStamp.IsChanged(link, DiskFileStamp.Read(file)));
            Assert.IsFalse(DiskFileStamp.IsChanged(file, DiskFileStamp.Read(link)));

            DiskFileStamp known = DiskFileStamp.Read(link);

            File.WriteAllText(file, "something else");
            Assert.IsTrue(DiskFileStamp.IsChanged(link, known));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
