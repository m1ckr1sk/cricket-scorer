namespace WebApi.Helpers;

public class TooManyRequestsException(string message) : Exception(message);
