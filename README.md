# GlowRelay

GlowRelay is a Windows app that syncs RGB and ARGB lighting across supported motherboards, memory modules, fans, and lighting hubs. A single profile can control devices from different brands.

![GlowRelay app window](preview/GlowRelay.png)

## Quick start

1. Download and run [GlowRelay-Setup.exe](GlowRelay-Setup.exe) on Windows 10 or Windows 11 (x64) with .NET Framework 4.8. Setup creates a **GlowRelay** desktop shortcut.
2. Open GlowRelay. To switch the interface to English, open **Cài đặt → Ngôn ngữ · English**.
3. Click **Scan devices** after connecting a device or starting the OpenRGB SDK server. Select the devices you want to sync, choose a color or effect, and click **Save**.

You can also install with [GlowRelay.msi](GlowRelay.msi) or run [GlowRelay.exe](GlowRelay.exe) as a portable app. Use **Settings → Start in tray with Windows** to launch GlowRelay in the system tray when you sign in.

## Hardware compatibility

| Control method | Supported devices and requirements |
| --- | --- |
| Windows Dynamic Lighting | Devices that Windows exposes through HID LampArray. On supported versions of Windows 11, Setup registers GlowRelay for background lighting control. |
| Direct control | Motherboard lighting and ARGB outputs on compatible IT5711 controllers. |
| OpenRGB SDK | Motherboards, RAM, and ARGB hubs that OpenRGB detects. GlowRelay includes an SDK client. OpenRGB runs separately as a protocol 6 server at `127.0.0.1:6742`. On Windows, OpenRGB uses the PawnIO driver to access RAM lighting over SMBus. |
| ENE HAL | Optional control for compatible RAM on systems with the ENE runtime installed. To use Windows or OpenRGB for RAM, select **Settings → Use Windows or OpenRGB for RAM**. |

Support varies by model and lighting controller. Fans plugged into a passive ARGB header use the lighting channel on the motherboard or hub. **Fans and ARGB** lists the outputs and hubs that the controllers report. [Microsoft Dynamic Lighting](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/lighting-dynamic-lamparray) · [OpenRGB releases and supported devices](https://openrgb.org/releases.html) · [PawnIO](https://pawnio.eu/)

## Features

- Choose from 17 lighting modes, including static and animated effects and modes that react to audio, screen content, or temperature.
- Save profiles for different setups and adjust color, effect direction, and color balance per device.
- Name and arrange devices in **LED mapping**. Test red, green, or blue on a supported device or lighting zone.
- Use **Copy diagnostics** to share the active control method and any lighting error codes for each device.

## Troubleshooting

- **RAM or a hub appears only in OpenRGB.** Start the **SDK Server** in OpenRGB, then click **Scan devices** in GlowRelay. Start OpenRGB at sign-in if you want those devices to sync as soon as GlowRelay opens.
- **Windows reports that a device is busy.** On Windows 11, check GlowRelay's priority under **Settings → Personalization → Dynamic Lighting → Background light control**.
- **GlowRelay cannot find a lighting endpoint.** Open **Settings → Hardware diagnostics → Copy diagnostics** to get the model and connection status for each device.

For more details, see the [user and build guide](docs/GLOWRELAY.md), [project structure](docs/STRUCTURE.md), and [hardware audit](docs/AUDIT.md). These documents are in Vietnamese.
