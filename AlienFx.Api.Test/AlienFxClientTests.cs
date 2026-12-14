using AlienFx.Api.Internal;
using Xunit;

namespace AlienFx.Api.Test;

public sealed class AlienFxClientTests
{
	[Fact]
	public async Task GetProfileAsync_ReturnsCurrentProfile()
	{
		var transport = new FakeTransport();
		var client = new AlienFxClient(new AlienFxClientOptions { InitialProfile = AlienFxProfiles.PanoramicTeal }, transport);

		var profile = await client.GetProfileAsync(TestContext.Current.CancellationToken);
		Assert.Equal("PanoramicTeal", profile.Name);
	}

	[Fact]
	public async Task SetProfileAsync_SendsProfileToTransport()
	{
		var transport = new FakeTransport();
		var client = new AlienFxClient(new AlienFxClientOptions(), transport);
		var profile = AlienFxProfiles.AllWhite;

		await client.SetProfileAsync(profile, TestContext.Current.CancellationToken);

		Assert.True(transport.EnsureConnectedCalls > 0);
		Assert.Equal(profile.ZoneColors.Count, transport.LastColors?.Count);
		Assert.Equal("AllWhite", (await client.GetProfileAsync(TestContext.Current.CancellationToken)).Name);
	}

	[Fact]
	public async Task SetProfileAsync_ByName_UsesBuiltIn()
	{
		var transport = new FakeTransport();
		var client = new AlienFxClient(new AlienFxClientOptions(), transport);

		await client.SetProfileAsync("AllWhite", TestContext.Current.CancellationToken);
		Assert.NotNull(transport.LastColors);
	}

	[Fact]
	public async Task SetProfileAsync_ThrowsWhenNoDeviceOwnsAnyZone()
	{
		var transport = new FakeTransport { WrittenZones = [] };
		var client = new AlienFxClient(new AlienFxClientOptions(), transport);

		await Assert.ThrowsAsync<InvalidOperationException>(() => client.SetProfileAsync(AlienFxProfiles.AllWhite, TestContext.Current.CancellationToken));
		Assert.Equal("AllWhite", (await client.GetProfileAsync(TestContext.Current.CancellationToken)).Name);
	}

	[Fact]
	public async Task SetProfileAsync_DoesNotThrowWhenDeviceNotFoundIsAllowed()
	{
		var transport = new FakeTransport { WrittenZones = [] };
		var client = new AlienFxClient(new AlienFxClientOptions { ThrowIfDeviceNotFound = false }, transport);

		await client.SetProfileAsync(AlienFxProfiles.PanoramicTeal, TestContext.Current.CancellationToken);
		Assert.Equal("PanoramicTeal", (await client.GetProfileAsync(TestContext.Current.CancellationToken)).Name);
	}

	[Fact]
	public async Task TryGetZoneColorAsync_ReturnsNullWhenUnsupported()
	{
		var client = new AlienFxClient(new AlienFxClientOptions(), new FakeTransport());

		Assert.Null(await client.TryGetZoneColorAsync(AlienFxZone.AlienBackLogo, TestContext.Current.CancellationToken));
		var capabilities = await client.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		Assert.False(capabilities.CanReadZoneColor);
	}

	[Fact]
	public async Task TryGetZoneColorAsync_ReturnsTransportColourWhenSupported()
	{
		var expected = AlienFxColor.FromRgb(4, 5, 6);
		var client = new AlienFxClient(new AlienFxClientOptions(), new FakeTransport { ReadColor = expected });

		Assert.Equal(expected, await client.TryGetZoneColorAsync(AlienFxZone.AlienBackLogo, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GetProfileAsync_IsNotTheHardwareState_WhenCapabilityIsFalse()
	{
		var client = new AlienFxClient(new AlienFxClientOptions(), new FakeTransport());
		var capabilities = await client.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		Assert.False(capabilities.CanReadZoneColor);
	}

	private sealed class FakeTransport : IAlienFxTransport
	{
		public int EnsureConnectedCalls { get; private set; }

		public IReadOnlyDictionary<AlienFxZone, AlienFxColor>? LastColors { get; private set; }

		public IReadOnlyList<AlienFxZone>? WrittenZones { get; init; }

		public AlienFxColor? ReadColor { get; init; }

		public AlienFxCapabilities Capabilities { get; } = new([], []);

		public List<CancellationToken> ReceivedTokens { get; } = [];

		public List<AlienFxZone> ReadZones { get; } = [];

		public Task EnsureConnectedAsync(CancellationToken cancellationToken)
		{
			ReceivedTokens.Add(cancellationToken);
			EnsureConnectedCalls++;
			return Task.CompletedTask;
		}

		public Task<IReadOnlyList<AlienFxZone>> ApplyAsync(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors, CancellationToken cancellationToken)
		{
			ReceivedTokens.Add(cancellationToken);
			LastColors = colors;
			return Task.FromResult(WrittenZones ?? colors.Keys.ToArray());
		}

		public Task<int> ApplyKeysAsync(IReadOnlyDictionary<AlienFxKey, AlienFxColor> keys, CancellationToken cancellationToken)
		{
			ReceivedTokens.Add(cancellationToken);
			return Task.FromResult(keys.Count);
		}

		public Task<AlienFxColor?> TryReadZoneColorAsync(AlienFxZone zone, CancellationToken cancellationToken)
		{
			ReceivedTokens.Add(cancellationToken);
			ReadZones.Add(zone);
			return Task.FromResult(ReadColor);
		}

		public Task<AlienFxDeviceStatus?> TryReadStatusAsync(AlienFxZone zone, CancellationToken cancellationToken)
		{
			ReceivedTokens.Add(cancellationToken);
			ReadZones.Add(zone);
			return Task.FromResult<AlienFxDeviceStatus?>(null);
		}

		public ValueTask DisposeAsync() => ValueTask.CompletedTask;
	}
}
