# Changelog

## 1.1.0

### Fixed

- Packets are no longer sent to every writable Dell (`0x187C`) or Darfon (`0x0D62`) HID device, and no longer in several blind variants. Each zone is written only to the lighting controller that owns it, using exactly one protocol version.
- Unknown Dell or Darfon devices are skipped and logged, never written to.

### Added

- Known-controller table (VID/PID, protocol version, zone map) and device identification by vendor-defined usage page, usage and report length. Protocol versions V2, V3, V4 and V5 are written; V6 to V8 are recognised but not written.
- `AlienFxClient.GetCapabilitiesAsync`, `AlienFxCapabilities`, `AlienFxDeviceInfo`, `AlienFxProtocolVersion`.
- `AlienFxClient.TryGetZoneColorAsync` and `CanReadZoneColor`. No supported protocol offers a colour query, so this returns null today and the capability is false.
- `AlienFxClient.GetDeviceStatusAsync` (ready/busy status query for V2 to V5).
- `AlienFxClient.Diagnostics` and `AlienFxClientOptions.Log`.
- Opt-in escape hatches: `AllowUnknownDevices`, `AdditionalKnownDevices`, `ZoneLightIds`.
- Alienware Command Center detection: a diagnostic warning, or `AlienFxAwccConflictException` with `ThrowIfAwccRunning`. AWCC is never closed.
- `AlienFxZone.StadiumTop` and `AlienFxZone.StadiumBottom` (lid light bars on newer laptops).
- Fake-HID unit tests; a real-hardware test gated by `ALIENFX_HARDWARE_TESTS=1`.

- Alienware Advanced keyboard (`0D62:D2B0`, V5) support: `Keyboard` and AWCC group zones (`KeyboardFunctionKeys`, `KeyboardNumbers`, `KeyboardQwer`, `KeyboardWasd`), per-key `AlienFxKey` and `AlienFxClient.SetKeyColorsAsync`. Only its `0xCC` lighting collection is written.
- Logical per-key API: `AlienFxKey` (digits, Enter, Space, Escape, F1 to F12, letters, arrows, PageUp/PageDown), per-device `KeyLightIds` maps, `SupportedKeys` capability, and a batch `SetKeyColorsAsync` that packs 15 keys of any colours per V5 report. No firmware per-key animation exists in V5; callers animate.
- `AlienFxZone.PowerButton` is writable on `187C:0551` as an opt-in volatile colour; it is excluded from built-in and all-zones profiles (`AlienFxProtocol.GetDefaultLightingZones`).

### Changed

- `AllZonesSolid` (and built-in profiles) no longer include `PowerButton`.
- Merged main's NuGet governance changes (net11.0, Windows CI, xunit v3); the legacy `AlienFxUsbTransport` and its tests were replaced by the new transport and its tests.

- `AlienFxClientOptions.VendorId` is now an optional filter (default null) and `ProductId` an optional filter; `ReportLength` was removed (the length follows the protocol version).
- Output and feature reports are sent with `HidD_SetOutputReport` / `HidD_SetFeature`; HidSharp is used for enumeration only.
- The Windows-only check moved to the real transport so the client can be unit tested on any OS.
- Power button and macro keys are no longer written on V2/V3 devices (their command sequences differ and are unverified).
- Version is now 1.1 (`version.json`).

## 1.0.1

- Initial public release.
