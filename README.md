# Translocator Relocator +Configurator

An enhanced version of **Translocator Relocator** for Vintage Story 1.22.7, building upon the original mod by **Windows98** and the compatibility fork by **Tirello**.

**Mod ID:** `translocatorconfigurator`  
**Version:** 1.0.15<br>
**License:** MIT

## Features

Relocate repaired static translocators, connect them into named networks, and enjoy more control over your destinations.

**+Configurator enhancements:**

- **Home Base Destinations:** Designate one Home Base translocator per network.
- **Travel Modes:** Right-click to toggle between Random and Go Home.
- The **Travel** tab in **Network Options** configures charge-up time and landing. Edit the network defaults at its Home Base or from any network member if it has no Home Base. Individual pads inherit the network defaults. Use **Travel** to set local overrides.
- **Land Setting** offers **Front** and **Pad**. With **Pad**, standing on the destination translocator starts its next charge-up. Home Base arrivals use **Front**.
- **Visual Indicators:** Original green particles for Random, red for Go Home, and purple for the designated Home Base.
- The **Particles** tab in **Network Options** offers nine color swatches and independent 30–100% brightness for Random, Go Home, and Home Base. Set shared particle flow from 60% to 140%. The selected swatch previews brightness, and the 60% default can be restored for each mode. Changes preview live and save per client. **Use Defaults** restores the original colors, 60% brightness, and 100% flow. Particles glow in darkness with or without VSPT Path Tracing.
- **Network Dropdown:** Select existing networks or enter names manually.
- **Network-Wide Renaming:** Rename an entire network, including translocators in unloaded chunks.
- **Safety Confirmations:** Prevent accidental Home Base replacement and conflicting network names.
- **Persistent Settings:** Home Base designations and travel modes survive saving and reloading.

## Controls

**World map overlay (single-player)** — Open the full world map and enable **Translocators** to see possible routes for relocated translocators. The overlay starts off and remembers your last choice. Use **Mode dots** to toggle the color-coded markers and **Networks** to filter the overlay. Network filters are saved per player and world. If a destination's travel mode is unavailable, its dot appears gray.

| Action | Control |
|---|---|
| Toggle Random / Go Home | Right-click |
| Open Translocator Configurator | Shift + Right-click |
| Rename entire network | At Home Base, open **Translocator Configurator → Rename Network…** |
| Open Network Options | Shift + Right-click, then **Network Options…** (opens on **Particles**) |

**Important:** Network-wide renaming is available only from the designated Home Base translocator.

**Save** and **Escape** apply changes in the Translocator Configurator. Fixed dialogs open centered. Choose **Movable** from a window's title-bar menu to save its position, or choose **Fixed** to return it to center.

Particle preferences are stored locally in `ModConfig/translocatorconfigurator-particles.json`. The customizable colors and flow apply to falling particle streams.

## Installation and Upgrading

**Back up your world before installing or updating any mod.**

1. Remove or disable your previous Translocator Relocator installation.
2. Install Translocator Relocator +Configurator.
3. Load your world and verify your existing translocators.

The enhanced mod retains the `translocatorrelocatorfork` block asset identifiers to preserve compatibility with existing worlds.

Upgrading has been successfully tested with Tirello's fork and older saved worlds. Existing translocators, network information, and updated settings survived save-and-reload testing.

**Do not enable multiple versions of Translocator Relocator simultaneously.**

## Known Issues

Removing or destroying translocators while the mod is disabled may leave outdated entries in the network registry.

The inherited `/tr wipeAllData` command clears all stored network records, not just invalid entries. Use extreme caution.

A safer network-repair feature is being considered for a future release.

## Building from Source

Requirements:

- .NET 10 SDK
- Vintage Story 1.22.7 installation

```powershell
$env:VINTAGE_STORY = "$env:APPDATA\Vintagestory"
dotnet build TranslocatorRelocator/TranslocatorRelocator.csproj -c Release
```

## Reporting Issues

Please use the [GitHub Issue Tracker](https://github.com/wesley947/Translocator-Relocator-Configurator/issues) for bug reports, suggestions, and feature requests.

## Credits

- **Windows98:** Original creator of Translocator Relocator. [Original Mod](https://mods.vintagestory.at/show/mod/22557)
- **Tirello:** Vintage Story 1.22 compatibility fork, migration support, and teleportation fixes. [Tirello's Fork](https://mods.vintagestory.at/show/mod/49324)
- **Lingam:** +Configurator enhancements, including Home destinations, travel modes, network management, interface improvements, and visual indicators.

Special thanks to Windows98 and Tirello for making these enhancements possible.

## License

MIT — see [LICENSE](LICENSE). Original copyright notices are retained.
