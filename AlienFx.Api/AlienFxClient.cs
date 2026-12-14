using AlienFx.Api.Internal;

namespace AlienFx.Api;

/// <summary>
/// Main API client for applying AlienFX profiles and inspecting what the connected hardware supports.
/// </summary>
public sealed class AlienFxClient : IAsyncDisposable
{
	private readonly AlienFxClientOptions _options;
	private readonly IAlienFxTransport _transport;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private AlienFxProfile _currentProfile;

	/// <summary>Creates a client with default options.</summary>
	public AlienFxClient()
		: this(new AlienFxClientOptions())
	{
	}

	/// <summary>Creates a client with the given options.</summary>
	public AlienFxClient(AlienFxClientOptions options)
		: this(options, CreateWindowsTransport(options))
	{
	}

	internal AlienFxClient(AlienFxClientOptions options, IAlienFxTransport transport)
	{
		_options = options ?? throw new ArgumentNullException(nameof(options));
		_transport = transport ?? throw new ArgumentNullException(nameof(transport));
		_currentProfile = options.InitialProfile;
	}

	/// <summary>
	/// Messages about devices that were skipped and other warnings (for example Alienware Command Center running).
	/// Populated by <see cref="SetProfileAsync(AlienFxProfile, CancellationToken)"/> and <see cref="GetCapabilitiesAsync"/>.
	/// </summary>
	public IReadOnlyList<string> Diagnostics => _transport.Capabilities.Diagnostics;

	/// <summary>
	/// Returns the profile this client last applied. The hardware's live colours cannot be read back by any
	/// supported protocol; see <see cref="TryGetZoneColorAsync"/> and <see cref="AlienFxCapabilities.CanReadZoneColor"/>.
	/// </summary>
	public async Task<AlienFxProfile> GetProfileAsync(CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			return new AlienFxProfile(_currentProfile.Name, _currentProfile.ZoneColors);
		}
		finally
		{
			_gate.Release();
		}
	}

	/// <summary>
	/// Connects (if needed) and reports the selected devices, their protocol versions, the zones they own,
	/// and whether state readback is possible.
	/// </summary>
	public async Task<AlienFxCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await _transport.EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
			return _transport.Capabilities;
		}
		finally
		{
			_gate.Release();
		}
	}

	/// <summary>
	/// Tries to read the live colour of a zone from the hardware. Returns null when the device that owns the zone
	/// (or every device) cannot report colours, which is the case for all currently supported protocol versions.
	/// Check <see cref="AlienFxCapabilities.CanReadZoneColor"/> first, and persist what you applied if you need to restore it.
	/// </summary>
	public async Task<AlienFxColor?> TryGetZoneColorAsync(AlienFxZone zone, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await _transport.EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
			return await _transport.TryReadZoneColorAsync(zone, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_gate.Release();
		}
	}

	/// <summary>
	/// Reads the ready/busy status of the controller that owns <paramref name="zone"/>.
	/// Returns null when the protocol has no status query or the zone is not owned by a selected device.
	/// </summary>
	public async Task<AlienFxDeviceStatus?> GetDeviceStatusAsync(AlienFxZone zone, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await _transport.EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
			return await _transport.TryReadStatusAsync(zone, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_gate.Release();
		}
	}

	/// <summary>
	/// Applies a profile. Each zone is written only to the device that owns it; zones no selected device owns are ignored
	/// and reported in <see cref="Diagnostics"/>.
	/// </summary>
	public async Task SetProfileAsync(AlienFxProfile profile, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(profile);
		cancellationToken.ThrowIfCancellationRequested();

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await _transport.EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
			var written = await _transport.ApplyAsync(profile.ZoneColors, cancellationToken).ConfigureAwait(false);

			if (written.Count == 0 && _options.ThrowIfDeviceNotFound)
			{
				throw new InvalidOperationException(
					"No connected AlienFX device owns any zone in this profile. " + string.Join(" ", _transport.Capabilities.Diagnostics));
			}

			_currentProfile = profile;
		}
		finally
		{
			_gate.Release();
		}
	}

	/// <summary>
	/// Colours individual keys of a per-key keyboard (for example the Alienware Advanced keyboard, 0D62:D2B0).
	/// Keys are written only to the per-key device that owns them.
	/// </summary>
	public async Task SetKeyColorsAsync(IReadOnlyDictionary<AlienFxKey, AlienFxColor> keyColors, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(keyColors);
		cancellationToken.ThrowIfCancellationRequested();

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await _transport.EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
			var written = await _transport.ApplyKeysAsync(keyColors, cancellationToken).ConfigureAwait(false);
			if (written == 0 && keyColors.Count > 0 && _options.ThrowIfDeviceNotFound)
			{
				throw new InvalidOperationException(
					"No connected AlienFX device accepts per-key colours for these keys. " + string.Join(" ", _transport.Capabilities.Diagnostics));
			}
		}
		finally
		{
			_gate.Release();
		}
	}

	/// <summary>Applies a built-in profile by name.</summary>
	public async Task SetProfileAsync(string builtInProfileName, CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(builtInProfileName))
		{
			throw new ArgumentException("Built-in profile name must be provided.", nameof(builtInProfileName));
		}

		var profile = AlienFxProfiles.BuiltIns.FirstOrDefault(p =>
			string.Equals(p.Name, builtInProfileName, StringComparison.OrdinalIgnoreCase));

		if (profile is null)
		{
			throw new KeyNotFoundException($"Built-in profile '{builtInProfileName}' was not found.");
		}

		await SetProfileAsync(profile, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		await _transport.DisposeAsync().ConfigureAwait(false);
		_gate.Dispose();
	}

	private static IAlienFxTransport CreateWindowsTransport(AlienFxClientOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		if (!OperatingSystem.IsWindows())
		{
			throw new PlatformNotSupportedException("AlienFx.Api currently supports Windows only.");
		}

		return new AlienFxHidTransport(options, new WindowsHidLayer());
	}
}
