namespace AlienFx.Api.Internal;

/// <summary>
/// Selects the AlienFX lighting controller(s) from the HID stack and writes each zone only to the device that owns it.
/// </summary>
internal sealed class AlienFxHidTransport : IAlienFxTransport
{
	private readonly AlienFxClientOptions _options;
	private readonly IHidLayer _hid;
	private readonly Func<IReadOnlyList<string>> _awccProcesses;
	private readonly List<AlienFxDeviceSession> _sessions = [];
	private readonly List<string> _diagnostics = [];
	private bool _connected;

	public AlienFxHidTransport(AlienFxClientOptions options, IHidLayer hid, Func<IReadOnlyList<string>>? awccProcesses = null)
	{
		_options = options;
		_hid = hid;
		_awccProcesses = awccProcesses ?? AwccDetector.GetRunningProcessNames;
		Capabilities = new AlienFxCapabilities([], []);
	}

	public AlienFxCapabilities Capabilities { get; private set; }

	public Task EnsureConnectedAsync(CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		if (_connected)
		{
			return Task.CompletedTask;
		}

		return Task.Run(Connect, cancellationToken);
	}

	public Task<IReadOnlyList<AlienFxZone>> ApplyAsync(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.Run(() => Apply(colors), cancellationToken);
	}

	public Task<int> ApplyKeysAsync(IReadOnlyDictionary<AlienFxKey, AlienFxColor> keys, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.Run(() => ApplyKeys(keys), cancellationToken);
	}

	public Task<AlienFxColor?> TryReadZoneColorAsync(AlienFxZone zone, CancellationToken cancellationToken)
	{
		// None of the supported protocol families has a colour query: the status query only reports ready/busy.
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult<AlienFxColor?>(null);
	}

	public Task<AlienFxDeviceStatus?> TryReadStatusAsync(AlienFxZone zone, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		var owner = _sessions.FirstOrDefault(s => s.Zones.ContainsKey(zone));
		return Task.FromResult(owner?.ReadStatus());
	}

	public ValueTask DisposeAsync()
	{
		DisposeSessions();
		_connected = false;
		return ValueTask.CompletedTask;
	}

	private void Connect()
	{
		DisposeSessions();
		_diagnostics.Clear();

		var claimed = new HashSet<AlienFxZone>();
		foreach (var descriptor in FindCandidates())
		{
			var session = TrySelect(descriptor, claimed);
			if (session is not null)
			{
				_sessions.Add(session);
			}
		}

		ReportAwcc();

		Capabilities = new AlienFxCapabilities(_sessions.Select(s => s.ToInfo()).ToArray(), _diagnostics.ToArray());
		_connected = _sessions.Count > 0;

		if (_sessions.Count == 0 && _options.ThrowIfDeviceNotFound)
		{
			throw new InvalidOperationException(
				"No supported AlienFX lighting controller found. " + string.Join(" ", _diagnostics));
		}
	}

	private List<HidDeviceDescriptor> FindCandidates()
	{
		var vendorIds = _options.VendorId is { } vendor ? [vendor] : AlienFxDeviceCatalog.CandidateVendorIds.ToArray();
		return _hid.Enumerate(vendorIds)
			.Where(d => _options.ProductId is not { } pid || d.ProductId == pid)
			.OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	/// <summary>Classifies and opens one collection. Returns null (and logs why) when it must not be written.</summary>
	private AlienFxDeviceSession? TrySelect(HidDeviceDescriptor descriptor, HashSet<AlienFxZone> claimed)
	{
		var classification = AlienFxDeviceCatalog.Classify(descriptor, _options);
		if (!classification.Accepted)
		{
			Note(classification.SkipReason);
			return null;
		}

		var channel = _hid.Open(descriptor);
		if (channel is null)
		{
			Note($"{AlienFxDeviceCatalog.Describe(descriptor)} skipped: could not be opened for writing.");
			return null;
		}

		// A zone is owned by exactly one device: the first (by path) that maps it.
		var owned = classification.Zones
			.Where(kv => claimed.Add(kv.Key))
			.ToDictionary(kv => kv.Key, kv => kv.Value);
		if (owned.Count == 0 && classification.KeyLightIds is not { Count: > 0 })
		{
			channel.Dispose();
			Note($"{AlienFxDeviceCatalog.Describe(descriptor)} skipped: all its zones are already owned by another device.");
			return null;
		}

		return new AlienFxDeviceSession(descriptor, classification with { Zones = owned }, channel, _options.ReadyDelayMilliseconds);
	}

	private void ReportAwcc()
	{
		var awcc = _awccProcesses();
		if (awcc.Count == 0)
		{
			return;
		}

		var message = $"Alienware Command Center is running ({string.Join(", ", awcc)}). It may overwrite colours written by AlienFx.Api; close it from its own UI if lights do not change. AlienFx.Api never stops it.";
		if (_options.ThrowIfAwccRunning)
		{
			throw new AlienFxAwccConflictException(message);
		}

		Note(message);
	}
	private IReadOnlyList<AlienFxZone> Apply(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors)
	{
		var written = new List<AlienFxZone>();
		foreach (var session in _sessions)
		{
			var subset = colors.Where(kv => session.Zones.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
			if (subset.Count == 0)
			{
				continue;
			}

			session.Write(subset);
			written.AddRange(subset.Keys);
		}

		if (written.Contains(AlienFxZone.PowerButton))
		{
			Note("PowerButton was written: this volatile colour overrides the power LED's AC/battery indication until the firmware or Alienware Command Center re-applies its own state (power-state change, sleep/wake or reboot). Nothing persistent is programmed.");
		}

		var unowned = colors.Keys.Except(written).OrderBy(z => (int)z).ToArray();
		if (unowned.Length > 0)
		{
			Note($"Zones not owned by any selected device were ignored: {string.Join(", ", unowned)}.");
		}

		Capabilities = Capabilities with { Diagnostics = _diagnostics.ToArray() };

		return written;
	}

	private int ApplyKeys(IReadOnlyDictionary<AlienFxKey, AlienFxColor> keys)
	{
		var written = 0;
		var handled = new HashSet<AlienFxKey>();
		foreach (var session in _sessions.Where(s => s.SupportsPerKey))
		{
			var subset = keys
				.Where(kv => session.KeyLightIds!.ContainsKey(kv.Key) && handled.Add(kv.Key))
				.ToDictionary(kv => kv.Key, kv => kv.Value);
			if (subset.Count == 0)
			{
				continue;
			}

			session.WriteKeys(subset);
			written += subset.Count;
		}

		var unsupported = keys.Keys.Where(k => !handled.Contains(k)).Order().ToArray();
		if (unsupported.Length > 0)
		{
			Note($"Keys not supported by any selected device were ignored: {string.Join(", ", unsupported)}.");
			Capabilities = Capabilities with { Diagnostics = _diagnostics.ToArray() };
		}

		return written;
	}

	private void Note(string message)
	{
		if (!_diagnostics.Contains(message))
		{
			_diagnostics.Add(message);
			_options.Log?.Invoke(message);
		}
	}

	private void DisposeSessions()
	{
		foreach (var session in _sessions)
		{
			session.Dispose();
		}

		_sessions.Clear();
	}
}
