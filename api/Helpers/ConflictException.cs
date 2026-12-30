namespace WebApi.Helpers;

/// <summary>Someone else has changed the data since the client last read it.</summary>
public class ConflictException(string message) : Exception(message);
