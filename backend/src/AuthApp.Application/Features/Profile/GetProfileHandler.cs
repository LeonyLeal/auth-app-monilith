using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Errors;

namespace AuthApp.Application.Features.Profile;

public sealed class GetProfileHandler
{
    private readonly IUserRepository _userRepository;

    public GetProfileHandler(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<ProfileResult> HandleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new InvalidSessionException();

        return new ProfileResult(user.Id, user.Name, user.Email);
    }
}
