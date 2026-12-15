This document provides an overview over which external resource are used under which conditions.
A big thank you to all the authors for making their work publicly available and free to use.

### Software libraries
| Name                   | Inclusion method           | Version    | License       | Link     |
| ---------------------- |:--------------------------:|:----------:|:-------------:|:--------:|
| MiniZ.NET              | NuGet                      | 1.0.0      | Boost         | https://github.com/ActuallyaDeviloper/MiniZ.Net |
| MiniZ                  | NuGet through MiniZ.?Net   | 2.0.6 Beta | MIT           | https://github.com/richgel999/miniz |
| Pfim                   | NuGet                      | 0.4.2      | MIT           | https://github.com/nickbabcock/Pfim |
| SharpDX                | *.dll files                | 2.4.2      | MIT           | http://sharpdx.org |
| DarkUI                 | Git Subtree                | custom     | MIT           | https://github.com/ActuallyaDeviloper/DarkUI |
| NLog                   | NuGet                      | 4.4.11     | BSD 3-clause  | http://nlog-project.org |
| NAudio                 | NuGet                      | 1.8.4      | Ms-PL         | https://github.com/naudio/NAudio |
| Assimp.Net             | NuGet                      | 3.3.2      | MIT           | https://www.nuget.org/packages/AssimpNet |
| Assimp                 | NuGet through Assimp.?Net  | 3.1.1      | BSD 3-clause  | http://assimp.org |
| OpenFolderDialog       | Copy (OpenFolderDialog.cs) | 2012-02-12 | MIT           | https://www.medo64.com/2011/12/openfolderdialog |
| CH.SipHash             | NuGet                      | 1.0.2      | Public Domain | https://github.com/tanglebones/ch-siphash |
| FastColoredTextBox     | NuGet                      | 2.16.21    | LGPLv3        | https://www.codeproject.com/Articles/161871/Fast-Colored-TextBox-for-syntax-highlighting |
| System.Drawing.PSD     | NuGet                      | 1.1        | BSD 3-clause  | https://github.com/bizzehdee/System.Drawing.PSD |
| Lua Language Server    | Bundled zip (`TIDE/LuaLS`) | 3.18.1     | MIT           | https://github.com/LuaLS/lua-language-server |
| Dirkster.AvalonDock (with .Serializer.Xml and .Themes.VS2013) | NuGet (`AvalonDockVersion` in `Directory.Build.props`) | 5.0.2 | Ms-PL | https://github.com/Dirkster99/AvalonDock |
| NG_Scripter.NET (IrisScript.Core, .Compiler, .LanguageService) | NuGet from the in-repo folder `Libs/NGScripter` (`IrisScriptVersion` in `Directory.Build.props`), packed from the repository by `Libs/Update-NGScripterPackages.ps1` | `IrisScriptVersion`; the commit is in `Libs/NGScripter/README.md` | MIT | https://github.com/Nickelony/NG_Scripter.NET |
| Nickelony.CodeKit.Editor         | NuGet from the in-repo folder `Libs/Nickelony` (`NickelonyVersion` in `Directory.Build.props`) | 1.0.0-preview.83.9 | Custom (in-repo integration) | - |
| Nickelony.CodeKit.Documents      | NuGet from the in-repo folder `Libs/Nickelony` (`NickelonyVersion` in `Directory.Build.props`) | 1.0.0-preview.83.9 | Custom (in-repo integration) | - |
| Nickelony.Lsp.Provider.Abstractions | NuGet from the in-repo folder `Libs/Nickelony` (`NickelonyVersion` in `Directory.Build.props`) | 1.0.0-preview.83.9 | Custom (in-repo integration) | - |
| Nickelony.Lsp.Lua                | NuGet from the in-repo folder `Libs/Nickelony` (`NickelonyVersion` in `Directory.Build.props`) | 1.0.0-preview.83.9 | Custom (in-repo integration) | - |
| Nickelony.Lsp.Client             | NuGet from the in-repo folder `Libs/Nickelony` (`NickelonyVersion` in `Directory.Build.props`) | 1.0.0-preview.83.9 | Custom (in-repo integration) | - |

### Main Software Documentation
  
  You can find more information about SharpDX Toolkit reading the source code on www.symbolsource.org/Public/Metadata/NuGet/Project/SharpDX.Toolkit/2.4.2/Release/.NETFramework%2cVersion%3dv4.0

### Icons

  Icons and graphics used under CC-BY ND 3.0 license from http://icons8.com
  A subset of Codicons icon geometry used for Lua completion symbols is vendored from https://github.com/microsoft/vscode-codicons under the MIT license.

### Editor color themes

  Bundled in `TombLib/TombLib.Theming.Wpf/Themes` as byte-identical copies, each with its license file next to it. All are MIT. One local change: line 5 of `TokyoNight/tokyo-night-light-color-theme.json` says `"type": "light"` where the pinned upstream file says `"dark"` (a light background; see `Themes/README.md`). Re-apply it when the file is updated.

| Name | Files | Source (pinned commit) | License | Copyright |
| ---- | ----- | ---------------------- |:-------:| --------- |
| VS Code default themes | `VSCode/*.json` (Dark Modern, Dark+, Light Modern, Light+, High Contrast Dark and Light, and their include bases) | https://github.com/microsoft/vscode/tree/bfbf12b35b9978b92b2d341e81ade49f2b18c68c/extensions/theme-defaults/themes | MIT | Copyright (c) 2015 - present Microsoft Corporation |
| One Dark Pro | `OneDarkPro/OneDark-Pro.json` | https://github.com/Binaryify/OneDark-Pro/tree/c2f18e25bd971c25dbbdb15df153d5fefd62b5cf/themes | MIT | Copyright (c) 2013-2022 Binaryify |
| Tokyo Night | `TokyoNight/tokyo-night-color-theme.json`, `tokyo-night-light-color-theme.json` | https://github.com/enkia/tokyo-night-vscode-theme/tree/7c0f11eaef322f293621ca7befe462214b7ea468/themes | MIT | Copyright (c) 2018-present Enkia |
| Ayu | `Ayu/ayu-light.json` | https://github.com/ayu-theme/vscode-ayu/tree/605c9c8504682854d77adc0b630742182a86676b | MIT | Copyright (c) 2016 Ike Kurghinyan |
