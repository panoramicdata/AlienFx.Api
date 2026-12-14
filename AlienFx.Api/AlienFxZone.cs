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
	/// <summary>
	/// The power indicator LED. Opt-in: never part of built-in or all-zones profiles, only written when a profile names it.
	/// Where it also shows AC and battery state, the colour overrides that indication until the firmware or AWCC re-applies it.
	/// </summary>
	PowerButton = 11,
	AlienBackLogo = 12,
	TouchPad = 13,

	/// <summary>Upper lid light bar ("StadiumT" in AWCC metadata) on newer laptops.</summary>
	StadiumTop = 14,

	/// <summary>Lower lid light bar ("StadiumB" in AWCC metadata) on newer laptops.</summary>
	StadiumBottom = 15,

	/// <summary>Every key of the Advanced (per-key) keyboard. Applied before the keyboard groups, which override it.</summary>
	Keyboard = 16,

	/// <summary>F1 to F12 on the Advanced keyboard (AWCC group).</summary>
	KeyboardFunctionKeys = 17,

	/// <summary>The number row 1 to 0 on the Advanced keyboard (AWCC group).</summary>
	KeyboardNumbers = 18,

	/// <summary>Q, W, E, R on the Advanced keyboard (AWCC group).</summary>
	KeyboardQwer = 19,

	/// <summary>W, A, S, D on the Advanced keyboard (AWCC group). Overrides <see cref="KeyboardQwer"/> for W.</summary>
	KeyboardWasd = 20,
}
