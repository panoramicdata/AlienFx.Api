using AlienFx.Api.Internal;
using Xunit;

namespace AlienFx.Api.Test;

public sealed class AlienFxDeviceSelectionTests
{
	private const string M16 = "m16";
	private const string Keyboard = "kb";
	private const string KeyboardCol01 = "kb-col01";
	private const string KeyboardCol03 = "kb-col03";
	private const string KeyboardCol04 = "kb-col04";
	private const string Dock = "dock";
	private const string UnknownDell = "unknown-dell";

	private static readonly IReadOnlyList<string> NoAwcc = [];

	private static FakeHidLayer Laptop() => new FakeHidLayer()
		.Add(M16, 0x187C, 0x0551, 0xFF00, 0x01, 34, 34, 0)
		.Add(Keyboard, 0x0D62, 0xD2B0, 0xFF89, 0xCC, 0, 0, 64)
		.Add(KeyboardCol01, 0x0D62, 0xD2B0, 0xFF89, 0x10, 0, 0, 17)
		.Add(KeyboardCol03, 0x0D62, 0xD2B0, 0x0001, 0x06, 2, 37, 0)
		.Add(KeyboardCol04, 0x0D62, 0xD2B0, 0x000C, 0x01, 0, 3, 0)
		.Add(Dock, 0x187C, 0x0B01, 0xFF00, 0x01, 34, 34, 0)
		.Add(UnknownDell, 0x187C, 0x9999, 0xFF00, 0x01, 34, 34, 0);

	private static AlienFxHidTransport Transport(FakeHidLayer hid, AlienFxClientOptions? options = null, IReadOnlyList<string>? awcc = null) =>
		new(options ?? new AlienFxClientOptions { ReadyDelayMilliseconds = 5 }, hid, () => awcc ?? NoAwcc);

	[Fact]
	public async Task OnlyTheDeviceOwningTheZoneReceivesWrites()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var written = await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromRgb(1, 2, 3) },
			TestContext.Current.CancellationToken);

		Assert.Equal([AlienFxZone.AlienBackLogo], written);
		Assert.True(hid.WriteCount(M16) > 0);
		Assert.Equal(0, hid.WriteCount(Keyboard));
		Assert.Equal(0, hid.WriteCount(Dock));
		Assert.Equal(0, hid.WriteCount(UnknownDell));
	}

	[Fact]
	public async Task V4Device_ReceivesOnlyOutputReportsInTheV4Format()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromRgb(1, 2, 3) },
			TestContext.Current.CancellationToken);

		var writes = hid.Writes[M16];
		Assert.All(writes, w => Assert.Equal("output", w.Kind));
		Assert.All(writes, w => Assert.Equal(34, w.Report.Length));
		Assert.Contains(writes, w => w.Report[2] == 0x27 && w.Report[3] == 1 && w.Report[4] == 2 && w.Report[5] == 3 && w.Report[7] == 1 && w.Report[8] == 2);
		Assert.Equal(1, writes.Count(w => w.Report[2] == 0x27));
	}

	[Fact]
	public async Task UnknownDellPid_ReceivesNoWritesAndIsLogged()
	{
		var hid = Laptop();
		var logged = new List<string>();
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, Log = logged.Add };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);
		await transport.ApplyAsync(AllZones(), TestContext.Current.CancellationToken);

		Assert.Equal(0, hid.WriteCount(UnknownDell));
		Assert.Equal(0, hid.WriteCount(Dock));
		Assert.Contains(logged, m => m.Contains("187C:9999") && m.Contains("not a known AlienFX controller", StringComparison.OrdinalIgnoreCase));
		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("187C:0B01"));
	}

	[Fact]
	public async Task KnownPidOnWrongInterface_IsSkipped()
	{
		var hid = new FakeHidLayer()
			.Add("wrong-usage", 0x187C, 0x0551, 0x0001, 0x06, 34, 34, 0)
			.Add("wrong-length", 0x187C, 0x0551, 0xFF00, 0x01, 12, 12, 0);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, ThrowIfDeviceNotFound = false };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.Empty(transport.Capabilities.Devices);
		Assert.Equal(0, hid.WriteCount("wrong-usage") + hid.WriteCount("wrong-length"));
	}

	[Fact]
	public async Task NoSupportedDevice_ThrowsWithDiagnostics()
	{
		var hid = new FakeHidLayer().Add(UnknownDell, 0x187C, 0x9999, 0xFF00, 0x01, 34, 34, 0);
		await using var transport = Transport(hid);

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => transport.EnsureConnectedAsync(TestContext.Current.CancellationToken));
		Assert.Contains("187C:9999", ex.Message);
		Assert.Equal(0, hid.WriteCount(UnknownDell));
	}

	[Fact]
	public async Task AllowUnknownDevices_InfersVersionFromInterfaceShape()
	{
		var hid = new FakeHidLayer().Add(UnknownDell, 0x187C, 0x9999, 0xFF00, 0x01, 12, 12, 0);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, AllowUnknownDevices = true };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var device = Assert.Single(transport.Capabilities.Devices);
		Assert.Equal(AlienFxProtocolVersion.V3, device.ProtocolVersion);

		await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromRgb(9, 8, 7) },
			TestContext.Current.CancellationToken);

		var color = hid.Writes[UnknownDell].Single(w => w.Report[1] == 0x03);
		Assert.Equal(new byte[] { 0x02, 0x03, 1, 0, 0, 0x20, 9, 8, 7 }, color.Report[..9]);
	}

	[Fact]
	public async Task AllowUnknownDevices_DoesNotAcceptADevicesWhoseShapeIsUnrecognised()
	{
		var hid = new FakeHidLayer().Add("odd", 0x187C, 0x9999, 0x0001, 0x06, 8, 8, 0);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, AllowUnknownDevices = true, ThrowIfDeviceNotFound = false };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.Empty(transport.Capabilities.Devices);
		Assert.Equal(0, hid.WriteCount("odd"));
	}

	[Fact]
	public async Task AdditionalKnownDevices_SelectAnExactPidAndVersion()
	{
		var hid = new FakeHidLayer().Add("old", 0x187C, 0x0522, 0xFF00, 0x01, 9, 9, 0);
		var options = new AlienFxClientOptions
		{
			ReadyDelayMilliseconds = 5,
			AdditionalKnownDevices = [new AlienFxKnownDevice(0x187C, 0x0522, AlienFxProtocolVersion.V2, "test")],
		};
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.Equal(AlienFxProtocolVersion.V2, Assert.Single(transport.Capabilities.Devices).ProtocolVersion);
	}

	[Fact]
	public async Task OnlyDellAndDarfonVendorsAreEnumerated()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.All(hid.EnumeratedVendors, v => Assert.Contains(v, new[] { 0x187C, 0x0D62 }));
	}

	[Fact]
	public async Task UnopenableDevice_IsSkippedNotWritten()
	{
		var hid = Laptop();
		hid.Unopenable.Add(M16);
		hid.Unopenable.Add(Keyboard);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, ThrowIfDeviceNotFound = false };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.Empty(transport.Capabilities.Devices);
		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("could not be opened"));
	}

	[Fact]
	public async Task V4Device_ReportsCapabilities_NoColourReadbackButStatus()
	{
		await using var transport = Transport(Laptop());
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var capabilities = transport.Capabilities;
		Assert.Equal(2, capabilities.Devices.Count);
		var device = Assert.Single(capabilities.Devices, d => d.ProductId == 0x0551);
		Assert.Equal(AlienFxProtocolVersion.V4, device.ProtocolVersion);
		Assert.Equal(0x187C, device.VendorId);
		Assert.Equal(0x0551, device.ProductId);
		Assert.Equal(0xFF00, device.UsagePage);
		Assert.False(device.CanReadZoneColor);
		Assert.True(device.CanReadDeviceStatus);
		Assert.False(capabilities.CanReadZoneColor);
		Assert.True(capabilities.CanReadDeviceStatus);
		Assert.Equal([AlienFxZone.PowerButton, AlienFxZone.AlienBackLogo, AlienFxZone.StadiumTop, AlienFxZone.StadiumBottom], device.SupportedZones);
		Assert.False(device.SupportsPerKeyColors);
		Assert.True(capabilities.SupportsPerKeyColors);
		Assert.Contains(AlienFxZone.Keyboard, capabilities.SupportedZones);

		Assert.Null(await transport.TryReadZoneColorAsync(AlienFxZone.AlienBackLogo, TestContext.Current.CancellationToken));
		var status = await transport.TryReadStatusAsync(AlienFxZone.AlienBackLogo, TestContext.Current.CancellationToken);
		Assert.True(status?.IsReady);
		Assert.Null(await transport.TryReadStatusAsync(AlienFxZone.LeftZone, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task AwccRunning_AddsWarning_AndNeverBlocksByDefault()
	{
		await using var transport = Transport(Laptop(), awcc: ["AWCC", "AlienFXSubAgent"]);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("Alienware Command Center") && m.Contains("AlienFXSubAgent"));
		Assert.NotEmpty(transport.Capabilities.Devices);
	}

	[Fact]
	public async Task AwccRunning_ThrowsWhenRequested_WithoutWriting()
	{
		var hid = Laptop();
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, ThrowIfAwccRunning = true };
		await using var transport = Transport(hid, options, awcc: ["AWCC"]);

		await Assert.ThrowsAsync<AlienFxAwccConflictException>(() => transport.EnsureConnectedAsync(TestContext.Current.CancellationToken));
		Assert.Equal(0, hid.WriteCount(M16));
	}

	[Fact]
	public async Task V3Device_UsesLegacyMaskMap_AndSkipsUnmappedZones()
	{
		var hid = new FakeHidLayer().Add("v3", 0x187C, 0x0522, 0xFF00, 0x01, 12, 12, 0);
		var options = new AlienFxClientOptions
		{
			ReadyDelayMilliseconds = 5,
			AdditionalKnownDevices = [new AlienFxKnownDevice(0x187C, 0x0522, AlienFxProtocolVersion.V3, "test")],
		};
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var written = await transport.ApplyAsync(AllZones(), TestContext.Current.CancellationToken);

		Assert.DoesNotContain(AlienFxZone.PowerButton, written);
		Assert.DoesNotContain(AlienFxZone.MacroKeys, written);
		Assert.Contains(AlienFxZone.LeftZone, written);
		Assert.All(hid.Writes["v3"], w => Assert.Equal(12, w.Report.Length));
	}

	[Fact]
	public async Task Keyboard_IsWrittenOnlyOnItsLightingCollection_WithV5FeatureReports()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var written = await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.Keyboard] = AlienFxColor.FromRgb(1, 2, 3) },
			TestContext.Current.CancellationToken);

		Assert.Equal([AlienFxZone.Keyboard], written);
		Assert.Equal(0, hid.WriteCount(M16));
		Assert.Equal(0, hid.WriteCount(KeyboardCol01));
		Assert.Equal(0, hid.WriteCount(KeyboardCol03));
		Assert.Equal(0, hid.WriteCount(KeyboardCol04));
		Assert.Equal(0, hid.WriteCount(Dock));
		var writes = hid.Writes[Keyboard];
		Assert.All(writes, w => Assert.Equal("feature", w.Kind));
		Assert.All(writes, w => Assert.Equal(64, w.Report.Length));
		Assert.All(writes, w => Assert.Equal(0xCC, w.Report[0]));
		Assert.Equal(0x94, writes[0].Report[1]);
		Assert.Equal(0x13, writes[^2].Report[2]);
		Assert.Equal(0x8B, writes[^1].Report[1]);

		var lit = KeyIds(writes);
		Assert.Equal(Enum.GetValues<AlienFxKey>().Where(k => (int)k < 1000).Select(k => (int)k).Order(), lit.Keys.Order());
		Assert.All(lit.Values, c => Assert.Equal(AlienFxColor.FromRgb(1, 2, 3), c));
		Assert.Equal(7, writes.Count(w => w.Report[1] == 0x8C && w.Report[2] == 0x02));
	}

	[Fact]
	public async Task KeyboardGroups_OverrideTheWholeKeyboardColour()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);
		var white = AlienFxColor.FromRgb(255, 255, 255);
		var red = AlienFxColor.FromRgb(255, 0, 0);
		var green = AlienFxColor.FromRgb(0, 255, 0);

		await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor>
			{
				[AlienFxZone.KeyboardWasd] = green,
				[AlienFxZone.Keyboard] = white,
				[AlienFxZone.KeyboardQwer] = red,
			},
			TestContext.Current.CancellationToken);

		var lit = KeyIds(hid.Writes[Keyboard]);
		Assert.Equal(white, lit[(int)AlienFxKey.Escape]);
		Assert.Equal(red, lit[(int)AlienFxKey.KeyQ]);
		Assert.Equal(green, lit[(int)AlienFxKey.KeyW]);
		Assert.Equal(green, lit[(int)AlienFxKey.KeyA]);
		Assert.Equal(AlienFxZone.KeyboardWasd > AlienFxZone.KeyboardQwer, true);
	}

	[Fact]
	public async Task SetKeys_WritesOnlyThoseKeysToTheKeyboard()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);
		var blue = AlienFxColor.FromRgb(0, 0, 255);

		var count = await transport.ApplyKeysAsync(
			new Dictionary<AlienFxKey, AlienFxColor> { [AlienFxKey.Escape] = blue, [AlienFxKey.RightArrow] = blue },
			TestContext.Current.CancellationToken);

		Assert.Equal(2, count);
		Assert.Equal(0, hid.WriteCount(M16));
		var lit = KeyIds(hid.Writes[Keyboard]);
		Assert.Equal([0, 135], lit.Keys.Order());
	}

	[Fact]
	public async Task SetKeys_WithoutPerKeyDevice_WritesNothing()
	{
		var hid = new FakeHidLayer().Add(M16, 0x187C, 0x0551, 0xFF00, 0x01, 34, 34, 0);
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var count = await transport.ApplyKeysAsync(new Dictionary<AlienFxKey, AlienFxColor> { [AlienFxKey.Escape] = AlienFxColor.FromRgb(1, 1, 1) }, TestContext.Current.CancellationToken);

		Assert.Equal(0, count);
		Assert.Equal(0, hid.WriteCount(M16));
	}

	[Fact]
	public async Task KeyboardOtherCollections_AreSkippedAndLogged()
	{
		await using var transport = Transport(Laptop());
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.Equal(3, transport.Capabilities.Diagnostics.Count(m => m.Contains("0D62:D2B0") && m.Contains("not the V5 lighting interface")));
	}

	[Fact]
	public async Task V5Keyboard_WithZoneOverride_UsesOverrideMap()
	{
		var hid = Laptop();
		var options = new AlienFxClientOptions
		{
			ReadyDelayMilliseconds = 5,
			ZoneLightIds = new Dictionary<AlienFxZone, IReadOnlyList<int>> { [AlienFxZone.LeftZone] = [0, 1] },
		};
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);
		await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.LeftZone] = AlienFxColor.FromRgb(5, 6, 7) },
			TestContext.Current.CancellationToken);

		var single = Assert.Single(hid.Writes, kv => kv.Value.Count > 0);
		Assert.Equal(Keyboard, single.Key);
		Assert.Equal([0, 1], KeyIds(single.Value).Keys.Order());
	}

	/// <summary>Decodes V5 colour reports into light id (zero-based) to colour.</summary>
	private static Dictionary<int, AlienFxColor> KeyIds(List<(string Kind, byte[] Report)> writes)
	{
		var result = new Dictionary<int, AlienFxColor>();
		foreach (var (_, report) in writes.Where(w => w.Report[1] == 0x8C && w.Report[2] == 0x02))
		{
			for (var offset = 4; offset + 3 < report.Length && report[offset] != 0; offset += 4)
			{
				result[report[offset] - 1] = new AlienFxColor(report[offset + 1], report[offset + 2], report[offset + 3]);
			}
		}

		return result;
	}
	[Fact]
	public async Task PowerButton_IsNotInDefaultProfiles()
	{
		Assert.DoesNotContain(AlienFxZone.PowerButton, AlienFxProtocol.GetDefaultLightingZones());
		Assert.DoesNotContain(AlienFxZone.PowerButton, AlienFxProfiles.AllWhite.ZoneColors.Keys);

		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);
		await transport.ApplyAsync(AlienFxProfiles.AllWhite.ZoneColors, TestContext.Current.CancellationToken);

		var setColors = hid.Writes[M16].Where(w => w.Report[2] == 0x27).ToArray();
		Assert.NotEmpty(setColors);
		Assert.DoesNotContain(setColors, w => w.Report[8..(8 + w.Report[7])].Contains((byte)4));
	}

	[Fact]
	public async Task PowerButton_WhenNamed_IsWrittenOnlyToTheControllerAsVolatileLightId4()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var written = await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.PowerButton] = AlienFxColor.FromRgb(9, 8, 7) },
			TestContext.Current.CancellationToken);

		Assert.Equal([AlienFxZone.PowerButton], written);
		Assert.Equal(0, hid.WriteCount(Keyboard));
		var writes = hid.Writes[M16];
		var set = Assert.Single(writes, w => w.Report[2] == 0x27);
		Assert.Equal(new byte[] { 9, 8, 7, 0, 1, 4 }, set.Report[3..9]);
		// No firmware power-profile programming (0x22 power command), only the ordinary control sequence.
		Assert.DoesNotContain(writes, w => w.Report[2] == 0x22);
		Assert.Equal(new byte[] { 4, 1, 3 }, writes.Where(w => w.Report[2] == 0x21).Select(w => w.Report[4]).ToArray());
		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("PowerButton") && m.Contains("AC/battery"));
	}
	[Fact]
	public async Task SetKeys_BatchesDistinctColoursIntoOneReportPerFifteenKeys()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);
		var cue = new Dictionary<AlienFxKey, AlienFxColor>
		{
			[AlienFxKey.DigitOne] = AlienFxColor.FromRgb(255, 255, 255),
			[AlienFxKey.DigitTwo] = AlienFxColor.FromRgb(0, 0, 0),
			[AlienFxKey.DigitThree] = AlienFxColor.FromRgb(0, 0, 0),
			[AlienFxKey.DigitFour] = AlienFxColor.FromRgb(0, 0, 0),
			[AlienFxKey.DigitFive] = AlienFxColor.FromRgb(0, 0, 0),
			[AlienFxKey.Enter] = AlienFxColor.FromRgb(0, 255, 0),
		};

		await transport.ApplyKeysAsync(cue, TestContext.Current.CancellationToken);

		var writes = hid.Writes[Keyboard];
		Assert.Single(writes, w => w.Report[1] == 0x8C && w.Report[2] == 0x02);
		Assert.Equal(5, writes.Count); // reset, status query, one colour report, loop, apply
		var lit = KeyIds(writes);
		Assert.Equal(AlienFxColor.FromRgb(0, 255, 0), lit[(int)AlienFxKey.Enter]);
		Assert.Equal(AlienFxColor.FromRgb(255, 255, 255), lit[(int)AlienFxKey.DigitOne]);

		var many = Enum.GetValues<AlienFxKey>().Where(k => (int)k < 1000).Take(20).ToDictionary(k => k, k => AlienFxColor.FromRgb((byte)((int)k + 1), 0, 0));
		hid.Writes[Keyboard].Clear();
		await transport.ApplyKeysAsync(many, TestContext.Current.CancellationToken);
		Assert.Equal(2, hid.Writes[Keyboard].Count(w => w.Report[1] == 0x8C && w.Report[2] == 0x02));
	}

	[Fact]
	public async Task SupportedKeys_AreReportedAndUnsupportedKeysAreIgnoredAndLogged()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		var supported = transport.Capabilities.SupportedKeys;
		AlienFxKey[] expected =
		[
			AlienFxKey.DigitZero, AlienFxKey.DigitNine, AlienFxKey.Enter, AlienFxKey.Escape, AlienFxKey.F1, AlienFxKey.F12,
			AlienFxKey.KeyA, AlienFxKey.KeyZ, AlienFxKey.LeftArrow, AlienFxKey.RightArrow, AlienFxKey.PageUp, AlienFxKey.PageDown,
		];
		Assert.All(expected, k => Assert.Contains(k, supported));
		Assert.DoesNotContain(AlienFxKey.Space, supported);
		Assert.DoesNotContain(AlienFxKey.UpArrow, supported);
		Assert.Empty(transport.Capabilities.Devices.Single(d => d.ProductId == 0x0551).SupportedKeys);

		var count = await transport.ApplyKeysAsync(
			new Dictionary<AlienFxKey, AlienFxColor> { [AlienFxKey.Space] = AlienFxColor.FromRgb(1, 1, 1) },
			TestContext.Current.CancellationToken);

		Assert.Equal(0, count);
		Assert.Equal(0, hid.WriteCount(Keyboard));
		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("Space") && m.Contains("not supported"));
	}

	[Fact]
	public async Task OtherPerKeyKeyboards_PlugInWithTheirOwnKeyMap()
	{
		var hid = new FakeHidLayer().Add("other", 0x0D62, 0x1234, 0xFF89, 0xCC, 0, 0, 64);
		var options = new AlienFxClientOptions
		{
			ReadyDelayMilliseconds = 5,
			AdditionalKnownDevices =
			[
				new AlienFxKnownDevice(0x0D62, 0x1234, AlienFxProtocolVersion.V5, "other keyboard")
				{
					KeyLightIds = new Dictionary<AlienFxKey, int> { [AlienFxKey.Enter] = 7, [AlienFxKey.Space] = 3 },
				},
			],
		};
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(TestContext.Current.CancellationToken);

		Assert.Equal([AlienFxKey.Space, AlienFxKey.Enter], transport.Capabilities.SupportedKeys.Reverse().ToArray());
		await transport.ApplyKeysAsync(
			new Dictionary<AlienFxKey, AlienFxColor> { [AlienFxKey.Enter] = AlienFxColor.FromRgb(0, 255, 0), [AlienFxKey.Space] = AlienFxColor.FromRgb(1, 2, 3) },
			TestContext.Current.CancellationToken);

		var lit = KeyIds(hid.Writes["other"]);
		Assert.Equal(AlienFxColor.FromRgb(0, 255, 0), lit[7]);
		Assert.Equal(AlienFxColor.FromRgb(1, 2, 3), lit[3]);
	}
	private static Dictionary<AlienFxZone, AlienFxColor> AllZones() =>
		AlienFxProtocol.GetKnownLightingZones().ToDictionary(z => z, _ => AlienFxColor.FromRgb(10, 20, 30));
}
