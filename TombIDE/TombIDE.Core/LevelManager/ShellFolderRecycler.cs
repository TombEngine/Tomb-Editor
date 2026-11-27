using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The recycle bin of Windows, through the shell's <c>IFileOperation</c> with no user interface at all. An item that the shell would delete for good instead of recycling it (a network
/// share, a drive without a recycle bin, an item too large for it) is not deleted: the operation is stopped and an <see cref="IOException"/> says why. What the user sees is the
/// business of the user interface.
/// </summary>
public sealed class ShellFolderRecycler : IFolderRecycler
{
	// FOF_NO_UI (FOF_SILENT | FOF_NOCONFIRMATION | FOF_NOCONFIRMMKDIR | FOF_NOERRORUI), FOF_ALLOWUNDO for the recycle bin, and FOFX_EARLYFAILURE to stop at the first error.
	private const uint OperationFlags = 0x0614 | 0x0040 | 0x00100000;

	// TSF_DELETE_RECYCLE_IF_POSSIBLE: the shell sets it for an item that it is going to recycle and leaves it out for one that it is going to delete for good.
	private const uint RecycleIfPossible = 0x80;

	private const int Aborted = unchecked((int)0x80004004);

	/// <inheritdoc/>
	public void Recycle(string folder)
	{
		string path = Path.GetFullPath(folder);

		if (!Directory.Exists(path))
			throw new DirectoryNotFoundException("The folder " + path + " is not there.");

		RunOnShellThread(path);
	}

	/// <inheritdoc/>
	public void RecycleFile(string file)
	{
		string path = Path.GetFullPath(file);

		if (!File.Exists(path))
			throw new FileNotFoundException("The file " + path + " is not there.", path);

		RunOnShellThread(path);
	}

	// The file operations of the shell are apartment-threaded objects; the callers are worker threads of the thread pool.
	private static void RunOnShellThread(string path)
	{
		Exception? failure = null;

		var thread = new Thread(() =>
		{
			try
			{
				MoveToRecycleBin(path);
			}
			catch (Exception exception)
			{
				failure = exception;
			}
		})
		{
			IsBackground = true,
			Name = "Recycle bin"
		};

		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join();

		if (failure is not null)
			ExceptionDispatchInfo.Throw(failure);
	}

	private static void MoveToRecycleBin(string path)
	{
		var operation = (IFileOperation)new FileOperation();
		var sink = new RecycleOnlySink();

		try
		{
			operation.SetOperationFlags(OperationFlags);
			operation.Advise(sink, out uint cookie);

			Guid shellItemId = typeof(IShellItem).GUID;
			SHCreateItemFromParsingName(path, IntPtr.Zero, ref shellItemId, out IShellItem item);

			try
			{
				operation.DeleteItem(item, null);

				int result = operation.PerformOperations();
				bool aborted = operation.GetAnyOperationsAborted();

				operation.Unadvise(cookie);

				if (sink.WouldDeletePermanently)
					throw new IOException(path + " cannot be moved into the recycle bin of its drive, so it was left as it is.");

				int error = Math.Min(result, sink.DeleteResult);

				if (error < 0 || aborted)
					throw new IOException(path + " could not be moved into the recycle bin (0x" + error.ToString("X8") + ").", error < 0 ? Marshal.GetExceptionForHR(error) : null);
			}
			finally
			{
				_ = Marshal.ReleaseComObject(item);
			}
		}
		finally
		{
			_ = Marshal.ReleaseComObject(operation);
		}

		if (File.Exists(path) || Directory.Exists(path))
			throw new IOException(path + " is still there after it was moved into the recycle bin.");
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
	private static extern void SHCreateItemFromParsingName(string path, IntPtr bindContext, ref Guid interfaceId, out IShellItem item);

	// Stops the operation before the shell deletes an item that it cannot recycle, and keeps the error of a delete that failed.
	[ComVisible(true)]
	private sealed class RecycleOnlySink : IFileOperationProgressSink
	{
		public bool WouldDeletePermanently { get; private set; }

		public int DeleteResult { get; private set; }

		public int PreDeleteItem(uint flags, IntPtr item)
		{
			if ((flags & RecycleIfPossible) != 0)
				return 0;

			WouldDeletePermanently = true;

			return Aborted;
		}

		public int PostDeleteItem(uint flags, IntPtr item, int result, IntPtr newlyCreated)
		{
			if (result < 0 && result != Aborted)
				DeleteResult = result;

			return 0;
		}

		public int StartOperations() => 0;

		public int FinishOperations(int result) => 0;

		public int PreRenameItem(uint flags, IntPtr item, IntPtr newName) => 0;

		public int PostRenameItem(uint flags, IntPtr item, IntPtr newName, int result, IntPtr newlyCreated) => 0;

		public int PreMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName) => 0;

		public int PostMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName, int result, IntPtr newlyCreated) => 0;

		public int PreCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName) => 0;

		public int PostCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName, int result, IntPtr newlyCreated) => 0;

		public int PreNewItem(uint flags, IntPtr destination, IntPtr newName) => 0;

		public int PostNewItem(uint flags, IntPtr destination, IntPtr newName, IntPtr templateName, uint attributes, int result, IntPtr newItem) => 0;

		public int UpdateProgress(uint workTotal, uint workSoFar) => 0;

		public int ResetTimer() => 0;

		public int PauseTimer() => 0;

		public int ResumeTimer() => 0;
	}

	[ComImport]
	[Guid("3ad05575-8857-4850-9277-11b85bdb8e09")]
	private class FileOperation { }

	[ComImport]
	[Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellItem { }

	// The members are in the order of the interface table in shobjidl_core.h; the ones that are not called keep their slots.
	[ComImport]
	[Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IFileOperation
	{
		void Advise(IFileOperationProgressSink sink, out uint cookie);

		void Unadvise(uint cookie);

		void SetOperationFlags(uint flags);

		void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);

		void SetProgressDialog(IntPtr dialog);

		void SetProperties(IntPtr properties);

		void SetOwnerWindow(IntPtr owner);

		void ApplyPropertiesToItem(IShellItem item);

		void ApplyPropertiesToItems([MarshalAs(UnmanagedType.IUnknown)] object items);

		void RenameItem(IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string newName, IFileOperationProgressSink? sink);

		void RenameItems([MarshalAs(UnmanagedType.IUnknown)] object items, [MarshalAs(UnmanagedType.LPWStr)] string newName);

		void MoveItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName, IFileOperationProgressSink? sink);

		void MoveItems([MarshalAs(UnmanagedType.IUnknown)] object items, IShellItem destination);

		void CopyItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string? copyName, IFileOperationProgressSink? sink);

		void CopyItems([MarshalAs(UnmanagedType.IUnknown)] object items, IShellItem destination);

		void DeleteItem(IShellItem item, IFileOperationProgressSink? sink);

		void DeleteItems([MarshalAs(UnmanagedType.IUnknown)] object items);

		void NewItem(IShellItem destination, uint attributes, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string? templateName, IFileOperationProgressSink? sink);

		[PreserveSig]
		int PerformOperations();

		[return: MarshalAs(UnmanagedType.Bool)]
		bool GetAnyOperationsAborted();
	}

	[ComImport]
	[Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IFileOperationProgressSink
	{
		[PreserveSig]
		int StartOperations();

		[PreserveSig]
		int FinishOperations(int result);

		[PreserveSig]
		int PreRenameItem(uint flags, IntPtr item, IntPtr newName);

		[PreserveSig]
		int PostRenameItem(uint flags, IntPtr item, IntPtr newName, int result, IntPtr newlyCreated);

		[PreserveSig]
		int PreMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName);

		[PreserveSig]
		int PostMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName, int result, IntPtr newlyCreated);

		[PreserveSig]
		int PreCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName);

		[PreserveSig]
		int PostCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr newName, int result, IntPtr newlyCreated);

		[PreserveSig]
		int PreDeleteItem(uint flags, IntPtr item);

		[PreserveSig]
		int PostDeleteItem(uint flags, IntPtr item, int result, IntPtr newlyCreated);

		[PreserveSig]
		int PreNewItem(uint flags, IntPtr destination, IntPtr newName);

		[PreserveSig]
		int PostNewItem(uint flags, IntPtr destination, IntPtr newName, IntPtr templateName, uint attributes, int result, IntPtr newItem);

		[PreserveSig]
		int UpdateProgress(uint workTotal, uint workSoFar);

		[PreserveSig]
		int ResetTimer();

		[PreserveSig]
		int PauseTimer();

		[PreserveSig]
		int ResumeTimer();
	}
}
