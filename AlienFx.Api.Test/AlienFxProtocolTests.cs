using AlienFx.Api.Internal;
using Xunit;

namespace AlienFx.Api.Test;

public sealed class AlienFxProtocolTests
{
	private static readonly AlienFxColor Color = AlienFxColor.FromRgb(0xA1, 0xB2, 0xC3);

	[Fact]
	public void V3_SetColor_Is12BytesWithMaskAndFullColour()
	{
		var packet = AlienFxProtocol.BuildV1SetColor(AlienFxProtocolVersion.V3, 7, 0x000020, Color);

		Assert.Equal(12, packet.Length);
		Assert.Equal(new byte[] { 0x02, 0x03, 7, 0x00, 0x00, 0x20, 0xA1, 0xB2, 0xC3, 0, 0, 0 }, packet);
	}

	[Fact]
	public void V2_SetColor_Is9BytesWithNibblePackedColour()
	{
		var packet = AlienFxProtocol.BuildV1SetColor(AlienFxProtocolVersion.V2, 1, 0x000001, Color);

		Assert.Equal(9, packet.Length);
		Assert.Equal(new byte[] { 0x02, 0x03, 1, 0x00, 0x00, 0x01, 0xAB, 0xC0, 0x00 }, packet);
	}

	[Fact]
	public void V1_ControlPackets_UseExpectedCommands()
	{
		Assert.Equal(new byte[] { 0x02, 0x07, 0x04 }, AlienFxProtocol.BuildV1Reset(AlienFxProtocolVersion.V3)[..3]);
		Assert.Equal((byte)0x04, AlienFxProtocol.BuildV1Loop(AlienFxProtocolVersion.V3)[1]);
		Assert.Equal((byte)0x05, AlienFxProtocol.BuildV1Apply(AlienFxProtocolVersion.V3)[1]);
		Assert.Equal((byte)0x06, AlienFxProtocol.BuildV1Status(AlienFxProtocolVersion.V2)[1]);
	}

	[Fact]
	public void V4_SetColor_Is34BytesWithReportIdZeroAndLightIds()
	{
		var packet = AlienFxProtocol.BuildV4SetColor(Color, [2, 0]);

		Assert.Equal(34, packet.Length);
		Assert.Equal(new byte[] { 0x00, 0x03, 0x27, 0xA1, 0xB2, 0xC3, 0x00, 0x02, 2, 0 }, packet[..10]);
	}

	[Theory]
	[InlineData(4)]
	[InlineData(1)]
	[InlineData(3)]
	public void V4_Control_CarriesControlType(byte type)
	{
		var packet = AlienFxProtocol.BuildV4Control(type);

		Assert.Equal(34, packet.Length);
		Assert.Equal(new byte[] { 0x00, 0x03, 0x21, 0x00, type, 0xFF, 0xFF }, packet[..7]);
	}

	[Fact]
	public void V5_SetColor_Is64ByteFeatureReportWithOneBasedLightIds()
	{
		var packet = AlienFxProtocol.BuildV5SetColor(Color, [0, 9]);

		Assert.Equal(64, packet.Length);
		Assert.Equal(new byte[] { 0xCC, 0x8C, 0x02, 0x00, 1, 0xA1, 0xB2, 0xC3, 10, 0xA1, 0xB2, 0xC3 }, packet[..12]);
		Assert.Equal(new byte[] { 0xCC, 0x8C, 0x13 }, AlienFxProtocol.BuildV5Loop()[..3]);
		Assert.Equal(new byte[] { 0xCC, 0x8B, 0x01, 0xFF }, AlienFxProtocol.BuildV5Apply()[..4]);
	}

	[Fact]
	public void V4_SetColor_RejectsTooManyLights()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => AlienFxProtocol.BuildV4SetColor(Color, Enumerable.Range(0, 27).ToArray()));
	}

	[Theory]
	[InlineData(AlienFxProtocolVersion.V2, 9)]
	[InlineData(AlienFxProtocolVersion.V3, 12)]
	[InlineData(AlienFxProtocolVersion.V4, 34)]
	[InlineData(AlienFxProtocolVersion.V5, 64)]
	public void ReportLength_MatchesProtocolVersion(AlienFxProtocolVersion version, int length)
	{
		Assert.Equal(length, AlienFxProtocol.GetReportLength(version));
		Assert.True(AlienFxProtocol.IsWritable(version));
	}

	[Theory]
	[InlineData(AlienFxProtocolVersion.V6)]
	[InlineData(AlienFxProtocolVersion.V7)]
	[InlineData(AlienFxProtocolVersion.V8)]
	public void V6ToV8_AreRecognisedButNotWritable(AlienFxProtocolVersion version)
	{
		Assert.False(AlienFxProtocol.IsWritable(version));
		Assert.Throws<NotSupportedException>(() => AlienFxProtocol.GetReportLength(version));
	}

	[Fact]
	public void BuildLoopPacket_UsesLoopCommand()
	{
		var packet = AlienFxProtocol.BuildLoopPacket(12);
		Assert.Equal((byte)0x02, packet[0]);
		Assert.Equal((byte)0x04, packet[1]);
	}

	[Fact]
	public void BuildSetColorPacket_UnknownZone_ThrowsNotSupportedException()
	{
		Assert.Throws<NotSupportedException>(() => AlienFxProtocol.BuildSetColorPacket((AlienFxZone)99, AlienFxColor.FromRgb(1, 2, 3), 12));
	}

	[Fact]
	public void BuildSetColorPacket_MacroKeys_UsesCommand0x83()
	{
		var packet = AlienFxProtocol.BuildSetColorPacket(AlienFxZone.MacroKeys, AlienFxColor.FromRgb(1, 2, 3), 12);
		Assert.Equal((byte)0x83, packet[1]);
	}

	[Fact]
	public void BuildSetColorPacket_PowerButton_UsesCommand0x01AndLocationByte()
	{
		var packet = AlienFxProtocol.BuildSetColorPacket(AlienFxZone.PowerButton, AlienFxColor.FromRgb(1, 2, 3), 12);
		Assert.Equal((byte)0x01, packet[1]);
		Assert.Equal((byte)0x01, packet[4]);
	}

	[Fact]
	public void EmptyPacket_RejectsShortLength()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => AlienFxProtocol.EmptyPacket(8));
	}

	[Fact]
	public void EmptyPacket_ReturnsRequestedLength()
	{
		Assert.Equal(9, AlienFxProtocol.EmptyPacket(9).Length);
	}
}
