namespace AlienFx.Api;

/// <summary>
/// Thrown when <see cref="AlienFxClientOptions.ThrowIfAwccRunning"/> is set and Alienware Command Center is running.
/// AlienFx.Api never closes or kills AWCC; the caller (or user) must do that.
/// </summary>
public sealed class AlienFxAwccConflictException : InvalidOperationException
{
	/// <summary>Creates the exception with a message naming the running processes.</summary>
	public AlienFxAwccConflictException(string message)
		: base(message)
	{
	}
}
