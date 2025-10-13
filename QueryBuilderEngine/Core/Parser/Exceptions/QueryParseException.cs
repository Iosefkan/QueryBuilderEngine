namespace QueryBuilderEngine.Core.Parser.Exceptions;

public class QueryParseException(string message, Exception? innerException = null) 
    : Exception(message, innerException);