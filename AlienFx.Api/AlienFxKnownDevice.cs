namespace AlienFx.Api;

/// <summary>
/// An AlienFX lighting controller that the library is allowed to write to.
/// </summary>
/// <param name="VendorId">USB vendor id (0x187C Dell/Alienware or 0x0D62 Darfon).</param>
/// <param name="ProductId">USB product id.</param>
/// <param name="Version">The one protocol version this controller speaks.</param>
/// <param name="Name">Human-readable name for diagnostics.</param>
/// <param name="ZoneLightIds">
/// Optional map from <see cref="AlienFxZone"/> to the controller's light ids. Zones that are not mapped are
/// never written to this controller. When null, the protocol family's default map (if any) is used.
/// </param>
public sealed record AlienFxKnownDevice(
	int VendorId,
	int ProductId,
	AlienFxProtocolVersion Version,
	string Name,
	IReadOnlyDictionary<AlienFxZone, IReadOnlyList<int>>? ZoneLightIds = null)
{
	/// <summary>
	/// Map from logical key to this controller's light id, for per-key devices. Null when the device is not a per-key keyboard.
	/// Keys not in the map are unsupported by this device and are never written.
	/// </summary>
	public IReadOnlyDictionary<AlienFxKey, int>? KeyLightIds { get; init; }

	/// <summary>True when keys can be coloured individually through <see cref="AlienFxClient.SetKeyColorsAsync"/>.</summary>
	public bool SupportsPerKeyColors => KeyLightIds is { Count: > 0 };
}
