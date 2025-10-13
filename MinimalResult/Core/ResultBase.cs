namespace MinimalResult;

public abstract class ResultBase
{
    public abstract bool IsSuccess { get; }
    
    public abstract Exception? Exception { get; }
}