namespace DisputePortal.Domain.Common;

public enum ErrorType
{
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    BusinessRule = 4,
    Unauthorized = 5,
}

/// <summary>
/// An expected, recoverable failure. <see cref="Code"/> is a stable machine-readable identifier
/// that clients can rely on; <see cref="Message"/> is safe to show to a customer.
/// </summary>
public sealed record Error(string Code, string Message, ErrorType Type)
{
    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error BusinessRule(string code, string message) => new(code, message, ErrorType.BusinessRule);

    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);
}
