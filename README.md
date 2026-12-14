# BeatSaberModdingTools.Tasks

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

### Outputs

| Name | Type | Description |
|---|---|---|
| `BasePluginVersion` | `string` | Plugin version without prerelease labels. |
| `PluginVersion` | `string` | Plugin version written to the manifest. |
| `GameVersion` | `string` | Beat Saber game version written to the manifest. |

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