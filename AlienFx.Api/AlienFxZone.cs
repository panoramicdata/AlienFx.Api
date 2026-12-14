namespace AlienFx.Api;

/// <summary>
/// Known lighting zones from the reverse-engineered AlienFX protocol.
/// </summary>
public enum AlienFxZone
{
	LeftZone = 1,
	LeftMiddleZone = 2,
	RightZone = 3,
	RightMiddleZone = 4,
	MacroKeys = 5,
	AlienFrontLogo = 6,
	LeftPanelTop = 7,
	LeftPanelBottom = 8,
	RightPanelTop = 9,
	RightPanelBottom = 10,
	PowerButton = 11,
	AlienBackLogo = 12,
	TouchPad = 13,

	/// <summary>Upper lid light bar ("StadiumT" in AWCC metadata) on newer laptops.</summary>
	StadiumTop = 14,

	/// <summary>Lower lid light bar ("StadiumB" in AWCC metadata) on newer laptops.</summary>
	StadiumBottom = 15,
}
