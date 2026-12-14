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
	IReadOnlyDictionary<AlienFxZone, IReadOnlyList<int>>? ZoneLightIds = null);
