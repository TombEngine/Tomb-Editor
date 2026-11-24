using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Forms;
using TombIDE.Hosting;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// How the main form of TombIDE closes and restarts (plan T40, phase 5 review findings 1, 2 and 11): the real WinForms dialog mechanics, with the
/// gate that the form uses. A modal form resets its dialog result when it cancels the first close, which turned "Back to start" into an exit.
/// </summary>
[TestClass]
public class MainFormCloseTests
{
	private static T OnStaThread<T>(Func<T> body)
	{
		T result = default!;
		Exception? failure = null;

		var thread = new Thread(() =>
		{
			SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

			try
			{
				result = body();
			}
			catch (Exception exception)
			{
				failure = exception;
			}
		});

		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();

		Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "The form did not close.");

		if (failure is not null)
			throw new AssertFailedException("The scenario failed: " + failure, failure);

		return result;
	}

	// Shows a modal gated form, runs the scenario once it is visible, and returns what the dialog ended with. A scenario that fails ends the dialog and
	// fails the test, instead of leaving an unhandled exception of the form thread (a WinForms dialog) open.
	private static DialogResult ShowDialog(FormSpec spec, Func<GateForm, Task> scenario)
		=> OnStaThread(() =>
		{
			Exception? failure = null;
			var form = new GateForm(spec);

			form.Shown += (_, _) => form.BeginInvoke(async () =>
			{
				try
				{
					await scenario(form);
				}
				catch (Exception exception)
				{
					failure = exception;
					form.Bypass = true;
					form.DialogResult = DialogResult.Abort;
				}
			});

			DialogResult result = form.ShowDialog();

			form.Dispose();

			if (failure is not null)
				throw failure;

			return result;
		});

	private static DialogResult ShowDialog(FormSpec spec, Action<GateForm> scenario)
		=> ShowDialog(spec, f =>
		{
			scenario(f);

			return Task.CompletedTask;
		});

	[TestMethod]
	public void BackToStart_EndsTheDialogWithOk_AfterTheStudioStopped()
	{
		var form = new FormSpec();

		// The side bar sets the result; the form cancels the first close, and the result must survive that.
		DialogResult result = ShowDialog(form, f => f.DialogResult = DialogResult.OK);

		Assert.AreEqual(DialogResult.OK, result, "Back to start must not turn into an exit.");
		CollectionAssert.AreEqual(new[] { "confirm", "stop" }, form.Log);
	}

	[TestMethod]
	public void TheExitButton_EndsTheDialogWithCancel()
	{
		var form = new FormSpec();

		DialogResult result = ShowDialog(form, f => f.DialogResult = DialogResult.Cancel);

		Assert.AreEqual(DialogResult.Cancel, result);
		CollectionAssert.AreEqual(new[] { "confirm", "stop" }, form.Log);
	}

	[TestMethod]
	public void ClosingTheWindow_EndsTheDialogWithCancel()
	{
		var form = new FormSpec();

		DialogResult result = ShowDialog(form, f => f.Close());

		Assert.AreEqual(DialogResult.Cancel, result);
		CollectionAssert.AreEqual(new[] { "confirm", "stop" }, form.Log);
	}

	[TestMethod]
	public void ARefusedQuestion_KeepsTheFormOpen_AndTheNextCloseCarriesItsOwnResult()
	{
		int asked = 0;
		GateForm? opened = null;

		var form = new FormSpec(confirm: () =>
		{
			// The first question is answered with Cancel; the form stays open, and the user chooses Back to start again.
			if (++asked == 1)
			{
				opened!.BeginInvoke(() => opened.DialogResult = DialogResult.OK);

				return Task.FromResult(false);
			}

			return Task.FromResult(true);
		});

		DialogResult result = ShowDialog(form, f =>
		{
			opened = f;
			f.Close();
		});

		Assert.AreEqual(2, asked);
		Assert.AreEqual(DialogResult.OK, result, "The result of the close that succeeded is the one that counts.");
		CollectionAssert.AreEqual(new[] { "confirm", "confirm", "stop" }, form.Log, "The studio stops once, after the question was agreed.");
	}

	[TestMethod]
	public void ACloseWhileTheQuestionIsOpen_IsIgnored_AndTheFirstResultIsKept()
	{
		int asked = 0;
		var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

		var form = new FormSpec(confirm: () =>
		{
			asked++;

			return answer.Task;
		});

		DialogResult result = ShowDialog(form, f =>
		{
			f.DialogResult = DialogResult.OK;

			// The user clicks the close button while the prompt is open.
			f.BeginInvoke(() =>
			{
				f.Close();
				answer.SetResult(true);
			});
		});

		Assert.AreEqual(1, asked);
		Assert.AreEqual(DialogResult.OK, result);
	}

	[TestMethod]
	public void ARestartThatStopsTheStudio_RunsItsStop_BeforeTheDialogEnds()
	{
		var form = new FormSpec();
		var order = new List<string>();

		DialogResult result = ShowDialog(form, async f =>
		{
			// The restart after a change of the project paths: the question, the stop, then the end of the dialog with Retry. Application.Exit would end the
			// dialog without a close, and nothing would have stopped.
			Assert.IsTrue(await f.Gate.ConfirmAsync());
			await f.Gate.StopAsync();
			order.Add("paths changed");
			f.Gate.Finish(DialogResult.Retry);
		});

		order.Add("dialog ended");

		Assert.AreEqual(DialogResult.Retry, result);
		CollectionAssert.AreEqual(new[] { "confirm", "stop" }, form.Log);
		CollectionAssert.AreEqual(new[] { "paths changed", "dialog ended" }, order);
	}

	[TestMethod]
	public void ARestartThatIsCancelledAtTheQuestion_StopsNothing_AndAllowsAnotherClose()
	{
		bool agree = false;
		var form = new FormSpec(confirm: () => Task.FromResult(agree));

		DialogResult result = ShowDialog(form, async f =>
		{
			Assert.IsFalse(await f.Gate.ConfirmAsync(), "The user cancelled the question.");
			CollectionAssert.AreEqual(Array.Empty<string>(), f.Log.Where(static entry => entry == "stop").ToArray());

			// The form can still be closed normally afterwards.
			agree = true;
			f.Close();
		});

		Assert.AreEqual(DialogResult.Cancel, result);
		Assert.AreEqual(1, form.Log.Count(static entry => entry == "stop"));
	}

	[TestMethod]
	public void AQuestionThatFails_CountsAsARefusal_AndAStopThatFailsStillCloses()
	{
		var stopFails = new FormSpec(stop: () => throw new InvalidOperationException("The studio did not stop."));

		OnStaThread(() =>
		{
			var refused = new GateForm(new FormSpec(confirm: () => throw new InvalidOperationException("The prompt failed.")));

			Assert.IsFalse(refused.Gate.ConfirmAsync().GetAwaiter().GetResult());
			refused.Dispose();

			return 0;
		});

		DialogResult result = ShowDialog(stopFails, f => f.DialogResult = DialogResult.OK);

		Assert.AreEqual(DialogResult.OK, result, "A studio that stops badly must not keep TombIDE open.");
	}

	[TestMethod]
	public void AShutdownWithNothingUnsaved_ClosesAtOnce_AndWithUnsavedWorkItIsRefusedAndAsked()
	{
		OnStaThread(() =>
		{
			var clean = new GateForm(new FormSpec(hasUnsavedWork: () => false));
			var cleanArgs = new FormClosingEventArgs(CloseReason.WindowsShutDown, cancel: false);

			Assert.IsTrue(clean.Gate.Intercept(cleanArgs));
			Assert.IsFalse(cleanArgs.Cancel, "A logoff is not held up by a prompt when nothing is at stake.");
			Assert.AreEqual(0, clean.Log.Count, "No question and no asynchronous stop: the system does not wait for one.");

			var dirty = new GateForm(new FormSpec(confirm: () => Task.FromResult(false), hasUnsavedWork: () => true));
			var dirtyArgs = new FormClosingEventArgs(CloseReason.TaskManagerClosing, cancel: false);

			Assert.IsFalse(dirty.Gate.Intercept(dirtyArgs));
			Assert.IsTrue(dirtyArgs.Cancel, "Unsaved work is never dropped by the system closing the window.");
			CollectionAssert.AreEqual(new[] { "confirm" }, dirty.Log);

			// A user's close with nothing unsaved still asks the studio (it stops it, which saves the session).
			var user = new GateForm(new FormSpec(confirm: () => Task.FromResult(false), hasUnsavedWork: () => false));
			var userArgs = new FormClosingEventArgs(CloseReason.UserClosing, cancel: false);

			Assert.IsFalse(user.Gate.Intercept(userArgs));
			Assert.IsTrue(userArgs.Cancel);

			clean.Dispose();
			dirty.Dispose();
			user.Dispose();

			return 0;
		});
	}

	[TestMethod]
	public void TheGate_ReportsAClosingWhileTheQuestionIsOpenAndAfterTheStop_ButNotAfterARefusal()
	{
		var refusal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		int asked = 0;
		GateForm? opened = null;

		var form = new FormSpec(confirm: () => ++asked == 1 ? refusal.Task : Task.FromResult(true));

		_ = ShowDialog(form, async f =>
		{
			opened = f;

			Assert.IsFalse(f.Gate.IsClosing, "An open window is not closing.");

			Task<bool> question = f.Gate.ConfirmAsync();

			Assert.IsTrue(f.Gate.IsClosing, "Work that finishes while the question is open must not start anything.");

			refusal.SetResult(false);

			Assert.IsFalse(await question);
			Assert.IsFalse(f.Gate.IsClosing, "The user refused, so the window stays.");

			f.Close();
		});

		Assert.IsTrue(opened!.Gate.IsClosing, "After the stop the window is closing for good.");
	}

	[TestMethod]
	public void TheRelaunch_StartsTheNewProcessWithTheSwitch_AndTheNewProcessWaitsForTheOldOne()
	{
		ProcessStartInfo info = ApplicationRelaunch.CreateStartInfo(@"C:\Tools\TombIDE\TombIDE.exe", @"C:\My Projects\Game\game.trproj", 4242);

		Assert.AreEqual(@"C:\Tools\TombIDE\TombIDE.exe", info.FileName);
		Assert.AreEqual(@"C:\Tools\TombIDE", info.WorkingDirectory);
		CollectionAssert.AreEqual(new[] { "--wait-for-exit", "4242", @"C:\My Projects\Game\game.trproj" }, info.ArgumentList.ToArray(), "Arguments are a list: the system quotes them.");
		CollectionAssert.AreEqual(new[] { "--wait-for-exit", "4242" }, ApplicationRelaunch.CreateStartInfo(@"C:\Tools\TombIDE\TombIDE.exe", null, 4242).ArgumentList.ToArray());

		// A folder that ends in a backslash would swallow the closing quote of a hand-quoted argument.
		Assert.AreEqual(@"C:\Games\", ApplicationRelaunch.CreateStartInfo(@"C:\Tools\TombIDE\TombIDE.exe", @"C:\Games\", 4242).ArgumentList[2]);

		// The new process removes the switch and its id before it reads its arguments, after the old process exited.
		var waited = new List<(int ProcessId, DateTime? Start, TimeSpan Timeout)>();

		string[] rest = ApplicationRelaunch.WaitForPredecessor(["--wait-for-exit", "4242", @"C:\My Projects\Game\game.trproj"], TimeSpan.FromSeconds(7), (id, start, timeout) =>
		{
			waited.Add((id, start, timeout));

			return true;
		});

		CollectionAssert.AreEqual(new[] { @"C:\My Projects\Game\game.trproj" }, rest);
		CollectionAssert.AreEqual(new (int, DateTime?, TimeSpan)[] { (4242, null, TimeSpan.FromSeconds(7)) }, waited);

		// The switch of a new process carries the start time of the old one, so an id that was reused is told apart.
		var started = new DateTime(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc);
		string[] relaunch = [.. ApplicationRelaunch.CreateStartInfo(@"C:\Tools\TombIDE\TombIDE.exe", @"C:\g.trproj", 4242, started).ArgumentList];

		waited.Clear();
		rest = ApplicationRelaunch.WaitForPredecessor(relaunch, TimeSpan.FromSeconds(7), (id, start, timeout) =>
		{
			waited.Add((id, start, timeout));

			return true;
		});

		CollectionAssert.AreEqual(new[] { @"C:\g.trproj" }, rest);
		Assert.AreEqual((4242, (DateTime?)started), (waited[0].ProcessId, waited[0].Start));

		string[] untouched = ["C:\\x.trproj"];

		Assert.AreSame(untouched, ApplicationRelaunch.WaitForPredecessor(untouched, TimeSpan.FromSeconds(7), (_, _, _) => throw new AssertFailedException("A normal start waits for nobody.")));
	}

	[TestMethod]
	public void TheNewProcess_ReallyWaitsUntilTheOldProcessExited()
	{
		using Process old = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 > nul") { CreateNoWindow = true, UseShellExecute = false })!;

		string[] rest = ApplicationRelaunch.WaitForPredecessor(["--wait-for-exit", old.Id + "@" + old.StartTime.ToUniversalTime().Ticks], TimeSpan.FromSeconds(30));

		Assert.IsTrue(old.HasExited, "The new process must not go on while the old one still runs.");
		Assert.AreEqual(0, rest.Length);

		// An id that a different process holds (another start time) is not waited for.
		using Process other = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 6 127.0.0.1 > nul") { CreateNoWindow = true, UseShellExecute = false })!;

		try
		{
			_ = ApplicationRelaunch.WaitForPredecessor(["--wait-for-exit", other.Id + "@" + other.StartTime.AddHours(-1).ToUniversalTime().Ticks], TimeSpan.FromSeconds(30));

			Assert.IsFalse(other.HasExited, "A reused id is not the old process: nothing waits for it.");
		}
		finally
		{
			other.Kill(entireProcessTree: true);
		}

		// A process that is gone counts as exited, and an unknown id does not hold the start up.
		_ = ApplicationRelaunch.WaitForPredecessor(["--wait-for-exit", old.Id.ToString()], TimeSpan.FromSeconds(1));
	}

	[TestMethod]
	public void StartingTheRelaunch_OnlyStartsWhenThereIsOne()
	{
		var started = new List<ProcessStartInfo>();

		Assert.IsFalse(ApplicationRelaunch.Start(null, info =>
		{
			started.Add(info);

			return new object();
		}));

		Assert.AreEqual(0, started.Count);

		var one = new ProcessStartInfo("x.exe");

		Assert.IsTrue(ApplicationRelaunch.Start(one, info =>
		{
			started.Add(info);

			return new object();
		}));

		CollectionAssert.AreEqual(new[] { one }, started);
	}

	// What a test wants of its form. The form itself is created on the thread that shows it: a control made on the test thread installs a WinForms
	// synchronization context there, which no message loop serves, and every later async test of the process would hang.
	private sealed class FormSpec(Func<Task<bool>>? confirm = null, Func<Task>? stop = null, Func<bool>? hasUnsavedWork = null)
	{
		public Func<Task<bool>>? Confirm { get; } = confirm;

		public Func<Task>? Stop { get; } = stop;

		public Func<bool> HasUnsavedWork { get; } = hasUnsavedWork ?? (static () => true);

		// "confirm" and "stop" in the order they ran.
		public List<string> Log { get; } = [];
	}

	private sealed class GateForm : Form
	{
		private readonly FormSpec _spec;

		public GateForm(FormSpec spec)
		{
			_spec = spec;

			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			Location = new System.Drawing.Point(-3000, -3000);
			Size = new System.Drawing.Size(200, 100);

			Gate = new AsyncCloseGate(this, ConfirmAsync, StopAsync, spec.HasUnsavedWork);
		}

		public AsyncCloseGate Gate { get; }

		public List<string> Log => _spec.Log;

		// Lets a failed scenario end the dialog without the gate.
		public bool Bypass { get; set; }

		protected override void OnClosing(CancelEventArgs e)
		{
			if (Bypass || Gate.Intercept(e))
				base.OnClosing(e);
		}

		private async Task<bool> ConfirmAsync()
		{
			Log.Add("confirm");

			return _spec.Confirm is null || await _spec.Confirm();
		}

		private async Task StopAsync()
		{
			Log.Add("stop");

			if (_spec.Stop is not null)
				await _spec.Stop();
		}
	}
}
