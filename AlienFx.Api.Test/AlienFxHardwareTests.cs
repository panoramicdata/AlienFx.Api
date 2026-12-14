using Xunit;

namespace AlienFx.Api.Test;

/// <summary>
/// Real-hardware check, skipped unless ALIENFX_HARDWARE_TESTS=1. Sets the Alien back logo, then restores it.
/// Never run this in CI.
/// </summary>
public sealed class AlienFxHardwareTests(Xunit.Abstractions.ITestOutputHelper output)
{
	private static bool Enabled =>
		OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("ALIENFX_HARDWARE_TESTS") == "1";

	[Fact]
	public async Task BackLogo_CanBeSetAndRestored()
	{
		if (!Enabled)
		{
			Assert.True(true, "Set ALIENFX_HARDWARE_TESTS=1 on an Alienware laptop to run.");
			return;
		}

		await using var client = new AlienFxClient(new AlienFxClientOptions());
		var capabilities = await client.GetCapabilitiesAsync(CancellationToken.None);
		foreach (var d in capabilities.Devices)
		{
			output.WriteLine($"device {d.VendorId:X4}:{d.ProductId:X4} usage {d.UsagePage:X4}/{d.Usage:X4} {d.ProtocolVersion} zones {string.Join(",", d.SupportedZones)} readColor={d.CanReadZoneColor} readStatus={d.CanReadDeviceStatus}");
		}

		foreach (var message in capabilities.Diagnostics)
		{
			output.WriteLine("diag: " + message);
		}

		Assert.Contains(AlienFxZone.AlienBackLogo, capabilities.SupportedZones);
		Assert.All(capabilities.Devices, d => Assert.Contains(d.VendorId, new[] { 0x187C, 0x0D62 }));

		var only = new AlienFxProfile("HardwareTestLogo", new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromHex("#FF00FF") });
		await client.SetProfileAsync(only, CancellationToken.None);
		await Task.Delay(1500);

		var status = await client.GetDeviceStatusAsync(AlienFxZone.AlienBackLogo, CancellationToken.None);
		output.WriteLine($"status raw={status?.Raw} ready={status?.IsReady}");
		Assert.NotNull(status);
		Assert.Null(await client.TryGetZoneColorAsync(AlienFxZone.AlienBackLogo, CancellationToken.None));

		var restore = new AlienFxProfile("HardwareTestRestore", new Dictionary<AlienFxZone, AlienFxColor> { [AlienFxZone.AlienBackLogo] = AlienFxColor.FromHex("#FFFFFF") });
		await client.SetProfileAsync(restore, CancellationToken.None);
	}
}
