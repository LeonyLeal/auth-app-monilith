namespace AuthApp.Application.Common.Errors;

public sealed class AuthenticationException : AppException
{
    public AuthenticationException()
        : base("invalid_credentials", "Invalid credentials.")
    {
    }
}
