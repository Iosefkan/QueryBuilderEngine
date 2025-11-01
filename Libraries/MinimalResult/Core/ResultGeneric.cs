namespace MinimalResult;

public class Result<T> : Result
{
    private T? _value;
    private Result() { }
    private Result<T> WithResult(T value)
    {
        _value = value;
        _isSuccess = true;
        return this;
    }
    private Result<T> WithException(Exception exception)
    {
        _exception = exception;
        _isSuccess = false;
        return this;
    }
    
    public static implicit operator Result<T>(T value) => new Result<T>().WithResult(value);
    public override bool IsSuccess => _isSuccess;
    public T Value => _value ?? throw new InvalidOperationException();

    internal static Result<T> Success(T value)
    {
        return new Result<T>()
            .WithResult(value);
    }
    
    internal new static Result<T> Fail(string message)
    {
        return new Result<T>()
            .WithException(new Exception(message));
    }

    internal new static Result<T> Fail<TE>() where TE : Exception, new()
    {
        return new Result<T>()
            .WithException(new TE());
    }

    internal new static Result<T> Fail(Exception exception)
    {
        return new Result<T>()
            .WithException(exception);
    }

    public TR Map<TR>(Func<T, TR> successAction, Func<Exception, TR> failureAction)
    {
        switch (IsSuccess)
        {
            case true:
                return successAction(Value);
            case false:
                return failureAction(Exception!);
        }
    }
    
    public void Map(Action<T> successAction, Action<Exception> failureAction)
    {
        switch (IsSuccess)
        {
            case true:
                successAction(Value);
                break;
            case false:
                failureAction(Exception!);
                break;
        }
    }
}