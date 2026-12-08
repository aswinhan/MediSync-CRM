namespace Modules.Common.Domain.Primitives;

public sealed record Error(
    string Code,
    string Description,
    ErrorType Type,
    IReadOnlyCollection<Error>? ValidationErrors = null)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    public static readonly Error NullValue = new(
        "General.NullValue",
        "A required value was null.",
        ErrorType.Validation);

    public static Error Failure(string code, string description) =>
        new(code, description, ErrorType.Failure);

    public static Error Validation(
        string code,
        string description,
        IReadOnlyCollection<Error>? validationErrors = null) =>
        new(code, description, ErrorType.Validation, validationErrors);

    public static Error NotFound(string code, string description) =>
        new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) =>
        new(code, description, ErrorType.Conflict);

    public static Error Unauthorized(string code, string description) =>
        new(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string description) =>
        new(code, description, ErrorType.Forbidden);

    public static Error Locked(string code, string description) =>
        new(code, description, ErrorType.Locked);
}
