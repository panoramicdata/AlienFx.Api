[![NuGet version](https://img.shields.io/nuget/v/AlienFx.Api.svg)](https://www.nuget.org/packages/AlienFx.Api/)

[![Codacy Badge](https://app.codacy.com/project/badge/Grade/60d8306cca884f9fb740b0c0fb4b9690)](https://app.codacy.com/gh/panoramicdata/AlienFx.Api/dashboard)

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

# AlienFx.Api NuGet package

[![NuGet](https://img.shields.io/nuget/v/AlienFx.Api)](https://www.nuget.org/packages/AlienFx.Api/)

> **Need help with APIs or .NET?** Panoramic Data are experts in APIs and .NET, and we can help with your development. [Contact us](https://www.panoramicdata.com/contact-us) or see our [software services](https://www.panoramicdata.com/services/software).

A .NET 11.0 API client for controlling AlienFX lighting zones on Alienware systems.

Supports .NET 11.0.

## Status

This package provides:

- A production-ready `AlienFxClient` API surface.
- Built-in profiles including `AllWhite` and `PanoramicTeal`.
- Device-specific HID transport (HidSharp enumeration, native HID reports) with one protocol version per device.
- Unit tests for profile behavior, device selection and per-version packet generation.

Current limitation:

- `GetProfileAsync` returns the profile this client last applied, not the LED's live state. No supported AlienFX protocol can report zone colours; see [Reading state back](#reading-state-back).

## Installation

```powershell
Install-Package AlienFx.Api
```

## Requirements

- .NET 11.0 SDK/runtime.
- Windows.
- AlienFX-capable device.

## Quick Start

```csharp
using AlienFx.Api;

var client = new AlienFxClient();
await client.SetProfileAsync(AlienFxProfiles.AllWhite, CancellationToken.None);
```

## Main API

Required methods:

```csharp
public async Task<AlienFxProfile> GetProfileAsync(CancellationToken)

public async Task SetProfileAsync(AlienFxProfile, CancellationToken)
```

Additional convenience method:

```csharp
public async Task SetProfileAsync(string builtInProfileName, CancellationToken)
```

## Built-in Profiles

The package currently includes:

- `AllWhite`.
- `PanoramicTeal`.

You can also create your own:

```csharp
var profile = AlienFxProfiles.AllZonesSolid(AlienFxColor.FromHex("#FF6A00"), "WarmOrange");
await client.SetProfileAsync(profile, cancellationToken);
```

## Custom Profiles

```csharp
var custom = new AlienFxProfile(
    "KeyboardAndLogo",
    new Dictionary<AlienFxZone, AlienFxColor>
    {
        [AlienFxZone.LeftZone] = AlienFxColor.FromHex("#00FFFF"),
        [AlienFxZone.RightZone] = AlienFxColor.FromHex("#00FFFF"),
        [AlienFxZone.AlienFrontLogo] = AlienFxColor.FromHex("#FF00FF"),
    });

await client.SetProfileAsync(custom, cancellationToken);
```

## Which device is written to

AlienFx.Api writes only to the AlienFX lighting controller that owns the requested zone. It never broadcasts to
every Dell or Darfon HID device. For each HID collection with a Dell (`0x187C`) or Darfon (`0x0D62`) vendor id it:

1. looks the VID/PID up in a known-controller table (each entry names exactly one protocol version and a zone map);
2. checks the HID usage page (vendor defined, `0xFF00` and up), usage and report length for that protocol version;
3. sends packets in that one format only (no blind variants), to that device only.

Anything else is **skipped and logged** (see `AlienFxClient.Diagnostics` and `AlienFxClientOptions.Log`), never written to.

| Version | Typical hardware | Interface | Status |
| --- | --- | --- | --- |
| V2 | old Alienware | 9-byte output reports | writable |
| V3 | old Alienware | 12-byte output reports | writable |
| V4 | modern Alienware laptops (for example M16 R1, `187C:0551`) | 34-byte output reports | writable |
| V5 | Darfon RGB keyboards (for example `0D62:D2B0`) | 64-byte feature reports, usage `0xCC` | writable, needs a zone map |
| V6 to V8 | monitors, mice, external keyboards | 65-byte reports | recognised, not written |

Protocol families and the vendor/report-length/usage conventions are based on the public reverse-engineering work in
[alienfx-tools](https://github.com/T-Troll/alienfx-tools) (MIT) used as a reference; no code is copied. The built-in
known-device table only contains controllers verified against AWCC metadata or hardware (currently `187C:0551` and
`0D62:D2B0`). Contributions of verified VID/PIDs are welcome.

Inspect the selection:

```csharp
await using var client = new AlienFxClient();
var capabilities = await client.GetCapabilitiesAsync(CancellationToken.None);
foreach (var device in capabilities.Devices)
{
    Console.WriteLine($"{device.VendorId:X4}:{device.ProductId:X4} usage {device.UsagePage:X4}/{device.Usage:X4} {device.ProtocolVersion} zones: {string.Join(", ", device.SupportedZones)}");
}
```

Zones that no selected device owns are ignored and noted in `Diagnostics`. If no selected device owns any zone of a
profile, `SetProfileAsync` throws (unless `ThrowIfDeviceNotFound` is false).

### Controllers that are not in the table

Off by default, two opt-in options:

```csharp
// Exact: you know the VID, PID and protocol version.
var options = new AlienFxClientOptions
{
    AdditionalKnownDevices = [new AlienFxKnownDevice(0x187C, 0x0522, AlienFxProtocolVersion.V3, "My laptop")],
};

// Heuristic: accept an unknown Dell/Darfon PID if its usage page, usage and report length identify a protocol version.
var guessing = new AlienFxClientOptions { AllowUnknownDevices = true };
```

`AlienFxClientOptions.ZoneLightIds` overrides the zone-to-light-id map (required for per-key V5 keyboards).

## Reading state back

`AlienFxCapabilities.CanReadZoneColor` and `AlienFxClient.TryGetZoneColorAsync` exist so callers can ask. **Today the
answer is no on every supported protocol**: the AlienFX status queries (V2 to V5) report only ready or busy, not the
colour of a zone, so `TryGetZoneColorAsync` returns `null`. Where a status query exists
(`CanReadDeviceStatus`), `GetDeviceStatusAsync` returns it.

To restore colours on exit, remember what you applied (or what your own settings say) and re-apply it; do not rely on
reading the LED. On an Alienware M16 R1 (`187C:0551`, V4) the status query works and the colour query does not.

## Close Alienware Command Center first

Alienware Command Center (AWCC, `AWCC*` and `AlienFXSubAgent` processes) re-applies its own lighting and can overwrite
what this library writes, even though the writes are accepted. Whether a write was overridden cannot be detected from
the hardware, so the library does the next best thing:

- it detects the running AWCC processes and adds a warning to `AlienFxClient.Diagnostics`;
- set `ThrowIfAwccRunning = true` to throw `AlienFxAwccConflictException` instead of writing.

AlienFx.Api **never closes or kills AWCC**. Close it from its own UI (and, if needed, stop its services yourself) before running your app.

## Error Handling

Typical failures:

- No supported AlienFX controller found, or none owns a zone in the profile (`InvalidOperationException`; the message lists why devices were skipped).
- A device rejected a report (`InvalidOperationException`).
- AWCC running with `ThrowIfAwccRunning` (`AlienFxAwccConflictException`).
- Unsupported platform (non-Windows).

## Tests

Unit tests use a fake HID layer. One real-hardware test (sets the Alien back logo, then restores it) is skipped unless
`ALIENFX_HARDWARE_TESTS=1` is set on an Alienware laptop.

## Development

Build and test:

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
```

Package output goes to `artifacts/`.

## Design and Roadmap

- Architecture and design principles: `DESIGN.md`
- Delivery plan to full coverage and Codacy A: `PLAN.md`
- Current machine/profile posterity snapshot: `CURRENT-STATE.md`

## License

MIT
