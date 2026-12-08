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
	public void ARejectedOrFailedWriteOfTheFileLibrary_IsNotBlocked()
	{
		// Version 83.5 of the library throws the same plain IOException around the cause for a rejected write, a failed one and one that it cannot confirm: the shape alone says nothing.
		var rejected = new IOException("The file 'x' was not written because its precondition declined the write.", new InvalidOperationException("declined"));
		var failed = new IOException("The file 'x' was not written (Failed).", new IOException("moved"));

		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(rejected));
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(failed));
	}

	[TestMethod]
	public void AWriteWhoseCauseIsABlockingError_IsBlockedWhateverTheWrapper()
	{
		var wrapped = new IOException("The file 'x' was not written (Failed).", new IOException("virus", unchecked((int)0x800700E2)));

		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(wrapped));
	}

	[TestMethod]
	public void OnlyAccessDeniedIsAccessDenied()
	{
		Assert.IsTrue(BlockedFileClassifier.IsAccessDenied(new UnauthorizedAccessException("denied")));
		Assert.IsTrue(BlockedFileClassifier.IsAccessDenied(new IOException("denied", unchecked((int)0x80070005))));
		Assert.IsFalse(BlockedFileClassifier.IsAccessDenied(new IOException("virus", unchecked((int)0x800700E1))));
		Assert.IsFalse(BlockedFileClassifier.IsAccessDenied(new IOException("sharing", unchecked((int)0x80070020))));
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
