namespace DisputePortal.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Verifies <paramref name="password"/>. When <paramref name="hash"/> is <c>null</c> (unknown user) the
    /// implementation still performs a full hash comparison so response timing does not reveal which
    /// e-mail addresses are registered.
    /// </summary>
    bool Verify(string? hash, string password);
}
