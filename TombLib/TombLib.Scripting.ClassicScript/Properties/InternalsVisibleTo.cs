using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("TombLib.Tests")]
[assembly: InternalsVisibleTo("TombLib.Scripting.Tests")]

// Legacy: the AvalonEdit editor copies in TombLib.Scripting.UI read the mnemonic snapshot version and regex. Removed with
// that project at the end of phase 5 (decision T23).
[assembly: InternalsVisibleTo("TombLib.Scripting.UI")]
