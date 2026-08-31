using EmailAddressAttribute = System.ComponentModel.DataAnnotations.EmailAddressAttribute;
using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;

namespace AuthApp.Application.Features.Profile;

public sealed class UpdateProfileHandler
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;

    public UpdateProfileHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
    }

    public async Task<ProfileResult> HandleAsync(UpdateProfileCommand command, CancellationToken cancellationToken)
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

        var passwordsAreAllEmpty = string.IsNullOrEmpty(command.CurrentPassword)
            && string.IsNullOrEmpty(command.NewPassword)
            && string.IsNullOrEmpty(command.ConfirmNewPassword);
        var passwordsAreAllPresent = !string.IsNullOrEmpty(command.CurrentPassword)
            && !string.IsNullOrEmpty(command.NewPassword)
            && !string.IsNullOrEmpty(command.ConfirmNewPassword);

        if (!passwordsAreAllEmpty && !passwordsAreAllPresent)
        {
            if (string.IsNullOrEmpty(command.CurrentPassword))
            {
                AddError(errors, "currentPassword", "Current password is required.");
            }

            if (string.IsNullOrEmpty(command.NewPassword))
            {
                AddError(errors, "newPassword", "New password is required.");
            }

            if (string.IsNullOrEmpty(command.ConfirmNewPassword))
            {
                AddError(errors, "confirmNewPassword", "Password confirmation is required.");
            }
        }
        else if (passwordsAreAllPresent)
        {
            if (string.IsNullOrWhiteSpace(command.NewPassword) || command.NewPassword.Length < 6)
            {
                AddError(errors, "newPassword", "Password must be at least 6 characters.");
            }

            if (!string.Equals(command.NewPassword, command.ConfirmNewPassword, StringComparison.Ordinal))
            {
                AddError(errors, "confirmNewPassword", "Password confirmation must match.");
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(
                errors.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.ToArray(),
                    StringComparer.Ordinal));
        }

        var user = await _userRepository.GetByIdAsync(command.UserId, cancellationToken)
            ?? throw new InvalidSessionException();

        var normalizedEmail = email.ToUpperInvariant();
        var emailOwner = await _userRepository.GetByNormalizedEmailAsync(normalizedEmail, cancellationToken);

        if (emailOwner is not null && emailOwner.Id != command.UserId)
        {
            throw new ConflictException(
                "email_already_registered",
                "Email is already registered.");
        }

        string? passwordHash = null;

        if (passwordsAreAllPresent)
        {
            if (!_passwordHasher.Verify(command.CurrentPassword!, user.PasswordHash))
            {
                throw new AuthenticationException();
            }

            passwordHash = _passwordHasher.Hash(command.NewPassword!);
        }

        user.UpdateProfile(name, email, normalizedEmail, passwordHash, DateTime.UtcNow);

        await _userRepository.UpdateAsync(user, cancellationToken);

        return new ProfileResult(user.Id, user.Name, user.Email);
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
