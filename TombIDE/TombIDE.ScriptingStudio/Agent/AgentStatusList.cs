using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The status of every agent bridge of TombIDE for the one status bar of its window: the bridge of the projects, which the shell adds, and the bridge of each open studio, which the studio adds
/// when it starts and takes away when it ends. It lists the bridges with a connected agent, and each says what its agents work on as soon as there is more than one.
/// </summary>
/// <remarks>Everything runs on the UI thread: the studios start and end on it, and a status changes on it.</remarks>
public sealed partial class AgentStatusList : ObservableObject
{
	private readonly List<(AgentStatusViewModel Status, Func<string> Source)> _bridges = [];

	[ObservableProperty]
	private IReadOnlyList<AgentStatusViewModel> _connected = [];

	/// <summary>
	/// Adds the status of a bridge, after those that are there.
	/// </summary>
	/// <param name="status">The status.</param>
	/// <param name="source">Reads the short name of what the agents of the bridge work on.</param>
	public void Add(AgentStatusViewModel status, Func<string> source)
	{
		_bridges.Add((status, source));
		status.PropertyChanged += HandleStatusChanged;

		Refresh();
	}

	/// <summary>
	/// Takes the status of a bridge away. A status that is not there is left alone.
	/// </summary>
	/// <param name="status">The status.</param>
	public void Remove(AgentStatusViewModel status)
	{
		status.PropertyChanged -= HandleStatusChanged;

		if (_bridges.RemoveAll(bridge => bridge.Status == status) > 0)
			Refresh();
	}

	private void HandleStatusChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(AgentStatusViewModel.IsVisible))
			Refresh();
	}

	private void Refresh()
	{
		(AgentStatusViewModel Status, Func<string> Source)[] connected = [.. _bridges.Where(static bridge => bridge.Status.IsVisible)];

		foreach ((AgentStatusViewModel status, Func<string> source) in connected)
			status.Source = connected.Length > 1 ? source() : string.Empty;

		Connected = [.. connected.Select(static bridge => bridge.Status)];
	}
}
