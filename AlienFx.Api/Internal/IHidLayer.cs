namespace AlienFx.Api.Internal;

/// <summary>
/// What the operating system tells us about one HID top-level collection, without opening it for writing.
/// </summary>
internal sealed record HidDeviceDescriptor(
	string Path,
	int VendorId,
	int ProductId,
	int UsagePage,
	int Usage,
	int OutputReportLength,
	int InputReportLength,
	int FeatureReportLength);

/// <summary>
/// An open HID channel. Buffers include the report id as their first byte.
/// </summary>
internal interface IHidChannel : IDisposable
{
	bool SetOutputReport(byte[] report);

	bool SetFeatureReport(byte[] report);

	bool GetInputReport(byte[] report);

	bool GetFeatureReport(byte[] report);
}

/// <summary>
/// Seam over the operating system HID stack so device selection and packet formats can be tested without hardware.
/// </summary>
internal interface IHidLayer
{
	/// <summary>Lists HID collections whose vendor id is in <paramref name="vendorIds"/>. Must not open other vendors' devices.</summary>
	IReadOnlyList<HidDeviceDescriptor> Enumerate(IReadOnlyCollection<int> vendorIds);

	/// <summary>Opens a channel for writing, or returns null when that fails.</summary>
	IHidChannel? Open(HidDeviceDescriptor descriptor);
}
