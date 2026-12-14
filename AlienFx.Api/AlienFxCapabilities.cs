namespace AlienFx.Api;

/// <summary>
/// Describes one AlienFX controller the client has selected for writing.
/// </summary>
/// <param name="VendorId">USB vendor id.</param>
/// <param name="ProductId">USB product id.</param>
/// <param name="UsagePage">HID usage page of the selected collection.</param>
/// <param name="Usage">HID usage of the selected collection.</param>
/// <param name="ProtocolVersion">The single protocol version used for this device.</param>
/// <param name="DevicePath">Operating-system HID path.</param>
/// <param name="SupportedZones">Zones this device owns and will be written to.</param>
/// <param name="CanReadZoneColor">True when the live colour of a zone can be read back from this device.</param>
/// <param name="CanReadDeviceStatus">True when the device answers a ready/busy status query.</param>
/// <param name="SupportsPerKeyColors">True when keys can be coloured individually with <see cref="AlienFxClient.SetKeyColorsAsync"/>.</param>
/// <param name="SupportedKeys">The keys this device can colour individually (empty when it is not a per-key keyboard).</param>
public sealed record AlienFxDeviceInfo(
	int VendorId,
	int ProductId,
	int UsagePage,
	int Usage,
	AlienFxProtocolVersion ProtocolVersion,
	string DevicePath,
	IReadOnlyList<AlienFxZone> SupportedZones,
	bool CanReadZoneColor,
	bool CanReadDeviceStatus,
	bool SupportsPerKeyColors,
	IReadOnlyList<AlienFxKey> SupportedKeys);

/// <summary>
/// What the connected hardware can do.
/// </summary>
/// <param name="Devices">The devices selected for writing. Empty when none was found.</param>
/// <param name="Diagnostics">Why other Dell/Darfon HID devices were skipped, and other warnings.</param>
public sealed record AlienFxCapabilities(
	IReadOnlyList<AlienFxDeviceInfo> Devices,
	IReadOnlyList<string> Diagnostics)
{
	/// <summary>
	/// True when at least one selected device can report the live colour of a zone.
	/// No AlienFX protocol family currently supported offers a colour query, so this is false today;
	/// callers should persist what they applied rather than rely on readback.
	/// </summary>
	public bool CanReadZoneColor => Devices.Any(d => d.CanReadZoneColor);

	/// <summary>True when at least one selected device answers a ready/busy status query.</summary>
	public bool CanReadDeviceStatus => Devices.Any(d => d.CanReadDeviceStatus);

	/// <summary>True when at least one selected device accepts per-key colours.</summary>
	public bool SupportsPerKeyColors => Devices.Any(d => d.SupportsPerKeyColors);

	/// <summary>The keys that can be coloured individually, across all selected devices.</summary>
	public IReadOnlyList<AlienFxKey> SupportedKeys => Devices.SelectMany(d => d.SupportedKeys).Distinct().Order().ToArray();

	/// <summary>The zones that will actually be written, across all selected devices.</summary>
	public IReadOnlyList<AlienFxZone> SupportedZones => Devices.SelectMany(d => d.SupportedZones).Distinct().OrderBy(z => (int)z).ToArray();
}

/// <summary>
/// A device ready/busy status as reported by the controller.
/// </summary>
/// <param name="Raw">The raw status byte.</param>
/// <param name="IsReady">True when the controller is ready to accept a new command.</param>
public readonly record struct AlienFxDeviceStatus(byte Raw, bool IsReady);
