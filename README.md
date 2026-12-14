# Payload Shelf Cycle

A BepInEx mod for [Void Crew](https://store.steampowered.com/app/1063420/) that changes what the payload launcher's cycle inputs do.

- **Vanilla:** cycling switches between different payload launcher modules.
- **With this mod:** cycling takes the next item from a launcher's shelf slots, loads it into that launcher's launch slot, and puts the item that was loaded back into the shelf slot the new item came from. Cycle up goes forward, cycle down goes backward.

With several launchers, cycling walks every shelf slot of every launcher in order, and the launcher that just received an item becomes the selected one, so firing uses it. If no swap is possible (every shelf is empty), vanilla behaviour runs. Presses are ignored while a swap is in progress or a launcher is firing. Firing and the HUD are unchanged.

## Multiplayer and the Void Crew modding policy

The mod registers itself as a `[mod_session]` mod by calling `ModdingUtils.RegisterSessionMod()` and through Void Manager (it is listed in Void Manager's F5 menu, which is now a dependency), because items moving between sockets can be seen by other players, and it only acts while the room is marked as a session mod.

- The **host** needs the mod (or another session mod) so the room is marked.
- The **pilot** needs the mod, because the cycle input runs on their machine.
- Other players shouldn't need it, but it's recommended that everyone has it to avoid edge-case interactions. Players who turned off "Can join [mod_session] games" cannot join the room.

The mod only reorders payloads the crew already has. It spawns nothing, changes no cooldowns or costs, does not touch rewards or progression, and collects no data.

## Repository layout

| Path | What it is |
| --- | --- |
| `Plugin.cs` | The whole mod (plugin entry point, swap logic and Harmony patches) |
| `build.ps1` | Builds `VoidCrewSlotCycle.dll` |
| `package/` | Thunderstore package sources: `manifest.json`, `README.md`, `CHANGELOG.md`, `icon.png` |
| `libs/` | Compile-time references to BepInEx and Harmony (not committed, see below) |

## Building

You need:

- Windows PowerShell and the [.NET SDK](https://dotnet.microsoft.com/download) (it provides the C# compiler)
- Void Crew installed through Steam
- `BepInEx.dll` and `0Harmony.dll` in a `libs/` folder next to `build.ps1`. Copy them from the `BepInEx/core` folder of a [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) release.

Then run:

```powershell
.\build.ps1
```

The script finds your Void Crew install through Steam. If that fails, point it at the game yourself:

```powershell
.\build.ps1 -GameDir "<path to Void Crew>"
```

or set the `VOIDCREW_DIR` environment variable. The result is `VoidCrewSlotCycle.dll` in the repository root. It is compiled against the game's own assemblies, so it is not committed.

## Installing a local build

1. Install BepInEx 5 into the Void Crew folder.
2. Copy `VoidCrewSlotCycle.dll` to `BepInEx/plugins/`.
3. Start the game. `BepInEx/LogOutput.log` should contain "Payload Shelf Cycle loaded" and Void Manager should list it as a Session mod.
