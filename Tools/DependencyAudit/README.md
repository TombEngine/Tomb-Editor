# Editor dependency audit

Run after restoring and building the three WPF applications. `<framework>` is the folder that the build creates under `Build (x64)` (the target framework of the applications):

```powershell
dotnet run --project Tools/DependencyAudit -- "Build (x64)/<framework>/TombEditor.dll" "Build (x64)/<framework>/WadTool.dll" "Build (x64)/<framework>/SoundTool.dll"
```

The audit reads each application's generated dependency manifest, checks its declared local runtime assemblies and follows their managed assembly references. It also checks the runtime framework configuration. It rejects references to the previous presentation assemblies and the Windows Forms assemblies. It does not mistake unrelated binaries left in the shared build directory for application dependencies.

The audit rejects SharpDX and Windows Forms in the manifest, in assembly identities and in managed references, including references from vendor libraries.

Exit code 0 means the application graph passed. Code 1 means forbidden dependencies were found. Code 2 means an input or inspection error.
