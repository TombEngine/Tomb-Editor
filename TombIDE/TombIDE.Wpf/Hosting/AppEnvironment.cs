namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Where this run of the IDE is: its program folder, its executable, and the folder of its configuration with the name of the instance that owns it.
/// </summary>
/// <param name="ProgramDirectory">The folder of the executable.</param>
/// <param name="ExecutablePath">The path of the executable, which a relaunch and the jump list start again.</param>
/// <param name="ConfigDirectory">The folder of the configuration (<see cref="Core.Hosting.ConfigFolder"/>).</param>
/// <param name="ConfigDirectorySwitch">The folder that the command line named, or <see langword="null"/>. A relaunch and the entries of the jump list name it again, so that they reach the same instance.</param>
/// <param name="InstanceName">The name of the single instance that owns the configuration folder.</param>
public sealed record AppEnvironment(string ProgramDirectory, string ExecutablePath, string ConfigDirectory, string? ConfigDirectorySwitch, string InstanceName);
