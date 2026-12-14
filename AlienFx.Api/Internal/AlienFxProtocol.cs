namespace AlienFx.Api.Internal;

/// <summary>
/// Packet formats for each protocol family. Every builder returns a complete report, report id first.
/// </summary>
internal static class AlienFxProtocol
{
	public const int V2ReportLength = 9;
	public const int V3ReportLength = 12;
	public const int V4ReportLength = 34;
	public const int V5ReportLength = 64;

	public const byte V1ReportId = 0x02;
	public const byte V5ReportId = 0xCC;

	public const byte V1Ready = 0x10;
	public const byte V4Ready = 33;
	public const byte V4Busy = 34;
	public const byte V5WaitUpdate = 0x80;

	/// <summary>Number of light ids that fit one V4 set-colour report.</summary>
	public const int V4MaxLightsPerReport = V4ReportLength - 8;

	/// <summary>Number of light blocks that fit one V5 colour report.</summary>
	public const int V5MaxLightsPerReport = (V5ReportLength - 4) / 4;

	public static IReadOnlyList<AlienFxZone> GetKnownLightingZones() => Enum.GetValues<AlienFxZone>().OrderBy(z => (int)z).ToArray();

	/// <summary>
	/// Zones included in built-in and "all zones" profiles. The power button is excluded: on some models it also carries AC and battery state,
	/// so it is only written when a profile names <see cref="AlienFxZone.PowerButton"/>.
	/// </summary>
	public static IReadOnlyList<AlienFxZone> GetDefaultLightingZones() => GetKnownLightingZones().Where(z => z != AlienFxZone.PowerButton).ToArray();

	public static int GetReportLength(AlienFxProtocolVersion version) => version switch
	{
		AlienFxProtocolVersion.V2 => V2ReportLength,
		AlienFxProtocolVersion.V3 => V3ReportLength,
		AlienFxProtocolVersion.V4 => V4ReportLength,
		AlienFxProtocolVersion.V5 => V5ReportLength,
		_ => throw new NotSupportedException($"Protocol {version} is not supported for writing."),
	};

	public static bool IsWritable(AlienFxProtocolVersion version) => version is >= AlienFxProtocolVersion.V2 and <= AlienFxProtocolVersion.V5;

	public static bool CanReadStatus(AlienFxProtocolVersion version) => IsWritable(version);

	// ----- V2 / V3 -----

	public static byte[] BuildV1Reset(AlienFxProtocolVersion version)
	{
		var packet = V1Packet(version, 0x07);
		packet[2] = 0x04;
		return packet;
	}

	/// <summary>Builds a V2/V3 set-colour report for the lights in <paramref name="lightMask"/> (bit n = light n).</summary>
	public static byte[] BuildV1SetColor(AlienFxProtocolVersion version, byte chain, int lightMask, AlienFxColor color)
	{
		var packet = V1Packet(version, 0x03);
		packet[2] = chain;
		packet[3] = (byte)((lightMask >> 16) & 0xFF);
		packet[4] = (byte)((lightMask >> 8) & 0xFF);
		packet[5] = (byte)(lightMask & 0xFF);

		if (version == AlienFxProtocolVersion.V3)
		{
			packet[6] = color.Red;
			packet[7] = color.Green;
			packet[8] = color.Blue;
		}
		else
		{
			// V2 packs two colours into 4 bits per channel; the second colour is unused (zero).
			packet[6] = (byte)((color.Red & 0xF0) | ((color.Green & 0xF0) >> 4));
			packet[7] = (byte)(color.Blue & 0xF0);
			packet[8] = 0;
		}

		return packet;
	}

	public static byte[] BuildV1Loop(AlienFxProtocolVersion version) => V1Packet(version, 0x04);

	public static byte[] BuildV1Apply(AlienFxProtocolVersion version) => V1Packet(version, 0x05);

	public static byte[] BuildV1Status(AlienFxProtocolVersion version) => V1Packet(version, 0x06);

	// ----- V4 -----

	/// <summary>Builds a V4 control report. Types: 1 start new, 3 finish and play, 4 remove.</summary>
	public static byte[] BuildV4Control(byte controlType)
	{
		var packet = new byte[V4ReportLength];
		packet[1] = 0x03;
		packet[2] = 0x21;
		packet[3] = 0x00;
		packet[4] = controlType;
		packet[5] = 0xFF;
		packet[6] = 0xFF;
		return packet;
	}

	/// <summary>Builds a V4 report setting one colour on up to <see cref="V4MaxLightsPerReport"/> lights.</summary>
	public static byte[] BuildV4SetColor(AlienFxColor color, IReadOnlyList<int> lightIds)
	{
		if (lightIds.Count is 0 or > V4MaxLightsPerReport)
		{
			throw new ArgumentOutOfRangeException(nameof(lightIds), $"Between 1 and {V4MaxLightsPerReport} light ids are required.");
		}

		var packet = new byte[V4ReportLength];
		packet[1] = 0x03;
		packet[2] = 0x27;
		packet[3] = color.Red;
		packet[4] = color.Green;
		packet[5] = color.Blue;
		packet[6] = 0;
		packet[7] = (byte)lightIds.Count;
		for (var i = 0; i < lightIds.Count; i++)
		{
			packet[8 + i] = (byte)lightIds[i];
		}

		return packet;
	}

	// ----- V5 -----

	public static byte[] BuildV5Reset() => V5Packet(0x94);

	public static byte[] BuildV5Status() => V5Packet(0x93);

	/// <summary>Builds a V5 colour report for up to <see cref="V5MaxLightsPerReport"/> lights.</summary>
	public static byte[] BuildV5SetColor(AlienFxColor color, IReadOnlyList<int> lightIds) =>
		BuildV5SetColor(lightIds.Select(id => (id, color)).ToArray());

	/// <summary>Builds a V5 colour report giving each light its own colour.</summary>
	public static byte[] BuildV5SetColor(IReadOnlyList<(int LightId, AlienFxColor Color)> lights)
	{
		if (lights.Count is 0 or > V5MaxLightsPerReport)
		{
			throw new ArgumentOutOfRangeException(nameof(lights), $"Between 1 and {V5MaxLightsPerReport} lights are required.");
		}

		var packet = V5Packet(0x8C);
		packet[2] = 0x02;
		for (var i = 0; i < lights.Count; i++)
		{
			var offset = 4 + (i * 4);
			packet[offset] = (byte)(lights[i].LightId + 1);
			packet[offset + 1] = lights[i].Color.Red;
			packet[offset + 2] = lights[i].Color.Green;
			packet[offset + 3] = lights[i].Color.Blue;
		}

		return packet;
	}

	public static byte[] BuildV5Loop()
	{
		var packet = V5Packet(0x8C);
		packet[2] = 0x13;
		return packet;
	}

	public static byte[] BuildV5Apply()
	{
		var packet = V5Packet(0x8B);
		packet[2] = 0x01;
		packet[3] = 0xFF;
		return packet;
	}

	private static byte[] V1Packet(AlienFxProtocolVersion version, byte command)
	{
		var packet = new byte[GetReportLength(version)];
		packet[0] = V1ReportId;
		packet[1] = command;
		return packet;
	}

	private static byte[] V5Packet(byte command)
	{
		var packet = new byte[V5ReportLength];
		packet[0] = V5ReportId;
		packet[1] = command;
		return packet;
	}
}
