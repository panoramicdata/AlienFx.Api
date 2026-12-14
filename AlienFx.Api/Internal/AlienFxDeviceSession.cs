namespace AlienFx.Api.Internal;

/// <summary>
/// Drives one selected controller using exactly one protocol version.
/// </summary>
internal sealed class AlienFxDeviceSession : IDisposable
{
	private readonly IHidChannel _channel;
	private readonly int _readyDelayMilliseconds;

	public AlienFxDeviceSession(
		HidDeviceDescriptor descriptor,
		AlienFxClassification classification,
		IHidChannel channel,
		int readyDelayMilliseconds)
	{
		Descriptor = descriptor;
		Version = classification.Version;
		Zones = classification.Zones;
		Name = classification.Name;
		_channel = channel;
		_readyDelayMilliseconds = readyDelayMilliseconds;
	}

	public HidDeviceDescriptor Descriptor { get; }

	public AlienFxProtocolVersion Version { get; }

	public string Name { get; }

	public IReadOnlyDictionary<AlienFxZone, IReadOnlyList<int>> Zones { get; }

	public AlienFxDeviceInfo ToInfo() => new(
		Descriptor.VendorId,
		Descriptor.ProductId,
		Descriptor.UsagePage,
		Descriptor.Usage,
		Version,
		Descriptor.Path,
		Zones.Keys.OrderBy(z => (int)z).ToArray(),
		CanReadZoneColor: false,
		CanReadDeviceStatus: AlienFxProtocol.CanReadStatus(Version));

	public void Write(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors)
	{
		switch (Version)
		{
			case AlienFxProtocolVersion.V2:
			case AlienFxProtocolVersion.V3:
				WriteV1(colors);
				break;
			case AlienFxProtocolVersion.V4:
				WriteV4(colors);
				break;
			case AlienFxProtocolVersion.V5:
				WriteV5(colors);
				break;
			default:
				throw new NotSupportedException($"Protocol {Version} is not supported for writing.");
		}
	}

	public AlienFxDeviceStatus? ReadStatus()
	{
		switch (Version)
		{
			case AlienFxProtocolVersion.V2:
			case AlienFxProtocolVersion.V3:
			{
				Send(_channel.SetOutputReport, AlienFxProtocol.BuildV1Status(Version), "status request");
				var buffer = new byte[AlienFxProtocol.GetReportLength(Version)];
				return _channel.GetInputReport(buffer) ? new AlienFxDeviceStatus(buffer[0], buffer[0] == AlienFxProtocol.V1Ready) : null;
			}

			case AlienFxProtocolVersion.V4:
			{
				var buffer = new byte[AlienFxProtocol.V4ReportLength];
				return _channel.GetInputReport(buffer)
					? new AlienFxDeviceStatus(buffer[2], buffer[2] != 0 && buffer[2] != AlienFxProtocol.V4Busy)
					: null;
			}

			case AlienFxProtocolVersion.V5:
			{
				Send(_channel.SetFeatureReport, AlienFxProtocol.BuildV5Status(), "status request");
				var buffer = new byte[AlienFxProtocol.V5ReportLength];
				buffer[0] = AlienFxProtocol.V5ReportId;
				return _channel.GetFeatureReport(buffer) ? new AlienFxDeviceStatus(buffer[2], buffer[2] != AlienFxProtocol.V5WaitUpdate) : null;
			}

			default:
				return null;
		}
	}

	public void Dispose() => _channel.Dispose();

	private void WriteV1(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors)
	{
		Send(_channel.SetOutputReport, AlienFxProtocol.BuildV1Reset(Version), "reset");
		WaitUntilReady();

		byte chain = 1;
		foreach (var (zone, color) in colors)
		{
			var mask = Zones[zone].Aggregate(0, (m, id) => m | (1 << id));
			Send(_channel.SetOutputReport, AlienFxProtocol.BuildV1SetColor(Version, chain, mask, color), "set colour");
			Send(_channel.SetOutputReport, AlienFxProtocol.BuildV1Loop(Version), "loop");
			chain++;
		}

		Send(_channel.SetOutputReport, AlienFxProtocol.BuildV1Apply(Version), "apply");
		WaitUntilReady();
	}

	private void WriteV4(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors)
	{
		WaitUntilReady();
		Send(_channel.SetOutputReport, AlienFxProtocol.BuildV4Control(4), "control remove");
		Send(_channel.SetOutputReport, AlienFxProtocol.BuildV4Control(1), "control start");

		foreach (var (color, ids) in GroupByColor(colors))
		{
			foreach (var chunk in ids.Chunk(AlienFxProtocol.V4MaxLightsPerReport))
			{
				Send(_channel.SetOutputReport, AlienFxProtocol.BuildV4SetColor(color, chunk), "set colour");
			}
		}

		Send(_channel.SetOutputReport, AlienFxProtocol.BuildV4Control(3), "control play");
	}

	private void WriteV5(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors)
	{
		Send(_channel.SetFeatureReport, AlienFxProtocol.BuildV5Reset(), "reset");
		ReadStatus();

		foreach (var (color, ids) in GroupByColor(colors))
		{
			foreach (var chunk in ids.Chunk(AlienFxProtocol.V5MaxLightsPerReport))
			{
				Send(_channel.SetFeatureReport, AlienFxProtocol.BuildV5SetColor(color, chunk), "set colour");
			}
		}

		Send(_channel.SetFeatureReport, AlienFxProtocol.BuildV5Loop(), "loop");
		Send(_channel.SetFeatureReport, AlienFxProtocol.BuildV5Apply(), "apply");
	}

	/// <summary>Light ids to write, grouped by colour. Only zones this device owns are present.</summary>
	private IEnumerable<(AlienFxColor Color, int[] Ids)> GroupByColor(IReadOnlyDictionary<AlienFxZone, AlienFxColor> colors) =>
		colors
			.GroupBy(kv => kv.Value)
			.Select(g => (g.Key, g.SelectMany(kv => Zones[kv.Key]).Distinct().ToArray()));

	private void WaitUntilReady()
	{
		// Best effort: a controller that never reports ready should not wedge the caller.
		var attempts = Math.Max(1, _readyDelayMilliseconds / 5);
		for (var i = 0; i < attempts; i++)
		{
			var status = ReadStatus();
			if (status is null || status.Value.IsReady)
			{
				return;
			}

			Thread.Sleep(5);
		}
	}

	private void Send(Func<byte[], bool> send, byte[] report, string what)
	{
		if (!send(report))
		{
			throw new InvalidOperationException(
				$"AlienFX device {Descriptor.VendorId:X4}:{Descriptor.ProductId:X4} (protocol {Version}) rejected the {what} report.");
		}
	}
}
