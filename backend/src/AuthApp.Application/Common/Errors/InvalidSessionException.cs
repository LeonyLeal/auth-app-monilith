namespace AuthApp.Application.Common.Errors;

public sealed class InvalidSessionException : AppException
{
    public InvalidSessionException()
        : base("invalid_session", "Invalid session.")
    {
    }
}
