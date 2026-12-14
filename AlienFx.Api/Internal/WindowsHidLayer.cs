#pragma warning disable SYSLIB1054 // DllImport is fine here; avoids requiring AllowUnsafeBlocks.
using System.Runtime.InteropServices;
using HidSharp;
using Microsoft.Win32.SafeHandles;

namespace AlienFx.Api.Internal;

/// <summary>
/// Windows HID layer. HidSharp enumerates and reads descriptors (no writes); output and feature reports are
/// sent with HidD_SetOutputReport / HidD_SetFeature, which AlienFX controllers require.
/// </summary>
internal sealed class WindowsHidLayer : IHidLayer
{
	public IReadOnlyList<HidDeviceDescriptor> Enumerate(IReadOnlyCollection<int> vendorIds)
	{
		var result = new List<HidDeviceDescriptor>();
		foreach (var device in DeviceList.Local.GetHidDevices().Where(d => vendorIds.Contains(d.VendorID)))
		{
			var usage = 0u;
			try
			{
				usage = device.GetReportDescriptor().DeviceItems.FirstOrDefault()?.Usages.GetAllValues().FirstOrDefault() ?? 0u;
			}
			catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException)
			{
				// Descriptor unreadable: leave usage 0 so the catalog skips it.
			}

			result.Add(new HidDeviceDescriptor(
				device.DevicePath,
				device.VendorID,
				device.ProductID,
				(int)(usage >> 16),
				(int)(usage & 0xFFFF),
				SafeLength(device.GetMaxOutputReportLength),
				SafeLength(device.GetMaxInputReportLength),
				SafeLength(device.GetMaxFeatureReportLength)));
		}

		return result;
	}

	public IHidChannel? Open(HidDeviceDescriptor descriptor)
	{
		const uint GenericRead = 0x80000000;
		const uint GenericWrite = 0x40000000;
		const uint ShareReadWrite = 3;
		const uint OpenExisting = 3;

		var handle = NativeMethods.CreateFileW(descriptor.Path, GenericRead | GenericWrite, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
		if (handle.IsInvalid)
		{
			handle.Dispose();
			return null;
		}

		return new WindowsHidChannel(handle);
	}

	private static int SafeLength(Func<int> read)
	{
		try
		{
			return read();
		}
		catch (Exception ex) when (ex is IOException or NotSupportedException)
		{
			return 0;
		}
	}

	private sealed class WindowsHidChannel(SafeFileHandle handle) : IHidChannel
	{
		public bool SetOutputReport(byte[] report) => NativeMethods.HidD_SetOutputReport(handle, report, report.Length);

		public bool SetFeatureReport(byte[] report) => NativeMethods.HidD_SetFeature(handle, report, report.Length);

		public bool GetInputReport(byte[] report) => NativeMethods.HidD_GetInputReport(handle, report, report.Length);

		public bool GetFeatureReport(byte[] report) => NativeMethods.HidD_GetFeature(handle, report, report.Length);

		public void Dispose() => handle.Dispose();
	}

	private static class NativeMethods
	{
		[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
		public static extern SafeFileHandle CreateFileW(string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

		[DllImport("hid.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool HidD_SetOutputReport(SafeFileHandle handle, byte[] buffer, int length);

		[DllImport("hid.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] buffer, int length);

		[DllImport("hid.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool HidD_GetInputReport(SafeFileHandle handle, byte[] buffer, int length);

		[DllImport("hid.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool HidD_GetFeature(SafeFileHandle handle, byte[] buffer, int length);
	}
}
