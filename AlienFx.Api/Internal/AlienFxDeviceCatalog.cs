namespace AlienFx.Api.Internal;

/// <summary>
/// Decides whether a HID collection is an AlienFX lighting controller we may write to, and which protocol it speaks.
/// </summary>
/// <remarks>
/// Protocol families and the vendor / report-length / usage conventions follow the public reverse-engineering work of
/// the alienfx-tools project (T-Troll, MIT licence), used as a reference only; no code is copied.
/// </remarks>
internal static class AlienFxDeviceCatalog
{
	public const int DellVendorId = 0x187C;
	public const int DarfonVendorId = 0x0D62;

	/// <summary>First usage page of the vendor-defined range.</summary>
	public const int VendorDefinedUsagePageMin = 0xFF00;

	/// <summary>Usage of the V5 (Darfon) lighting collection.</summary>
	public const int V5Usage = 0xCC;

	public static readonly IReadOnlyList<int> CandidateVendorIds = [DellVendorId, DarfonVendorId];

	private static readonly IReadOnlyDictionary<AlienFxZone, IReadOnlyList<int>> LegacyMaskZones = new Dictionary<AlienFxZone, IReadOnlyList<int>>
	{
		[AlienFxZone.RightZone] = [0],
		[AlienFxZone.RightMiddleZone] = [1],
		[AlienFxZone.LeftMiddleZone] = [2],
		[AlienFxZone.LeftZone] = [3],
		[AlienFxZone.AlienBackLogo] = [5],
		[AlienFxZone.AlienFrontLogo] = [6],
		[AlienFxZone.TouchPad] = [7],
		[AlienFxZone.LeftPanelBottom] = [10],
		[AlienFxZone.RightPanelBottom] = [11],
		[AlienFxZone.LeftPanelTop] = [12],
		[AlienFxZone.RightPanelTop] = [13],
	};

	/// <summary>
	/// Controllers verified against AWCC metadata or real hardware. Extend through
	/// <see cref="AlienFxClientOptions.AdditionalKnownDevices"/> or by contributing entries here.
	/// </summary>
	public static readonly IReadOnlyList<AlienFxKnownDevice> KnownDevices =
	[
		// Alienware M16 R1 main lighting controller (AWCC model 0x1101): Alienhead, StadiumT, StadiumB, Power.
		// The power LED (light id 4) is mapped but opt-in: no default profile names it (see AlienFxProtocol.GetDefaultLightingZones).
		new AlienFxKnownDevice(
			DellVendorId,
			0x0551,
			AlienFxProtocolVersion.V4,
			"Alienware M16 R1 lighting controller",
			new Dictionary<AlienFxZone, IReadOnlyList<int>>
			{
				[AlienFxZone.AlienBackLogo] = [2],
				[AlienFxZone.StadiumTop] = [0],
				[AlienFxZone.StadiumBottom] = [1],
				[AlienFxZone.PowerButton] = [4],
			}),

		// Alienware M16 R1 Advanced keyboard (per-key, V5). Only the usage 0xCC feature-report collection is written.
		// Light ids come from the AWCC metadata (0x1101_AdvKB); the groups mirror AWCC's own key groups.
		new AlienFxKnownDevice(
			DarfonVendorId,
			0xD2B0,
			AlienFxProtocolVersion.V5,
			"Alienware Advanced keyboard (per-key)",
			AdvancedKeyboardZones())
		{
			KeyLightIds = Enum.GetValues<AlienFxKey>().Where(k => (int)k < 1000).ToDictionary(k => k, k => (int)k),
		},
	];

	private static Dictionary<AlienFxZone, IReadOnlyList<int>> AdvancedKeyboardZones() => new()
	{
		[AlienFxZone.Keyboard] = Enum.GetValues<AlienFxKey>().Where(k => (int)k < 1000).Select(k => (int)k).ToArray(),
		[AlienFxZone.KeyboardFunctionKeys] = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12],
		[AlienFxZone.KeyboardNumbers] = [21, 22, 23, 24, 25, 26, 27, 28, 29, 30],
		[AlienFxZone.KeyboardQwer] = [42, 43, 44, 45],
		[AlienFxZone.KeyboardWasd] = [43, 62, 63, 64],
	};

	public static AlienFxClassification Classify(HidDeviceDescriptor device, AlienFxClientOptions options)
	{
		var known = FindKnown(device, options);
		var (version, name, skipReason) = Identify(device, known, options);
		if (version is null)
		{
			return AlienFxClassification.Skip(skipReason);
		}

		var rejection = RejectReason(version.Value, name, device);
		if (rejection.Length > 0)
		{
			return AlienFxClassification.Skip(rejection);
		}

		var zones = ResolveZones(version.Value, known, options);
		if (zones.Count == 0 && known?.KeyLightIds is not { Count: > 0 })
		{
			return AlienFxClassification.Skip($"{Describe(device)} skipped: {name} has no zone map (provide AlienFxClientOptions.ZoneLightIds).");
		}

		return new AlienFxClassification(true, version.Value, zones, name, string.Empty) { KeyLightIds = known?.KeyLightIds };
	}

	/// <summary>Works out the protocol version from the table, or from the interface shape when unknown devices are allowed.</summary>
	private static (AlienFxProtocolVersion? Version, string Name, string SkipReason) Identify(
		HidDeviceDescriptor device,
		AlienFxKnownDevice? known,
		AlienFxClientOptions options)
	{
		if (known is not null)
		{
			return (known.Version, known.Name, string.Empty);
		}

		if (!options.AllowUnknownDevices)
		{
			return (null, string.Empty, $"{Describe(device)} skipped: product id is not a known AlienFX controller (set AllowUnknownDevices to override).");
		}

		var inferred = InferVersion(device);
		return inferred is null
			? (null, string.Empty, $"{Describe(device)} skipped: unknown product id and its usage page/usage/report lengths do not identify a protocol version.")
			: (inferred, "unknown (AllowUnknownDevices)", string.Empty);
	}

	/// <summary>Returns why a device of this version must not be written, or an empty string when it may be.</summary>
	private static string RejectReason(AlienFxProtocolVersion version, string name, HidDeviceDescriptor device)
	{
		if (!AlienFxProtocol.IsWritable(version))
		{
			return $"{Describe(device)} skipped: recognised as protocol {version} ({name}) but writing that protocol is not supported.";
		}

		return MatchesInterface(version, device)
			? string.Empty
			: $"{Describe(device)} skipped: not the {version} lighting interface of {name} (wrong usage page/usage/report length).";
	}
	public static string Describe(HidDeviceDescriptor device) =>
		$"HID {device.VendorId:X4}:{device.ProductId:X4} usage {device.UsagePage:X4}/{device.Usage:X4} out={device.OutputReportLength} feat={device.FeatureReportLength}";

	/// <summary>True when the collection has the usage and report sizes required by <paramref name="version"/>.</summary>
	public static bool MatchesInterface(AlienFxProtocolVersion version, HidDeviceDescriptor device)
	{
		if (device.UsagePage < VendorDefinedUsagePageMin)
		{
			return false;
		}

		return version switch
		{
			AlienFxProtocolVersion.V2 => device.OutputReportLength == AlienFxProtocol.V2ReportLength,
			AlienFxProtocolVersion.V3 => device.OutputReportLength == AlienFxProtocol.V3ReportLength,
			AlienFxProtocolVersion.V4 => device.OutputReportLength == AlienFxProtocol.V4ReportLength,
			AlienFxProtocolVersion.V5 => device.Usage == V5Usage && device.OutputReportLength == 0 && device.FeatureReportLength == AlienFxProtocol.V5ReportLength,
			_ => false,
		};
	}

	/// <summary>Infers a protocol version for an unknown device from its vendor and interface shape.</summary>
	public static AlienFxProtocolVersion? InferVersion(HidDeviceDescriptor device)
	{
		if (device.UsagePage < VendorDefinedUsagePageMin)
		{
			return null;
		}

		if (device.VendorId == DarfonVendorId)
		{
			return device.Usage == V5Usage && device.OutputReportLength == 0 ? AlienFxProtocolVersion.V5 : null;
		}

		if (device.VendorId == DellVendorId)
		{
			return device.OutputReportLength switch
			{
				AlienFxProtocol.V2ReportLength => AlienFxProtocolVersion.V2,
				AlienFxProtocol.V3ReportLength => AlienFxProtocolVersion.V3,
				AlienFxProtocol.V4ReportLength => AlienFxProtocolVersion.V4,
				65 => AlienFxProtocolVersion.V6,
				_ => null,
			};
		}

		return null;
	}

	private static AlienFxKnownDevice? FindKnown(HidDeviceDescriptor device, AlienFxClientOptions options) =>
		options.AdditionalKnownDevices.FirstOrDefault(k => k.VendorId == device.VendorId && k.ProductId == device.ProductId)
		?? KnownDevices.FirstOrDefault(k => k.VendorId == device.VendorId && k.ProductId == device.ProductId);

	private static IReadOnlyDictionary<AlienFxZone, IReadOnlyList<int>> ResolveZones(
		AlienFxProtocolVersion version,
		AlienFxKnownDevice? known,
		AlienFxClientOptions options)
	{
		if (options.ZoneLightIds is { Count: > 0 })
		{
			return options.ZoneLightIds;
		}

		if (known?.ZoneLightIds is not null)
		{
			return known.ZoneLightIds;
		}

		// Only the legacy mask protocols share a model-independent light layout.
		return version is AlienFxProtocolVersion.V2 or AlienFxProtocolVersion.V3
			? LegacyMaskZones
			: new Dictionary<AlienFxZone, IReadOnlyList<int>>();
	}
}

/// <summary>The outcome of classifying one HID collection.</summary>
internal sealed record AlienFxClassification(
	bool Accepted,
	AlienFxProtocolVersion Version,
	IReadOnlyDictionary<AlienFxZone, IReadOnlyList<int>> Zones,
	string Name,
	string SkipReason)
{
	public IReadOnlyDictionary<AlienFxKey, int>? KeyLightIds { get; init; }

	public static AlienFxClassification Skip(string reason) =>
		new(false, default, new Dictionary<AlienFxZone, IReadOnlyList<int>>(), string.Empty, reason);
}
