namespace AlienFx.Api;

/// <summary>
/// Logical keys of a per-key keyboard. A key is only identity: each device maps the keys it supports to its own light ids
/// (<see cref="AlienFxKnownDevice.KeyLightIds"/>), so other keyboards can plug in by supplying their own map. Which keys a device can
/// colour is reported by <see cref="AlienFxDeviceInfo.SupportedKeys"/>. The numeric values below up to 135 coincide with the light ids of the
/// Alienware Advanced keyboard (0D62:D2B0, from the AWCC metadata) but callers must not rely on that. Keys such as <c>Jp1</c> / <c>Uk1</c>
/// exist only on some physical layouts. <c>Space</c>, <c>UpArrow</c> and <c>DownArrow</c> are logical keys with no light id in the AWCC
/// metadata for 0D62:D2B0, so that keyboard does not support them.
/// </summary>
public enum AlienFxKey
{
	/// <summary>Escape key (light id 0).</summary>
	Escape = 0,

	/// <summary>F1 key (light id 1).</summary>
	F1 = 1,

	/// <summary>F2 key (light id 2).</summary>
	F2 = 2,

	/// <summary>F3 key (light id 3).</summary>
	F3 = 3,

	/// <summary>F4 key (light id 4).</summary>
	F4 = 4,

	/// <summary>F5 key (light id 5).</summary>
	F5 = 5,

	/// <summary>F6 key (light id 6).</summary>
	F6 = 6,

	/// <summary>F7 key (light id 7).</summary>
	F7 = 7,

	/// <summary>F8 key (light id 8).</summary>
	F8 = 8,

	/// <summary>F9 key (light id 9).</summary>
	F9 = 9,

	/// <summary>F10 key (light id 10).</summary>
	F10 = 10,

	/// <summary>F11 key (light id 11).</summary>
	F11 = 11,

	/// <summary>F12 key (light id 12).</summary>
	F12 = 12,

	/// <summary>Home key (light id 13).</summary>
	Home = 13,

	/// <summary>End key (light id 14).</summary>
	End = 14,

	/// <summary>Delete key (light id 15).</summary>
	Delete = 15,

	/// <summary>Speaker Mute key (light id 16).</summary>
	SpeakerMute = 16,

	/// <summary>Volume Down key (light id 17).</summary>
	VolumeDown = 17,

	/// <summary>Volume Up key (light id 18).</summary>
	VolumeUp = 18,

	/// <summary>Microphone Mute key (light id 19).</summary>
	MicrophoneMute = 19,

	/// <summary>` key (light id 20).</summary>
	Backtick = 20,

	/// <summary>1 key (light id 21).</summary>
	DigitOne = 21,

	/// <summary>2 key (light id 22).</summary>
	DigitTwo = 22,

	/// <summary>3 key (light id 23).</summary>
	DigitThree = 23,

	/// <summary>4 key (light id 24).</summary>
	DigitFour = 24,

	/// <summary>5 key (light id 25).</summary>
	DigitFive = 25,

	/// <summary>6 key (light id 26).</summary>
	DigitSix = 26,

	/// <summary>7 key (light id 27).</summary>
	DigitSeven = 27,

	/// <summary>8 key (light id 28).</summary>
	DigitEight = 28,

	/// <summary>9 key (light id 29).</summary>
	DigitNine = 29,

	/// <summary>0 key (light id 30).</summary>
	DigitZero = 30,

	/// <summary>- key (light id 31).</summary>
	Minus = 31,

	/// <summary>= key (light id 32).</summary>
	Equals = 32,

	/// <summary>JP1 key (light id 33).</summary>
	Jp1 = 33,

	/// <summary>Backspace key (light id 35).</summary>
	Backspace = 35,

	/// <summary>Tab key (light id 40).</summary>
	Tab = 40,

	/// <summary>Q key (light id 42).</summary>
	KeyQ = 42,

	/// <summary>W key (light id 43).</summary>
	KeyW = 43,

	/// <summary>E key (light id 44).</summary>
	KeyE = 44,

	/// <summary>R key (light id 45).</summary>
	KeyR = 45,

	/// <summary>T key (light id 46).</summary>
	KeyT = 46,

	/// <summary>Y key (light id 47).</summary>
	KeyY = 47,

	/// <summary>U key (light id 48).</summary>
	KeyU = 48,

	/// <summary>I key (light id 49).</summary>
	KeyI = 49,

	/// <summary>O key (light id 50).</summary>
	KeyO = 50,

	/// <summary>P key (light id 51).</summary>
	KeyP = 51,

	/// <summary>[ key (light id 52).</summary>
	LeftBracket = 52,

	/// <summary>] key (light id 53).</summary>
	RightBracket = 53,

	/// <summary>JP2 key (light id 54).</summary>
	Jp2 = 54,

	/// <summary>\ key (light id 55).</summary>
	Backslash = 55,

	/// <summary>JP3 key (light id 59).</summary>
	Jp3 = 59,

	/// <summary>Caps Lock key (light id 61).</summary>
	CapsLock = 61,

	/// <summary>A key (light id 62).</summary>
	KeyA = 62,

	/// <summary>S key (light id 63).</summary>
	KeyS = 63,

	/// <summary>D key (light id 64).</summary>
	KeyD = 64,

	/// <summary>F key (light id 65).</summary>
	KeyF = 65,

	/// <summary>G key (light id 66).</summary>
	KeyG = 66,

	/// <summary>H key (light id 67).</summary>
	KeyH = 67,

	/// <summary>J key (light id 68).</summary>
	KeyJ = 68,

	/// <summary>K key (light id 69).</summary>
	KeyK = 69,

	/// <summary>L key (light id 70).</summary>
	KeyL = 70,

	/// <summary>; key (light id 71).</summary>
	Semicolon = 71,

	/// <summary>' key (light id 72).</summary>
	Apostrophe = 72,

	/// <summary>UK1 key (light id 73).</summary>
	Uk1 = 73,

	/// <summary>Enter key (light id 74).</summary>
	Enter = 74,

	/// <summary>Left Shift key (light id 81).</summary>
	LeftShift = 81,

	/// <summary>UK2 key (light id 82).</summary>
	Uk2 = 82,

	/// <summary>Z key (light id 83).</summary>
	KeyZ = 83,

	/// <summary>X key (light id 84).</summary>
	KeyX = 84,

	/// <summary>C key (light id 85).</summary>
	KeyC = 85,

	/// <summary>V key (light id 86).</summary>
	KeyV = 86,

	/// <summary>B key (light id 87).</summary>
	KeyB = 87,

	/// <summary>N key (light id 88).</summary>
	KeyN = 88,

	/// <summary>M key (light id 89).</summary>
	KeyM = 89,

	/// <summary>, key (light id 90).</summary>
	Comma = 90,

	/// <summary>. key (light id 91).</summary>
	Period = 91,

	/// <summary>/ key (light id 92).</summary>
	Slash = 92,

	/// <summary>Right Shift key (light id 94).</summary>
	RightShift = 94,

	/// <summary>Left Ctrl key (light id 100).</summary>
	LeftCtrl = 100,

	/// <summary>Fn key (light id 101).</summary>
	Fn = 101,

	/// <summary>Left Windows key (light id 103).</summary>
	LeftWindows = 103,

	/// <summary>Left Alt key (light id 104).</summary>
	LeftAlt = 104,

	/// <summary>JP4 key (light id 105).</summary>
	Jp4 = 105,

	/// <summary>JP6 key (light id 107).</summary>
	Jp6 = 107,

	/// <summary>Right Windows key (light id 109).</summary>
	RightWindows = 109,

	/// <summary>JP5 key (light id 110).</summary>
	Jp5 = 110,

	/// <summary>Rigth Alt key (light id 111).</summary>
	RightAlt = 111,

	/// <summary>Rigth Ctrl key (light id 112).</summary>
	RightCtrl = 112,

	/// <summary>Page Up key (light id 114).</summary>
	PageUp = 114,

	/// <summary>Left Arrow key (light id 133).</summary>
	LeftArrow = 133,

	/// <summary>Page Down key (light id 134).</summary>
	PageDown = 134,

	/// <summary>Right Arrow key (light id 135).</summary>
	RightArrow = 135,

	/// <summary>Space bar. Not addressable on 0D62:D2B0 (no AWCC light id).</summary>
	Space = 1000,

	/// <summary>Up arrow. Not addressable on 0D62:D2B0 (no AWCC light id).</summary>
	UpArrow = 1001,

	/// <summary>Down arrow. Not addressable on 0D62:D2B0 (no AWCC light id).</summary>
	DownArrow = 1002,
}