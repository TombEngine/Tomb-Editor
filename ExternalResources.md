This document provides an overview over which external resource are used under which conditions.
A big thank you to all the authors for making their work publicly available and free to use.

### Software libraries
A version that is set by a property is named by that property: it is defined in `Directory.Build.props`, so the build is the single source of the number.

| Name                   | Inclusion method           | Version    | License       | Link     |
| ---------------------- |:--------------------------:|:----------:|:-------------:|:--------:|
| Pfim                   | NuGet                      | `PfimVersion` | MIT        | https://github.com/nickbabcock/Pfim |
| Silk.NET.Direct3D11    | NuGet package              | `SilkVersion` | MIT        | https://github.com/dotnet/Silk.NET |
| Silk.NET.DXGI          | NuGet package              | `SilkVersion` | MIT        | https://github.com/dotnet/Silk.NET |
| Silk.NET.OpenGL        | NuGet package              | `SilkVersion` | MIT        | https://github.com/dotnet/Silk.NET |
| Silk.NET.Vulkan (with .Extensions.EXT and .Extensions.KHR) | NuGet package              | `SilkVersion` | MIT        | https://github.com/dotnet/Silk.NET |
| DarkUI                 | Ported to WPF as `DarkUI/DarkUI.WPF`, from a fork of Lwmte/DarkUI (originally ActuallyaDeviloper/DarkUI); the WinForms source is no longer in the repository | custom | MIT | https://github.com/Lwmte/DarkUI |
| NLog                   | NuGet                      | `NLogVersion` | BSD 3-clause | https://nlog-project.org |
| NLog.Extensions.Logging | NuGet                     | `NLogVersion` | BSD 2-clause | https://github.com/NLog/NLog.Extensions.Logging |
| NAudio (Core, Wasapi, WinMM) | NuGet                | 2.1.0      | MIT           | https://github.com/naudio/NAudio |
| NAudio.Vorbis          | NuGet                      | 1.5.0      | MIT           | https://github.com/naudio/Vorbis |
| NAudio.Flac.Unknown    | NuGet                      | `NAudioFlacVersion` | Unlicense | https://github.com/VPKSoft/NAudio.Flac |
| AssimpNetter           | NuGet                      | 6.0.5       | MIT          | https://www.nuget.org/packages/AssimpNetter |
| Assimp                 | NuGet through AssimpNetter | 6.0.5       | BSD 3-clause | http://assimp.org |
| OpenFolderDialog       | Copy, adapted (`TombLib/TombLib.WPF/Services/BrowseFolderDialog.cs`) | 2012-02-12 | MIT | https://www.medo64.com/2011/12/openfolderdialog |
| System.Drawing.PSD     | dll (`Libs/bzPSD.dll`), our own build, since there is no NuGet package | 1.0.0.0 (file version) | BSD 3-clause, Copyright (c) 2020, Darren Horrocks | https://github.com/bizzehdee/System.Drawing.PSD |
| Lua Language Server    | Bundled zip (`TombIDE/TombIDE/TIDE/LuaLS.zip`) | 3.18.1     | MIT           | https://github.com/LuaLS/lua-language-server |
| Dirkster.AvalonDock (with .Serializer.Xml and .Themes.VS2013) | NuGet | `AvalonDockVersion` | Ms-PL | https://github.com/Dirkster99/AvalonDock |
| AvalonEdit             | Local WPF build in `Libs/AvalonEdit` | `AvalonEditVersion` | MIT  | https://github.com/icsharpcode/AvalonEdit |
| CommunityToolkit.Mvvm  | NuGet                      | `CommunityToolkitMvvmVersion` | MIT | https://github.com/CommunityToolkit/dotnet |
| Microsoft.Xaml.Behaviors.Wpf | NuGet                | `XamlBehaviorsWpfVersion` | MIT | https://github.com/Microsoft/XamlBehaviorsWpf |
| CustomMessageBox.WPF   | NuGet                      | 1.2.1      | MIT           | https://github.com/Nickelony/CustomMessageBox.WPF |
| SharpVectors.Reloaded  | NuGet                      | `SharpVectorsVersion` | BSD 3-clause | https://github.com/ElinamLLC/SharpVectors |
| SkiaSharp              | NuGet                      | `SkiaSharpVersion` | MIT | https://github.com/mono/SkiaSharp |
| Velopack               | NuGet                      | `VelopackVersion` | MIT | https://github.com/velopack/velopack |
| ColorThief (ksemenenko.ColorThief) | NuGet          | 1.1.1.4    | MIT           | https://github.com/KSemenenko/ColorThief |
| Microsoft.Extensions (DependencyInjection, Logging and their abstractions) | NuGet | `MicrosoftExtensionsVersion` | MIT | https://dot.net |
| Blake3                 | NuGet                      | 0.6.1      | BSD 2-clause  | https://github.com/xoofx/Blake3.NET |
| DirectXTexNet          | NuGet                      | 1.0.7      | MIT           | https://github.com/deng0/DirectXTexNet |
| K4os.Compression.LZ4   | NuGet                      | 1.3.8      | MIT           | https://github.com/MiloszKrajewski/K4os.Compression.LZ4 |
| CoreCLR-NCalc          | NuGet                      | 2.2.101    | MIT           | https://github.com/sklose/NCalc2 |
| Microsoft.IO.RecyclableMemoryStream | NuGet         | 3.0.1      | MIT           | https://github.com/Microsoft/Microsoft.IO.RecyclableMemoryStream |
| System.IO.Hashing, System.Drawing.Common | NuGet    | 6.0.0      | MIT           | https://dot.net |
| System.IO.Pipelines    | NuGet                      | `SystemIoPipelinesVersion` | MIT | https://dot.net |
| NG_Scripter.NET (IrisScript.Core, .Compiler, .LanguageService) | NuGet from the in-repo folder `Libs/NGScripter` (`IrisScriptVersion`), packed from the repository by `Libs/Update-NGScripterPackages.ps1` | `IrisScriptVersion`; the commit is in `Libs/NGScripter/README.md` | MIT | https://github.com/Nickelony/NG_Scripter.NET |
| Nickelony.Toolkit.* (UI-free and WPF building blocks) | NuGet from the in-repo folder `Libs/Nickelony` | `NickelonyVersion` | MIT | https://github.com/Nickelony/Toolkit |
| Nickelony.CodeKit.* (the editor and language-feature layers) | NuGet from the in-repo folder `Libs/Nickelony` | `NickelonyVersion` | MIT | https://github.com/Nickelony/Toolkit |
| Nickelony.Lsp.* (language server client and provider, and the Lua server) | NuGet from the in-repo folder `Libs/Nickelony` | `NickelonyVersion` | MIT | https://github.com/Nickelony/Toolkit |

### Programs and controls that ship with TombIDE

  Binary files that are in the repository and ship as they are. The facts come from the version information of each file and from the Git history. "Not recorded here" means that the repository holds nothing that names the license.

| File | What it is | Origin | License |
| ---- | ---------- | ------ | ------- |
| `TombIDE/TombIDE/TIDE/NGC/NG_Center.exe` | NG Center, the script compiler of TRNG | Paolone; the program names http://www.trlevelmanager.eu/ng.htm. This version since October 2023 | not recorded here |
| `TombIDE/TombIDE/TIDE/GFL/gameflow.exe` | GameFlow 1.0.0.0, the script compiler of TR2 | Copyright (c) SuiKaze Raider 2015 | not recorded here |
| `TombIDE/TombIDE/TIDE/GF3/TRGameflow.exe` | TRGameflow 1.1.0.0, the script compiler of TR3 | Copyright (C) 2023, without a name | not recorded here |
| `TombIDE/TombIDE/TIDE/Templates/Shared/PLAY.exe` | Game Launcher 2.0.3.5, the launcher of new projects | the project "Universal Tomb Launcher", which the debug data of the file names | not recorded here |
| `TombIDE/TombIDE.REGSVR/COM/Comdlg32.ocx` | CMDialog ActiveX Control 6.01.9816 | Copyright (c) 1987-2000 Microsoft Corp. | not recorded here |
| `TombIDE/TombIDE.REGSVR/COM/Mscomctl.ocx` | Windows Common Controls ActiveX Control 6.01.9545 | Copyright (c) 1987-2000 Microsoft Corp. | not recorded here |
| `TombIDE/TombIDE.REGSVR/COM/Richtx32.ocx` | RichText control 6.01.9816 | Copyright (c) 1987-2000 Microsoft Corp. | not recorded here |
| `TombIDE/TombIDE.REGSVR/COM/PicFormat32.ocx` | PicFormat32 1.00.0001 | Copyright 2000, Edward Grubb III | not recorded here |

  The four controls are those that NG Center needs. They are embedded in `TombIDE Library Registration.dll`.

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
