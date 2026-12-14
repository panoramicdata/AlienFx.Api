namespace AlienFx.Api.Internal;

internal interface IAlienFxTransport : IAsyncDisposable
{
	/// <summary>Finds and opens the lighting controllers. Safe to call repeatedly.</summary>
	Task EnsureConnectedAsync(CancellationToken cancellationToken);

	/// <summary>What was selected and why anything else was skipped. Valid after <see cref="EnsureConnectedAsync"/>.</summary>
	AlienFxCapabilities Capabilities { get; }

	/// <summary>Writes each zone to the device that owns it. Returns the zones actually written.</summary>
	Task<IReadOnlyList<AlienFxZone>> ApplyAsync(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors, CancellationToken cancellationToken);

	/// <summary>Reads the live colour of a zone, or null when the owning device cannot report it.</summary>
	Task<AlienFxColor?> TryReadZoneColorAsync(AlienFxZone zone, CancellationToken cancellationToken);

	/// <summary>Reads the ready/busy status of the device that owns <paramref name="zone"/>, or null when unsupported.</summary>
	Task<AlienFxDeviceStatus?> TryReadStatusAsync(AlienFxZone zone, CancellationToken cancellationToken);
}
