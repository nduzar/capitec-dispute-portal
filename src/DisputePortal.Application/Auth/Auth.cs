using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Customers;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record CustomerProfileDto(Guid Id, string FirstName, string LastName, string Email);

public static class AuthErrors
{
    // One message for both "unknown e-mail" and "wrong password" to prevent account enumeration.
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("auth.invalid_credentials", "The e-mail address or password is incorrect.");

    public static readonly Error SessionInvalid =
        Error.Unauthorized("auth.session_invalid", "Your session is no longer valid. Please sign in again.");
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class LoginHandler(IApplicationDbContext db, IPasswordHasher passwordHasher)
{
    public async Task<Result<CustomerProfileDto>> HandleAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = Customer.NormaliseEmail(request.Email);
        var customer = await db.Customers
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Email == email, cancellationToken);

        // Always verify, even for unknown users, so timing does not leak which accounts exist.
        var passwordMatches = passwordHasher.Verify(customer?.PasswordHash, request.Password);

        if (customer is null || !passwordMatches)
        {
            return AuthErrors.InvalidCredentials;
        }

        return new CustomerProfileDto(customer.Id, customer.FirstName, customer.LastName, customer.Email);
    }
}

public sealed class GetCurrentCustomerHandler(IApplicationDbContext db)
{
    public async Task<Result<CustomerProfileDto>> HandleAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var profile = await db.Customers
            .AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new CustomerProfileDto(c.Id, c.FirstName, c.LastName, c.Email))
            .SingleOrDefaultAsync(cancellationToken);

        return profile is null ? AuthErrors.SessionInvalid : profile;
    }
}
