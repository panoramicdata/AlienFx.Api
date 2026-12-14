using AlienFx.Api.Internal;
using Xunit;

namespace AlienFx.Api.Test;

public sealed class AlienFxDeviceSelectionTests
{
	private const string M16 = "m16";
	private const string Keyboard = "kb";
	private const string Dock = "dock";
	private const string UnknownDell = "unknown-dell";

	private static readonly IReadOnlyList<string> NoAwcc = [];

	private static FakeHidLayer Laptop() => new FakeHidLayer()
		.Add(M16, 0x187C, 0x0551, 0xFF00, 0x01, 34, 34, 0)
		.Add(Keyboard, 0x0D62, 0xD2B0, 0xFF89, 0xCC, 0, 0, 64)
		.Add(Dock, 0x187C, 0x0B01, 0xFF00, 0x01, 34, 34, 0)
		.Add(UnknownDell, 0x187C, 0x9999, 0xFF00, 0x01, 34, 34, 0);

	private static AlienFxHidTransport Transport(FakeHidLayer hid, AlienFxClientOptions? options = null, IReadOnlyList<string>? awcc = null) =>
		new(options ?? new AlienFxClientOptions { ReadyDelayMilliseconds = 5 }, hid, () => awcc ?? NoAwcc);

	[Fact]
	public async Task OnlyTheDeviceOwningTheZoneReceivesWrites()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(CancellationToken.None);

		var written = await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromRgb(1, 2, 3) },
			CancellationToken.None);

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
		await transport.EnsureConnectedAsync(CancellationToken.None);

		await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromRgb(1, 2, 3) },
			CancellationToken.None);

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
		await transport.EnsureConnectedAsync(CancellationToken.None);
		await transport.ApplyAsync(AllZones(), CancellationToken.None);

		Assert.Equal(0, hid.WriteCount(UnknownDell));
		Assert.Equal(0, hid.WriteCount(Dock));
		Assert.Contains(logged, m => m.Contains("187C:9999") && m.Contains("not a known AlienFX controller", StringComparison.OrdinalIgnoreCase));
		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("187C:0B01"));
	}

	[Fact]
	public async Task KnownDeviceWithoutZoneMap_IsNeverWritten()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(CancellationToken.None);
		await transport.ApplyAsync(AllZones(), CancellationToken.None);

		Assert.Equal(0, hid.WriteCount(Keyboard));
		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("0D62:D2B0") && m.Contains("no zone map"));
	}

	[Fact]
	public async Task KnownPidOnWrongInterface_IsSkipped()
	{
		var hid = new FakeHidLayer()
			.Add("wrong-usage", 0x187C, 0x0551, 0x0001, 0x06, 34, 34, 0)
			.Add("wrong-length", 0x187C, 0x0551, 0xFF00, 0x01, 12, 12, 0);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, ThrowIfDeviceNotFound = false };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(CancellationToken.None);

		Assert.Empty(transport.Capabilities.Devices);
		Assert.Equal(0, hid.WriteCount("wrong-usage") + hid.WriteCount("wrong-length"));
	}

	[Fact]
	public async Task NoSupportedDevice_ThrowsWithDiagnostics()
	{
		var hid = new FakeHidLayer().Add(UnknownDell, 0x187C, 0x9999, 0xFF00, 0x01, 34, 34, 0);
		await using var transport = Transport(hid);

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => transport.EnsureConnectedAsync(CancellationToken.None));
		Assert.Contains("187C:9999", ex.Message);
		Assert.Equal(0, hid.WriteCount(UnknownDell));
	}

	[Fact]
	public async Task AllowUnknownDevices_InfersVersionFromInterfaceShape()
	{
		var hid = new FakeHidLayer().Add(UnknownDell, 0x187C, 0x9999, 0xFF00, 0x01, 12, 12, 0);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, AllowUnknownDevices = true };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(CancellationToken.None);

		var device = Assert.Single(transport.Capabilities.Devices);
		Assert.Equal(AlienFxProtocolVersion.V3, device.ProtocolVersion);

		await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromRgb(9, 8, 7) },
			CancellationToken.None);

		var color = hid.Writes[UnknownDell].Single(w => w.Report[1] == 0x03);
		Assert.Equal(new byte[] { 0x02, 0x03, 1, 0, 0, 0x20, 9, 8, 7 }, color.Report[..9]);
	}

	[Fact]
	public async Task AllowUnknownDevices_DoesNotAcceptADevicesWhoseShapeIsUnrecognised()
	{
		var hid = new FakeHidLayer().Add("odd", 0x187C, 0x9999, 0x0001, 0x06, 8, 8, 0);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, AllowUnknownDevices = true, ThrowIfDeviceNotFound = false };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(CancellationToken.None);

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
		await transport.EnsureConnectedAsync(CancellationToken.None);

		Assert.Equal(AlienFxProtocolVersion.V2, Assert.Single(transport.Capabilities.Devices).ProtocolVersion);
	}

	[Fact]
	public async Task V5Keyboard_WithZoneOverride_UsesFeatureReports()
	{
		var hid = Laptop();
		var options = new AlienFxClientOptions
		{
			ReadyDelayMilliseconds = 5,
			ZoneLightIds = new Dictionary<AlienFxZone, IReadOnlyList<int>> { [AlienFxZone.LeftZone] = [0, 1] },
		};
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(CancellationToken.None);
		await transport.ApplyAsync(
			new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.LeftZone] = AlienFxColor.FromRgb(5, 6, 7) },
			CancellationToken.None);

		// The override applies to every accepted device; the first by path owns the zone, so exactly one device is written.
		var written = hid.Writes.Where(kv => kv.Value.Count > 0).ToArray();
		var single = Assert.Single(written);
		Assert.Equal(Keyboard, single.Key);
		Assert.All(single.Value, w => Assert.Equal("feature", w.Kind));
		Assert.Contains(single.Value, w => w.Report[0] == 0xCC && w.Report[1] == 0x8C && w.Report[2] == 0x02 && w.Report[4] == 1 && w.Report[8] == 2);
	}

	[Fact]
	public async Task OnlyDellAndDarfonVendorsAreEnumerated()
	{
		var hid = Laptop();
		await using var transport = Transport(hid);
		await transport.EnsureConnectedAsync(CancellationToken.None);

		Assert.All(hid.EnumeratedVendors, v => Assert.Contains(v, new[] { 0x187C, 0x0D62 }));
	}

	[Fact]
	public async Task UnopenableDevice_IsSkippedNotWritten()
	{
		var hid = Laptop();
		hid.Unopenable.Add(M16);
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, ThrowIfDeviceNotFound = false };
		await using var transport = Transport(hid, options);
		await transport.EnsureConnectedAsync(CancellationToken.None);

		Assert.Empty(transport.Capabilities.Devices);
		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("could not be opened"));
	}

	[Fact]
	public async Task V4Device_ReportsCapabilities_NoColourReadbackButStatus()
	{
		await using var transport = Transport(Laptop());
		await transport.EnsureConnectedAsync(CancellationToken.None);

		var capabilities = transport.Capabilities;
		var device = Assert.Single(capabilities.Devices);
		Assert.Equal(AlienFxProtocolVersion.V4, device.ProtocolVersion);
		Assert.Equal(0x187C, device.VendorId);
		Assert.Equal(0x0551, device.ProductId);
		Assert.Equal(0xFF00, device.UsagePage);
		Assert.False(device.CanReadZoneColor);
		Assert.True(device.CanReadDeviceStatus);
		Assert.False(capabilities.CanReadZoneColor);
		Assert.True(capabilities.CanReadDeviceStatus);
		Assert.Equal([AlienFxZone.AlienBackLogo, AlienFxZone.StadiumTop, AlienFxZone.StadiumBottom], capabilities.SupportedZones);

		Assert.Null(await transport.TryReadZoneColorAsync(AlienFxZone.AlienBackLogo, CancellationToken.None));
		var status = await transport.TryReadStatusAsync(AlienFxZone.AlienBackLogo, CancellationToken.None);
		Assert.True(status?.IsReady);
		Assert.Null(await transport.TryReadStatusAsync(AlienFxZone.LeftZone, CancellationToken.None));
	}

	[Fact]
	public async Task AwccRunning_AddsWarning_AndNeverBlocksByDefault()
	{
		await using var transport = Transport(Laptop(), awcc: ["AWCC", "AlienFXSubAgent"]);
		await transport.EnsureConnectedAsync(CancellationToken.None);

		Assert.Contains(transport.Capabilities.Diagnostics, m => m.Contains("Alienware Command Center") && m.Contains("AlienFXSubAgent"));
		Assert.Single(transport.Capabilities.Devices);
	}

	[Fact]
	public async Task AwccRunning_ThrowsWhenRequested_WithoutWriting()
	{
		var hid = Laptop();
		var options = new AlienFxClientOptions { ReadyDelayMilliseconds = 5, ThrowIfAwccRunning = true };
		await using var transport = Transport(hid, options, awcc: ["AWCC"]);

		await Assert.ThrowsAsync<AlienFxAwccConflictException>(() => transport.EnsureConnectedAsync(CancellationToken.None));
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
		await transport.EnsureConnectedAsync(CancellationToken.None);

		var written = await transport.ApplyAsync(AllZones(), CancellationToken.None);

		Assert.DoesNotContain(AlienFxZone.PowerButton, written);
		Assert.DoesNotContain(AlienFxZone.MacroKeys, written);
		Assert.Contains(AlienFxZone.LeftZone, written);
		Assert.All(hid.Writes["v3"], w => Assert.Equal(12, w.Report.Length));
	}

	private static Dictionary<AlienFxZone, AlienFxColor> AllZones() =>
		AlienFxProtocol.GetKnownLightingZones().ToDictionary(z => z, _ => AlienFxColor.FromRgb(10, 20, 30));
}
