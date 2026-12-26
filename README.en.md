[Türkçe](README.md) · **English**

# BoardRGB

A zero-driver, single-file Windows utility for controlling ARGB/RGB lighting on modern **Gigabyte / AORUS**, **ASUS**, **ASRock**, **MSI**, **Lenovo Legion**, and standard **HID LampArray** motherboards.

## Why BoardRGB?

Managing motherboard and case lighting typically means running vendor suites like GCC, Armoury Crate, MSI Center, and Polychrome that continuously consume RAM, use network bandwidth, and collect telemetry in the background, or keeping third-party RGB apps open in memory. Legacy SMBus-based utilities also rely on kernel drivers that conflict with anti-cheat systems and Windows Defender.

- **Set, Save, Even Delete:** Unlike existing alternatives, no app needs to stay installed or run in the background to keep your lighting intact. On supported motherboards, settings are written straight to the controller's onboard hardware memory, so your lighting stays preserved even if you delete the program afterward. When auto-start is installed, it runs silently like a system service with no console window flashing on boot, Fast Startup, or sleep wake, applying your settings in milliseconds and exiting with zero background usage.
- **Zero Kernel Drivers:** Communicates strictly through the standard Windows user-mode USB HID API `hid.dll`. No `WinRing0` or unsigned drivers; fully compatible with **Riot Vanguard, FACEIT AC, EAC, BattlEye, Windows Defender, and Core Isolation**.
- **Single Portable File, Zero Dependencies:** Compiles into one ~118 KB standalone `.exe`. No Visual Studio or external SDK is needed; you can compile it directly on Windows.
- **Zero-CPU Hardware Effects:** Writes hardware-native Static, Pulse, Flash, Double Flash, Color Cycle, Wave, and Off effects directly to your controller with speed and per-header color control.
- **Clean Removal:** If auto-start was installed, all saved settings, shortcuts, and system entries are cleanly removed right from the UI.

## Download

Download **`BoardRGB.exe`** from **[Releases](https://github.com/lastparody/boardrgb/releases)** and open it. No installation required.

## Build & Run from Source

No extra setup, Visual Studio, or .NET SDK needed; you can build it yourself directly on Windows.

**One-command build and launch:**

```powershell
irm https://raw.githubusercontent.com/lastparody/boardrgb/main/run.ps1 | iex
```

**From downloaded ZIP:** Extract the archive and open **`Build_and_Run.bat`**. It compiles `dist\BoardRGB.exe` locally and launches the UI.

**Build EXE only:**

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

**Manual `csc.exe` command:**

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /platform:anycpu /subsystemversion:6.00 /optimize+ /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32manifest:src\app.manifest /out:dist\BoardRGB.exe src\AssemblyInfo.cs src\HidNative.cs src\RgbModels.cs src\VendorControllers.cs src\RgbController.cs src\AppConfigAndTasks.cs src\MainForm.cs src\Program.cs
```

## Supported Motherboards

| Brand & Controller | USB ID | Covered Series | Status |
|---|---|---|---|
| **Gigabyte / AORUS:** ITE IT5702, IT8297, IT5711, IT8950, GC-USB | `0x048D`: `5702`, `8297`, `5711`, `8950`<br>`0x0414`: `A100` | Z390, select B365/B450, A520, B550, X570, A620, B650, X670, B840, B850, X870/E, B460-Z890, TRX40/50 | **Hardware Verified** |
| **ASUS:** ROG, TUF, Prime, ProArt Aura USB | `0x0B05`: `18F3`, `1939`, `19AF`, `1AA6`, `1BED`<br>Addressable: `1867`, `1872`, `18A3`, `18A5`, `1889` | X570, B550, B650, X670, B850, X870, Z490, Z590, B660, Z690, B760, Z790, B860, Z890 | USB HID Protocol |
| **ASRock:** Polychrome USB | `0x26CE`: `0x01A2`, `0x01A6` | USB HID boards: B550, X570, B650, X670, B850, X870, Z590-Z890, DeskMini | USB HID Protocol |
| **MSI:** Mystic Light USB | `0x1462` · ~95 verified PIDs<br>`0x0DB0`: `0x0076` | Allowlisted 112/162/185-byte and 761-byte X870/B850/Z890 boards | Safety-Allowlisted USB HID |
| **Lenovo Legion:** Desktop | `0x17EF`: `0xC955` | Legion T5 / T7 desktop motherboards | USB HID Protocol |
| **Universal HID LampArray** | `UsagePage 0x0059`, `Usage 0x0001` | Standard USB-IF LampArray chassis and board controllers, keyboards and mice excluded | USB-IF Standard |

## Notes

- If **Settings → Personalization → Dynamic Lighting** is turned on, Windows may override motherboard colors; turn Dynamic Lighting off if colors reset.
- Legacy **SMBus / I2C-only** motherboards are intentionally excluded because SMBus access requires a kernel driver that conflicts with anti-cheat systems and Windows Defender.
- For **MSI Mystic Light**, due to MCU lockup risks on mismatched packet sizes, BoardRGB enforces strict PID allowlisting, exact feature-report length validation, and minimum firmware checks; unrecognized boards are untouched.

---

<details>
<summary>Command-line arguments</summary>

```powershell
# Open the UI
.\BoardRGB.exe

# Apply saved settings silently
.\BoardRGB.exe --apply

# Apply and save color, brightness, mode, and speed
.\BoardRGB.exe --color FFFFFF --brightness 65 --mode static --save
.\BoardRGB.exe --color 00D4FF --brightness 80 --mode pulse --speed 6 --save
.\BoardRGB.exe --color 9D4EDD --brightness 80 --mode dflash --speed 5 --save
.\BoardRGB.exe --mode cycle --brightness 70 --speed 5 --save
.\BoardRGB.exe --off

# Show hardware, Dynamic Lighting, and status info
.\BoardRGB.exe --info
.\BoardRGB.exe --status

# Install, reset defaults, and clean up
.\BoardRGB.exe --install-boot --color FFFFFF --brightness 65 --mode static --speed 5
.\BoardRGB.exe --reset-default
.\BoardRGB.exe --uninstall
.\BoardRGB.exe --uninstall-full
```

</details>

## License

[MIT](LICENSE) · v2.0 · Özkan Tanrıkulu 2026
