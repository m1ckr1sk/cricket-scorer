using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using WebApi.Helpers;

namespace UnitTest;

public class ErrorHandlerMiddlewareTest
{
    [Fact]
    public async Task GivenUnexpectedException_WhenHandled_ThenGeneric500MessageIsReturnedAndErrorIsLogged()
    {
        var logger = new TestLogger();
        var middleware = new ErrorHandlerMiddleware(
            _ => throw new InvalidOperationException("database password is missing"),
            logger);
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = "/health";
        context.Response.Body = new MemoryStream();

        await middleware.Invoke(context);

        context.Response.StatusCode.Should().Be((int)HttpStatusCode.InternalServerError);
        context.Response.ContentType.Should().Be("application/json");

        context.Response.Body.Position = 0;
        using var responseDocument = await JsonDocument.ParseAsync(context.Response.Body);
        responseDocument.RootElement.GetProperty("message").GetString()
            .Should().Be("An unexpected error occurred.");

        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Error);
        logger.Entries[0].Exception.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("database password is missing");
        logger.Entries[0].Message.Should().Contain("Unhandled exception while processing");
    }

    [Fact]
    public async Task GivenAppException_WhenHandled_ThenOriginalBadRequestMessageIsReturned()
    {
        var middleware = new ErrorHandlerMiddleware(
            _ => throw new AppException("validation failed"),
            new TestLogger());
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.Invoke(context);

        context.Response.StatusCode.Should().Be((int)HttpStatusCode.BadRequest);

        context.Response.Body.Position = 0;
        using var responseDocument = await JsonDocument.ParseAsync(context.Response.Body);
        responseDocument.RootElement.GetProperty("message").GetString()
            .Should().Be("validation failed");
    }

    [Fact]
    public async Task GivenARequestOverTheSizeLimit_WhenHandled_ThenTheClientIsToldAndNothingIsLogged()
    {
        var logger = new TestLogger();
        var middleware = new ErrorHandlerMiddleware(
            _ => throw new BadHttpRequestException("Request body too large. The max request body size is 5242880 bytes.", 413),
            logger);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.Invoke(context);

        context.Response.StatusCode.Should().Be((int)HttpStatusCode.RequestEntityTooLarge);

        context.Response.Body.Position = 0;
        using var responseDocument = await JsonDocument.ParseAsync(context.Response.Body);
        responseDocument.RootElement.GetProperty("message").GetString()
            .Should().Be("That is too large to send.");
        logger.Entries.Should().BeEmpty();
    }

    private sealed class TestLogger : ILogger<ErrorHandlerMiddleware>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
        }
    }

    private sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();

        public void Dispose()
        {
        }
    }
}
