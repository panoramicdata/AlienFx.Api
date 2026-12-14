namespace AlienFx.Api;

/// <summary>
/// Options used by <see cref="AlienFxClient"/>.
/// </summary>
public sealed class AlienFxClientOptions
{
	/// <summary>
	/// Optional vendor id filter. When set, only devices with this vendor id are considered.
	/// Default (null) considers Dell (0x187C) and Darfon (0x0D62) devices that match the known-device table.
	/// </summary>
	public int? VendorId { get; init; }

	/// <summary>Optional product id filter. When set, only devices with this product id are considered.</summary>
	public int? ProductId { get; init; }

	/// <summary>Maximum time to wait for a controller to report ready between commands.</summary>
	public int ReadyDelayMilliseconds { get; init; } = 35;

	/// <summary>Throw when no supported device (or no device owning a requested zone) is found.</summary>
	public bool ThrowIfDeviceNotFound { get; init; } = true;

	/// <summary>The profile reported by <see cref="AlienFxClient.GetProfileAsync"/> before anything is applied.</summary>
	public AlienFxProfile InitialProfile { get; init; } = AlienFxProfiles.AllWhite;

	/// <summary>
	/// Escape hatch, off by default. When true, a Dell or Darfon HID device whose product id is not in the known
	/// table is still driven if its vendor usage page, usage and report length identify a supported protocol version.
	/// Use <see cref="AdditionalKnownDevices"/> instead when you know the exact VID/PID/version.
	/// </summary>
	public bool AllowUnknownDevices { get; init; }

	/// <summary>Extra devices to treat as known, taking precedence over the built-in table.</summary>
	public IReadOnlyList<AlienFxKnownDevice> AdditionalKnownDevices { get; init; } = [];

	/// <summary>
	/// Overrides the zone-to-light-id map for every selected device. Needed for unknown devices, and for
	/// per-key controllers (protocol V5) which have no built-in zone map.
	/// </summary>
	public IReadOnlyDictionary<AlienFxZone, IReadOnlyList<int>>? ZoneLightIds { get; init; }

	/// <summary>
	/// When true, throw <see cref="AlienFxAwccConflictException"/> before writing if Alienware Command Center is running.
	/// When false (default) a warning is added to <see cref="AlienFxClient.Diagnostics"/> instead.
	/// </summary>
	public bool ThrowIfAwccRunning { get; init; }

	/// <summary>Optional sink for diagnostic messages (device skipped, AWCC detected, and so on).</summary>
	public Action<string>? Log { get; init; }
}
