# Nickelony packages

This folder is a NuGet feed. It holds the packages of the Toolkit, CodeKit and the language server client that the suite restores. The
packages are not on nuget.org yet: they will be published once they have been field-tested. Until then this folder is where every build gets
them, on any machine and in CI, with no access to the Toolkit repository.

`NuGet.config` names the folder by relative path and maps `Nickelony.*` to it, so these packages never come from anywhere else. Every other
package comes from nuget.org.

The folder holds exactly the packages that the projects reference, plus their Nickelony dependencies, all of one version:

- each `.nupkg` (assemblies, XML documentation, dependencies);
- its `.snupkg` (symbols; unzip one to get the `.pdb` files for debugging).

The version is `NickelonyVersion` in `Directory.Build.props`.

## Moving to a new version

Run the refresh script with the version. If the packed files are not in `..\LanguageServer\artifacts\packages` next to the main
checkout of this repository, also pass the folder that holds them. The script finds the main checkout from a worktree too.

```powershell
./Libs/Update-NickelonyPackages.ps1 -Version 1.0.0-preview.84.0 -Source D:\Toolkit\artifacts\packages
```

The script:

1. copies the packages the suite needs and their Nickelony dependencies;
2. deletes every other package from this folder, including older versions;
3. sets the version in `Directory.Build.props`.

Then build and test, and commit the folder and the version together.

Refresh at real milestones, not for every preview pack. Each refresh adds about 12 MB to the history of the repository, and that never shrinks.

NuGet caches each version once (`%UserProfile%\.nuget\packages`). A package that was repacked under the same version reaches nobody who
already restored that version. Give a changed package a new version.
