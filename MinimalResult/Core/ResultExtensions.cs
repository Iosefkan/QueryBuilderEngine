namespace MinimalResult;

public static class ResultExtensions
{
    public static Result<T> ToResult<T>(this T value)
    {
        return Result<T>.Success(value);
    }

    public static Result ToResult(this Exception exception)
    {
        return Result.Fail(exception);
    }
}