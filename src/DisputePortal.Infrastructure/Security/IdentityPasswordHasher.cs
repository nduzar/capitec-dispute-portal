using DisputePortal.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace DisputePortal.Infrastructure.Security;

/// <summary>
/// Wraps ASP.NET Core Identity's PBKDF2 hasher (HMAC-SHA512, 100k iterations, per-hash salt and
/// self-describing format so the work factor can be raised without invalidating stored hashes).
/// </summary>
public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Subject = new();
    private static readonly Lazy<string> DummyHash = new(() => Hasher.HashPassword(Subject, Guid.NewGuid().ToString()));

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        return Hasher.HashPassword(Subject, password);
    }

    public bool Verify(string? hash, string password)
    {
        var result = Hasher.VerifyHashedPassword(Subject, hash ?? DummyHash.Value, password ?? string.Empty);
        return hash is not null && result != PasswordVerificationResult.Failed;
    }
}
