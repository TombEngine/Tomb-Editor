#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using TombIDE.Shared.NewStructure;

namespace TombIDE.Shared
{
	public interface IIDEEvent
	{ }

	public class IDE : IDisposable
	{
		/* Initialization */

		public event Action<IIDEEvent> IDEEventRaised;

		public void RaiseEvent(IIDEEvent eventObj) =>
			SynchronizationContext.Current.Send(eventObj_ => IDEEventRaised?.Invoke((IIDEEvent)eventObj_), eventObj);

		public IDEConfiguration IDEConfiguration { get; }
		public List<IGameProject> AvailableProjects { get; }

		/// <summary>
		/// The currently opened TombIDE project.
		/// <para>Note: Set this before the FormMain initialization is finished. DO NOT change it afterwards.</para>
		/// </summary>
		public IGameProject Project { get; set; }

		/* Main IDE events */

		#region BeginEngineUpdate

		public class BeginEngineUpdateEvent : IIDEEvent
		{ }

		public void BeginEngineUpdate() =>
			RaiseEvent(new BeginEngineUpdateEvent());

		#endregion BeginEngineUpdate

		#region ProgramButtonsModified

		public class ProgramButtonsModifiedEvent : IIDEEvent
		{ }

		public void ProgramButtonsModified() =>
			RaiseEvent(new ProgramButtonsModifiedEvent());

		#endregion ProgramButtonsModified

		/* Project Master Events */

		#region SelectedLevelChanged

		/// <summary>
		/// The currently selected level in the "Level List" section.
		/// </summary>
		public ILevelProject SelectedLevel
		{
			get { return _selectedLevel; }
			set
			{
				if (_selectedLevel != value)
				{
					_selectedLevel = value;
					RaiseEvent(new SelectedLevelChangedEvent());
				}
			}
		}

		private ILevelProject _selectedLevel;

		public class SelectedLevelChangedEvent : IIDEEvent
		{ }

		#endregion SelectedLevelChanged

		#region SelectedLevelSettingsChanged

		public class SelectedLevelSettingsChangedEvent : IIDEEvent
		{ }

		public void SelectedLevelSettingsChanged() =>
			RaiseEvent(new SelectedLevelSettingsChangedEvent());

		#endregion SelectedLevelSettingsChanged

		#region ProjectScriptPathChanged

		public class ProjectScriptPathChangedEvent : IIDEEvent
		{
			public string OldPath { get; internal set; }
			public string NewPath { get; internal set; }
		}

		public void ChangeScriptFolder(string newPath)
		{
			string oldPath = Project.GetScriptRootDirectory();

			if (newPath != oldPath)
				RaiseEvent(new ProjectScriptPathChangedEvent { OldPath = oldPath, NewPath = newPath });
		}

		#endregion ProjectScriptPathChanged

		#region ProjectLevelsPathChanged

		public class ProjectLevelsPathChangedEvent : IIDEEvent
		{
			public string OldPath { get; internal set; }
			public string NewPath { get; internal set; }
		}

		public void ChangeLevelsFolder(string newPath)
		{
			string oldPath = Project.LevelsDirectoryPath;

			if (newPath != oldPath)
				RaiseEvent(new ProjectLevelsPathChangedEvent { OldPath = oldPath, NewPath = newPath });
		}

		#endregion ProjectLevelsPathChanged

		#region PRJ2FileDeleted

		public class PRJ2FileDeletedEvent : IIDEEvent
		{ }

		#endregion PRJ2FileDeleted

		/* Script Editor Events */

		#region ScriptEditor_ContentChanged

		public class ScriptEditor_ContentChangedEvent : IIDEEvent
		{ }

		/// <summary>
		/// Tells the side bar that the Scripting Studio changed files in the background, so its button draws attention.
		/// </summary>
		public void ScriptEditor_IndicateExternalChange() =>
			RaiseEvent(new ScriptEditor_ContentChangedEvent());

		#endregion ScriptEditor_ContentChanged

		// Construction and destruction
		public IDE(
			IDEConfiguration ideConfiguration,
			List<IGameProject> availableProjects)
		{
			IDEConfiguration = ideConfiguration;
			AvailableProjects = availableProjects;
		}

		public void Dispose()
		{ }

		public static IDE Instance;
	}
}
