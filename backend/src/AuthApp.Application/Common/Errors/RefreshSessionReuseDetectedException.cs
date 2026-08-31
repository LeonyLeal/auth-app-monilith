namespace AuthApp.Application.Common.Errors;

/// <summary>
/// Indicates that refresh-token reuse was detected and the store atomically
/// revoked every session in the affected refresh-token family.
/// </summary>
public sealed class RefreshSessionReuseDetectedException : Exception
{
}
