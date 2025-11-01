namespace MinimalResult;

public partial class Result : ResultBase
{
    protected Exception? _exception;
    protected bool _isSuccess;
    protected Result() { }
    private Result WithException(Exception exception)
    {
        _exception = exception;
        _isSuccess = false;
        return this;
    }
    private Result WithSuccess()
    {
        _isSuccess = true;
        return this;
    }
    
    public override bool IsSuccess => _isSuccess;
    public override Exception? Exception => _exception;

    public Result ForwardException()
    {
        if (IsSuccess) throw new InvalidOperationException();
        return Fail(_exception!);
    }

    public Result<T> ForwardException<T>()
    {
        if (IsSuccess) throw new InvalidOperationException();
        return Fail<T>(_exception!);
    }

    public void Map(Action successAction, Action<Exception> failureAction)
    {
        switch (IsSuccess)
        {
            case true:
                successAction();
                break;
            case false:
                failureAction(Exception!);
                break;
        }
    }
    
    public T Map<T>(Func<T> successAction, Func<Exception, T> failureAction)
    {
        switch (IsSuccess)
        {
            case true:
                return successAction();
            case false:
                return failureAction(Exception!);
        }
    }
}