namespace AlienFx.Api;

/// <summary>
/// AlienFX lighting protocol families ("API versions"). Each physical controller speaks exactly one of these.
/// </summary>
public enum AlienFxProtocolVersion
{
	/// <summary>Legacy 9-byte output reports with 4-bit-per-channel colours.</summary>
	V2 = 2,

	/// <summary>Legacy 12-byte output reports with 8-bit-per-channel colours.</summary>
	V3 = 3,

	/// <summary>34-byte output reports (modern Alienware laptops and desktops).</summary>
	V4 = 4,

	/// <summary>64-byte feature reports on a vendor usage 0xCC collection (Darfon RGB keyboards).</summary>
	V5 = 5,

	/// <summary>65-byte reports (monitors). Recognised but not driven by this release.</summary>
	V6 = 6,

	/// <summary>65-byte reports (mice). Recognised but not driven by this release.</summary>
	V7 = 7,

	/// <summary>65-byte reports (external keyboards). Recognised but not driven by this release.</summary>
	V8 = 8,
}
