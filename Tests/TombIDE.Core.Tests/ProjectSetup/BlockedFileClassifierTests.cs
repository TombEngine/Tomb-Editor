using TombIDE.Core.ProjectSetup;

namespace TombIDE.Core.Tests.ProjectSetup;

/// <summary>
/// <see cref="BlockedFileClassifier"/> (round 4, F51): which failures of the install mean that another program, usually an antivirus, held, blocked or removed a file.
/// </summary>
[TestClass]
public class BlockedFileClassifierTests
{
	[TestMethod]
	[DataRow(unchecked((int)0x800700E1), DisplayName = "ERROR_VIRUS_INFECTED")]
	[DataRow(unchecked((int)0x800700E2), DisplayName = "ERROR_VIRUS_DELETED")]
	[DataRow(unchecked((int)0x80070020), DisplayName = "sharing violation")]
	[DataRow(unchecked((int)0x80070021), DisplayName = "lock violation")]
	[DataRow(unchecked((int)0x80070005), DisplayName = "access denied")]
	public void AnIOExceptionOfAProgramThatHoldsOrRemovesAFile_IsBlocked(int hResult)
		=> Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(new IOException("a file", hResult)));

	[TestMethod]
	public void AnUnauthorizedAccess_IsBlocked()
		=> Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(new UnauthorizedAccessException("denied")));

	[TestMethod]
	public void TheCauseInsideAWrapperOrAnAggregate_IsFound()
	{
		var wrapped = new InvalidOperationException("outer", new IOException("virus", unchecked((int)0x800700E1)));
		var aggregate = new AggregateException(new InvalidOperationException("a"), new UnauthorizedAccessException("b"));

		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(wrapped));
		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(aggregate));
	}

	[TestMethod]
	public void AMoveIntoPlaceThatTheFileLibraryCannotConfirm_IsBlocked()
	{
		// Version 83.5 of the library throws a plain IOException around the real failure; the next version has a type of its own for it.
		var unconfirmed = new IOException("The file 'x' may or may not hold the new content", new IOException("moved"));

		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(unconfirmed));
	}

	[TestMethod]
	public void ADiskThatIsFullOrAPathThatIsTooLongOrABadArchive_IsNot()
	{
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(new IOException("There is not enough space on the disk.", unchecked((int)0x80070070))));
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(new PathTooLongException("long")));
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(new FileNotFoundException("gone")));
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(new InvalidDataException("not a zip file")));
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(new InvalidOperationException("other")));
	}
}
