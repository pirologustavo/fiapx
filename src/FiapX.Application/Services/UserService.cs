using FiapX.Application.Abstractions;
using FiapX.Domain.Users;

namespace FiapX.Application.Services;

public enum RegistrationResult { Created, InvalidInput, EmailAlreadyUsed }

public sealed class UserService(IUserRepository users, IPasswordHasher passwords)
{
    public async Task<RegistrationResult> RegisterAsync(string email, string password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || !email.Contains('@') || password.Length < 10)
            return RegistrationResult.InvalidInput;
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await users.EmailExistsAsync(normalizedEmail, cancellationToken)) return RegistrationResult.EmailAlreadyUsed;
        await users.AddAsync(new AppUser { Email = normalizedEmail, PasswordHash = passwords.Hash(password) }, cancellationToken);
        return RegistrationResult.Created;
    }

    public async Task<AppUser?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), cancellationToken);
        return user is not null && passwords.Verify(password, user.PasswordHash) ? user : null;
    }
}
