namespace AuthApp.Application.Common.Errors;

public sealed class ConflictException : AppException
{
    public ConflictException(string code, string message)
        : base(code, message)
    {
    }
}
