using System.Diagnostics;

namespace AlienFx.Api.Internal;

/// <summary>
/// Detects Alienware Command Center processes, which re-apply their own lighting over ours. Read-only: never stops anything.
/// </summary>
internal static class AwccDetector
{
	private static readonly string[] NamePrefixes = ["AWCC", "AlienFXSubAgent", "AlienwareCommandCenter", "AlienFusion"];

	public static IReadOnlyList<string> GetRunningProcessNames()
	{
		var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var process in Process.GetProcesses())
		{
			using (process)
			{
				if (NamePrefixes.Any(p => process.ProcessName.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
				{
					names.Add(process.ProcessName);
				}
			}
		}

		return [.. names];
	}
}
