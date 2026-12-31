using System;
using TombIDE.Core.Engines;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// A place where more plugins are found, as the list of the Download More Plugins button shows it: its label, and its domain in muted text.
/// </summary>
public sealed class PluginDownloadSourceViewModel
{
	/// <summary>
	/// Creates the entry.
	/// </summary>
	/// <param name="source">The source of the engine data.</param>
	public PluginDownloadSourceViewModel(PluginDownloadSource source)
	{
		Label = source.Label;
		Address = source.Address;
		Domain = GetDomain(source.Address);
	}

	/// <summary>Gets the name of the place.</summary>
	public string Label { get; }

	/// <summary>Gets the web address of its page.</summary>
	public string Address { get; }

	/// <summary>Gets the domain of the address without a leading <c>www.</c> ("example.com"), or an empty text when the address has no host.</summary>
	public string Domain { get; }

	private static string GetDomain(string address)
	{
		if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? uri))
			return string.Empty;

		string host = uri.Host;

		return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
	}
}
