namespace NileSpice.Domain.Common;

public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Forbidden
}

/// <summary>
/// A problem the caller can act on. <see cref="Code"/> is stable and is turned into
/// text in the visitor's language at the edge of the app. <see cref="Field"/> names the
/// form field it belongs to, when there is one.
/// </summary>
public sealed record Error(string Code, string? Field = null, ErrorKind Kind = ErrorKind.Validation)
{
    public static Error NotFound(string code) => new(code, null, ErrorKind.NotFound);

    public static Error Conflict(string code, string? field = null) => new(code, field, ErrorKind.Conflict);

    public static Error Forbidden(string code) => new(code, null, ErrorKind.Forbidden);
}
