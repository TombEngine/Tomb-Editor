using Nickelony.Toolkit.AtomicFiles;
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
	public void AWriteWhosePublishTheFileLibraryCouldNotConfirm_IsBlocked()
	{
		// The path of the library: the result throws the exception, whatever the cause that the publish raised (here an error that names no Win32 code).
		AtomicWriteException unknown = MakeException(AtomicWriteOutcome.PublishStateUnknown, new IOException("publish ended in an unknown state"));
		AtomicWriteException withoutCause = MakeException(AtomicWriteOutcome.PublishStateUnknown, cause: null);

		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(unknown));
		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(withoutCause));
		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(new InvalidOperationException("outer", unknown)), "The exception is found inside a wrapper.");
	}

	[TestMethod]
	public void ARejectedOrFailedWriteOfTheFileLibrary_IsNotBlocked()
	{
		AtomicWriteException rejected = MakeException(AtomicWriteOutcome.Rejected, new InvalidOperationException("declined"));
		AtomicWriteException unknownOutcome = MakeException(AtomicWriteOutcome.Unknown, cause: null);
		var failed = new IOException("The file 'x' was not written (Failed).", new IOException("moved"));

		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(rejected));
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(unknownOutcome));
		Assert.IsFalse(BlockedFileClassifier.IsBlockedByAnotherProgram(failed));
	}

	[TestMethod]
	public void ARejectedWriteWhoseCauseIsABlockingError_IsStillBlocked()
	{
		AtomicWriteException rejected = MakeException(AtomicWriteOutcome.Rejected, new IOException("virus", unchecked((int)0x800700E1)));

		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(rejected), "Only the outcome of the exception is not a sign; the cause still counts.");
	}

	[TestMethod]
	public void AWriteWhoseCauseIsABlockingError_IsBlockedWhateverTheWrapper()
	{
		var wrapped = new IOException("The file 'x' was not written (Failed).", new IOException("virus", unchecked((int)0x800700E2)));

		Assert.IsTrue(BlockedFileClassifier.IsBlockedByAnotherProgram(wrapped));
	}

	[TestMethod]
	public void AnUnconfirmedPublish_IsNotAccessDenied()
		=> Assert.IsFalse(BlockedFileClassifier.IsAccessDenied(MakeException(AtomicWriteOutcome.PublishStateUnknown, cause: null)));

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

	// The constructor of the exception is internal: the library's own path makes one, as a test of a host does.
	private static AtomicWriteException MakeException(AtomicWriteOutcome outcome, Exception? cause)
	{
		try
		{
			new AtomicWriteResult(outcome, cause, null).ThrowIfNotWritten("x.dll");
		}
		catch (AtomicWriteException exception)
		{
			return exception;
		}

		throw new InvalidOperationException("The result did not throw.");
	}
}
