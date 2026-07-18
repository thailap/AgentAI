namespace Brain.Application;

public sealed record ProblemError(string Code, string Message, IReadOnlyDictionary<string,string>? Details = null);
public sealed class Result<T>
{
    private Result(T? value, ProblemError? error) { Value = value; Error = error; }
    public T? Value { get; }
    public ProblemError? Error { get; }
    public bool IsSuccess => Error is null;
    public static Result<T> Success(T value) => new(value, null);
    public static Result<T> Failure(ProblemError error) => new(default, error);
}
public sealed record CorrelationContext(string CorrelationId)
{
    public static CorrelationContext Create() => new(Guid.NewGuid().ToString("N"));
}
