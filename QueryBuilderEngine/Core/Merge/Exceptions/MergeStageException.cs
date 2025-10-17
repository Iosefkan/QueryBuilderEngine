namespace QueryBuilderEngine.Core.Merge.Exceptions;

public class MergeStageException(string message, Exception e) : Exception(message, e);