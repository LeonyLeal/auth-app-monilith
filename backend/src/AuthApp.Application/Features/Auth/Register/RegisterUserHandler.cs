using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Users;

namespace AuthApp.Application.Features.Auth.Register;

public sealed class RegisterUserHandler
{
    private static readonly System.ComponentModel.DataAnnotations.EmailAddressAttribute EmailValidator = new();

    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;

    public RegisterUserHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
    }

    public async Task<RegisterUserResult> HandleAsync(
        RegisterUserCommand command,
        CancellationToken cancellationToken)
    {
        var name = command.Name.Trim();
        var email = command.Email.Trim();
        var errors = new Dictionary<string, List<string>>();

        if (name.Length is < 3 or > 100)
        {
            AddError(errors, "name", "Name must be between 3 and 100 characters.");
        }

        if (email.Length is < 1 or > 254 || !EmailValidator.IsValid(email))
        {
            AddError(errors, "email", "Email must be a valid email address.");
        }

        if (string.IsNullOrWhiteSpace(command.Password) || command.Password.Length < 6)
        {
            AddError(errors, "password", "Password must be at least 6 characters.");
        }

        if (string.IsNullOrWhiteSpace(command.ConfirmPassword))
        {
            AddError(errors, "confirmPassword", "Password confirmation is required.");
        }
        else if (!string.Equals(command.Password, command.ConfirmPassword, StringComparison.Ordinal))
        {
            AddError(errors, "confirmPassword", "Password confirmation must match.");
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(
                errors.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.ToArray(),
                    StringComparer.Ordinal));
        }

        var normalizedEmail = email.ToUpperInvariant();

        if (await _userRepository.ExistsByNormalizedEmailAsync(normalizedEmail, cancellationToken))
        {
            throw new ConflictException(
                "email_already_registered",
                "Email is already registered.");
        }

        var passwordHash = _passwordHasher.Hash(command.Password);
        var user = User.Create(name, email, normalizedEmail, passwordHash);

        await _userRepository.AddAsync(user, cancellationToken);

        return new RegisterUserResult(user.Id, user.Name, user.Email);
    }

    private static void AddError(
        IDictionary<string, List<string>> errors,
        string key,
        string message)
    {
        if (!errors.TryGetValue(key, out var fieldErrors))
        {
            fieldErrors = [];
            errors[key] = fieldErrors;
        }

        fieldErrors.Add(message);
    }
}
