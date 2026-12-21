# BeatSaberModdingTools.Tasks
[![GitHub License](https://img.shields.io/github/license/nicoco007/BeatSaberModdingTools.Tasks?style=flat-square)](https://github.com/nicoco007/BeatSaberModdingTools.Tasks/blob/main/LICENSE)
[![GitHub Actions Workflow Status](https://img.shields.io/github/actions/workflow/status/nicoco007/BeatSaberModdingTools.Tasks/build.yml?branch=main&style=flat-square)](https://github.com/nicoco007/BeatSaberModdingTools.Tasks/actions/workflows/build.yml)
[![NuGet Version](https://img.shields.io/github/v/tag/nicoco007/BeatSaberModdingTools.Tasks?sort=semver&label=nicoco007.BeatSaberModdingTools.Tasks&logo=GitHub&style=flat-square)](https://github.com/nicoco007/BeatSaberModdingTools.Tasks/pkgs/nuget/nicoco007.BeatSaberModdingTools.Tasks)

A set of MSBuild tasks for Beat Saber mods.

## GenerateManifest

Generates a BSIPA manifest file.

### Inputs

| Name | Type | Required | Description |
|---|---|---|---|
| `Id` | `string` | Yes | Mod ID. |
| `Name` | `string` | Yes | Friendly mod name. |
| `Author` | `string` | Yes | Mod author. |
| `Version` | `string` | Yes | Mod version in SemVer format. |
| `GameVersion` | `string` | Yes | Beat Saber version. |
| `Description` | `string` | Yes | Description of the mod. |
| `Icon` | `string` | No | Resource path to the icon. |
| `DependsOn` | Mod identifier items | No | Mods that must be loaded for this mod. |
| `ConflictsWith` | Mod identifier items | No | Mods that conflict with this mod. |
| `Files` | `string[]` | No | External files required by the mod or library. |
| `LoadBefore` | `string[]` | No | Mod IDs that this mod should load before. |
| `LoadAfter` | `string[]` | No | Mod IDs that must load before this mod. |
| `ProjectSource` | `string` | No | Source repository URL. |
| `ProjectHome` | `string` | No | Project website URL. |
| `Donate` | `string` | No | Donation URL. |
| `Features` | JSON object string | No | BSIPA features configuration. |
| `Misc` | JSON object string | No | Miscellaneous JSON configuration. |
| `PluginHint` | `string` | No | Plugin type hint for the loader. |
| `TargetPath` | `string` | No | Output manifest path. Defaults to `manifest.json`. |

### Mod Identifier Items

Define mod identifiers as MSBuild items with `Include` and `Version` attributes:

```xml
<ItemGroup>
  <Dependency Include="BSIPA" Version="^4.4.0" />
  <Dependency Include="SongCore" Version="^1.8.0" />
</ItemGroup>

<GenerateManifest
    Id="$(PackageId)"
    Name="$(Title)"
    Author="$(Authors)"
    Version="$(Version)"
    GameVersion="$(GameVersion)"
    Description="$(Description)"
    DependsOn="@(Dependency)"
    TargetPath="manifest.json" />
```

### String Arrays

Pass string arrays as MSBuild items with an `Include` attribute:

```xml
<ItemGroup>
  <LoadBefore Include="OtherMod" />
  <LoadAfter Include="BSIPA" />
</ItemGroup>

<GenerateManifest
    LoadBefore="@(LoadBefore)"
    LoadAfter="@(LoadAfter)"
    TargetPath="manifest.json" />
```

## Test a local package build

Use a local folder as a NuGet feed and assign each test build a unique prerelease version. NuGet package versions should be treated as immutable: rebuilding a package with the same version does not reliably replace the copy already cached by a consuming project.

From the `BeatSaberModdingTools.Tasks` project directory, pack to the repository's ignored `artifacts` folder:

```powershell
dotnet pack -c Release -o ..\artifacts\local-feed `
    -p:PackageVersion=0.2.0-local.1 `
    -p:GeneratePackageOnBuild=false
```

The `GeneratePackageOnBuild` override avoids the project's automatic package-on-build behavior during `dotnet pack`. For the next build, increment the prerelease number (for example, `0.2.0-local.2`). `PackageVersion` overrides the project version for this invocation only; it does not change the version used by regular builds or releases.

Register the feed once on your machine (or add it to the consumer project's `NuGet.config`) so restore can find it later:

```powershell
dotnet nuget add source C:\path\to\BeatSaberModdingTools.Tasks\artifacts\local-feed --name bsmt-local
```

From the other local project, add the package:

```powershell
dotnet add package nicoco007.BeatSaberModdingTools.Tasks --version 0.2.0-local.1
```

When testing a newer package build, use its new version with `dotnet add package`; this updates the consumer project's `PackageReference`. Because the local feed contains each version side by side, existing restores remain reproducible and no global package cache clearing is needed.