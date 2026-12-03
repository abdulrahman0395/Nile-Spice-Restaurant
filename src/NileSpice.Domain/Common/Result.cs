namespace NileSpice.Domain.Common;

/// <summary>Lets generic code build a failed result without knowing the exact type.</summary>
public interface IFailable<TSelf>
{
    static abstract TSelf FromErrors(IReadOnlyList<Error> errors);
}

/// <summary>Result pattern: expected failures are returned as values, not thrown.</summary>
public class Result : IFailable<Result>
{
    protected Result(IReadOnlyList<Error> errors) => Errors = errors;

    public IReadOnlyList<Error> Errors { get; }

    public bool IsSuccess => Errors.Count == 0;

    public bool IsFailure => !IsSuccess;

    public bool Has(ErrorKind kind) => Errors.Any(e => e.Kind == kind);

    public static Result Success() => new([]);

    public static Result Failure(params IReadOnlyList<Error> errors) => new(RequireAny(errors));

    static Result IFailable<Result>.FromErrors(IReadOnlyList<Error> errors) => Failure(errors);

    protected static IReadOnlyList<Error> RequireAny(IReadOnlyList<Error> errors) =>
        errors.Count > 0 ? errors : throw new ArgumentException("A failed result needs at least one error.", nameof(errors));
}

public sealed class Result<T> : Result, IFailable<Result<T>>
{
    private readonly T? _value;

    private Result(T value) : base([]) => _value = value;

    private Result(IReadOnlyList<Error> errors) : base(errors)
    {
    }

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("A failed result has no value.");

    public static Result<T> Success(T value) => new(value);

    public static new Result<T> Failure(params IReadOnlyList<Error> errors) => new(RequireAny(errors));

    static Result<T> IFailable<Result<T>>.FromErrors(IReadOnlyList<Error> errors) => Failure(errors);

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Failure(error);
}
