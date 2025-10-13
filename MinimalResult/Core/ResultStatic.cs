namespace MinimalResult;

public partial class Result
{
    // Base result
    public static Result Fail(string message)
    {
        return new Result()
            .WithException(new Exception(message));
    }

    public static Result Fail<T>() where T : Exception, new()
    {
        return new Result()
            .WithException(new T());
    }

    public static Result Fail(Exception exception)
    {
        return new Result()
            .WithException(exception);
    }

    public static Result Success()
    {
        return new Result()
            .WithSuccess();
    }

    // Generic result
    public static Result<T> Success<T>(T value)
    {
        return Result<T>.Success(value);
    }
    public static Result<T> Fail<T>(string message)
    {
        return Result<T>.Fail(new Exception(message));
    }

    public static Result<TR> Fail<TE, TR>() where TE : Exception, new()
    {
        return Result<TR>.Fail(new TE());
    }

    public static Result<T> Fail<T>(Exception exception)
    {
        return Result<T>.Fail(exception);
    }
    
    // Try
    public static Result Try(Action tryAction)
    {
        try
        {
            tryAction();
            return Success();
        }
        catch (Exception e)
        {
            return Fail(e);
        }
    }

    public static Result<T> Try<T>(Func<T> tryAction)
    {
        try
        {
            return tryAction().ToResult();
        }
        catch (Exception e)
        {
            return Fail<T>(e);
        }
    }
    
    public static async Task<Result<T>> Try<T>(Func<Task<T>> tryAction)
    {
        try
        {
            return (await tryAction()).ToResult();
        }
        catch (Exception e)
        {
            return Fail<T>(e);
        }
    }
}