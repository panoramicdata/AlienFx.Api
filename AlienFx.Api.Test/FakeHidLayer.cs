using AlienFx.Api.Internal;

namespace AlienFx.Api.Test;

/// <summary>In-memory HID stack that records every report sent to each device path.</summary>
internal sealed class FakeHidLayer : IHidLayer
{
	private readonly List<HidDeviceDescriptor> _devices = [];

	public Dictionary<string, List<(string Kind, byte[] Report)>> Writes { get; } = [];

	public List<int> EnumeratedVendors { get; } = [];

	public HashSet<string> Unopenable { get; } = [];

	public FakeHidLayer Add(string path, int vid, int pid, int usagePage, int usage, int output, int input, int feature)
	{
		_devices.Add(new HidDeviceDescriptor(path, vid, pid, usagePage, usage, output, input, feature));
		return this;
	}

	public IReadOnlyList<HidDeviceDescriptor> Enumerate(IReadOnlyCollection<int> vendorIds)
	{
		EnumeratedVendors.AddRange(vendorIds);
		return _devices.Where(d => vendorIds.Contains(d.VendorId)).ToArray();
	}

	public IHidChannel? Open(HidDeviceDescriptor descriptor)
	{
		if (Unopenable.Contains(descriptor.Path))
		{
			return null;
		}

		Writes.TryAdd(descriptor.Path, []);
		return new Channel(Writes[descriptor.Path]);
	}

	public int WriteCount(string path) => Writes.TryGetValue(path, out var list) ? list.Count : 0;

	private sealed class Channel(List<(string Kind, byte[] Report)> log) : IHidChannel
	{
		public bool SetOutputReport(byte[] report)
		{
			log.Add(("output", (byte[])report.Clone()));
			return true;
		}

		public bool SetFeatureReport(byte[] report)
		{
			log.Add(("feature", (byte[])report.Clone()));
			return true;
		}

		public bool GetInputReport(byte[] report)
		{
			// Report "ready" for every protocol: V1 byte 0 = 0x10, V4 byte 2 = 33.
			report[0] = 0x10;
			if (report.Length > 2)
			{
				report[2] = 33;
			}

			return true;
		}

		public bool GetFeatureReport(byte[] report)
		{
			report[2] = 0;
			return true;
		}

		public void Dispose()
		{
			// Nothing to release: the fake channel only records reports in memory.
		}
	}
}
