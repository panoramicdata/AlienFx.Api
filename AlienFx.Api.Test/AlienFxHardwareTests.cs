using Xunit;

namespace AlienFx.Api.Test;

/// <summary>
/// Real-hardware checks, skipped unless ALIENFX_HARDWARE_TESTS=1. Each sets a colour on the real device, then writes white.
/// Never run these in CI, and only on the show/owner machine.
/// </summary>
public sealed class AlienFxHardwareTests(ITestOutputHelper output)
{
	private static bool Enabled =>
		OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("ALIENFX_HARDWARE_TESTS") == "1";

	[Fact]
	public async Task BackLogo_CanBeSetAndRestored()
	{
		if (!Enabled)
		{
			return;
		}

		await using var client = await ConnectAsync();
		Assert.Contains(AlienFxZone.AlienBackLogo, (await client.GetCapabilitiesAsync(TestContext.Current.CancellationToken)).SupportedZones);

		await ApplyAsync(client, AlienFxZone.AlienBackLogo, "#FF00FF");

		var status = await client.GetDeviceStatusAsync(AlienFxZone.AlienBackLogo, TestContext.Current.CancellationToken);
		output.WriteLine($"status raw={status?.Raw} ready={status?.IsReady}");
		Assert.NotNull(status);
		Assert.Null(await client.TryGetZoneColorAsync(AlienFxZone.AlienBackLogo, TestContext.Current.CancellationToken));

		await ApplyAsync(client, AlienFxZone.AlienBackLogo, "#FFFFFF");
	}

	[Fact]
	public async Task PowerLed_CanBeSetAndRestored()
	{
		if (!Enabled)
		{
			return;
		}

		await using var client = await ConnectAsync();
		Assert.Contains(AlienFxZone.PowerButton, (await client.GetCapabilitiesAsync(TestContext.Current.CancellationToken)).SupportedZones);

		await ApplyAsync(client, AlienFxZone.PowerButton, "#00FFFF");
		await ApplyAsync(client, AlienFxZone.PowerButton, "#FFFFFF");
	}

	[Fact]
	public async Task Keyboard_WholeKeyboardAndPerKeyCanBeSetAndRestored()
	{
		if (!Enabled)
		{
			return;
		}

		await using var client = await ConnectAsync();
		var capabilities = await client.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		Assert.True(capabilities.SupportsPerKeyColors);

		await ApplyAsync(client, AlienFxZone.Keyboard, "#0000FF");
		await client.SetKeyColorsAsync(
			new Dictionary<AlienFxKey, AlienFxColor> { [AlienFxKey.Escape] = AlienFxColor.FromHex("#FF0000"), [AlienFxKey.KeyW] = AlienFxColor.FromHex("#00FF00") },
			TestContext.Current.CancellationToken);
		await Task.Delay(1500, TestContext.Current.CancellationToken);

		await ApplyAsync(client, AlienFxZone.Keyboard, "#FFFFFF");
	}

	[Fact]
	public async Task Keyboard_CueSurface_DigitsOneToFiveAndEnter()
	{
		if (!Enabled)
		{
			return;
		}

		await using var client = await ConnectAsync();
		var capabilities = await client.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		AlienFxKey[] digits = [AlienFxKey.DigitOne, AlienFxKey.DigitTwo, AlienFxKey.DigitThree, AlienFxKey.DigitFour, AlienFxKey.DigitFive];
		Assert.All(digits, k => Assert.Contains(k, capabilities.SupportedKeys));
		Assert.Contains(AlienFxKey.Enter, capabilities.SupportedKeys);

		await ApplyAsync(client, AlienFxZone.Keyboard, "#202020");
		var cue = digits.ToDictionary(k => k, _ => AlienFxColor.FromHex("#FF8000"));
		cue[AlienFxKey.DigitThree] = AlienFxColor.FromHex("#FFFFFF");
		cue[AlienFxKey.Enter] = AlienFxColor.FromHex("#00FF00");
		await client.SetKeyColorsAsync(cue, TestContext.Current.CancellationToken);
		await Task.Delay(2000, TestContext.Current.CancellationToken);

		await ApplyAsync(client, AlienFxZone.Keyboard, "#FFFFFF");
	}

	private async Task<AlienFxClient> ConnectAsync()
	{
		var client = new AlienFxClient(new AlienFxClientOptions());
		var capabilities = await client.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		foreach (var d in capabilities.Devices)
		{
			output.WriteLine($"device {d.VendorId:X4}:{d.ProductId:X4} usage {d.UsagePage:X4}/{d.Usage:X4} {d.ProtocolVersion} perKey={d.SupportsPerKeyColors} keys={d.SupportedKeys.Count} zones {string.Join(",", d.SupportedZones)}");
		}

		foreach (var message in capabilities.Diagnostics)
		{
			output.WriteLine("diag: " + message);
		}

		Assert.All(capabilities.Devices, d => Assert.Contains(d.VendorId, new[] { 0x187C, 0x0D62 }));
		return client;
	}

	private static async Task ApplyAsync(AlienFxClient client, AlienFxZone zone, string hex)
	{
		var profile = new AlienFxProfile("HardwareTest", new Dictionary<AlienFxZone, AlienFxColor> { [zone] = AlienFxColor.FromHex(hex) });
		await client.SetProfileAsync(profile, TestContext.Current.CancellationToken);
		await Task.Delay(1500, TestContext.Current.CancellationToken);
	}
}