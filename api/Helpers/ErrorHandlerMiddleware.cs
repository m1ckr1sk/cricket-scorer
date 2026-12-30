namespace WebApi.Helpers;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

public class ErrorHandlerMiddleware
{
    private const string GenericUnexpectedErrorMessage = "An unexpected error occurred.";

    private readonly RequestDelegate _next;
    private readonly ILogger _logger;

    public ErrorHandlerMiddleware(RequestDelegate next, ILogger<ErrorHandlerMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception error)
        {
            var response = context.Response;
            response.ContentType = "application/json";
            var clientMessage = error.Message;

            switch (error)
            {
                case AppException:
                    // custom application error
                    response.StatusCode = (int)HttpStatusCode.BadRequest;
                    break;
                case ConflictException:
                    response.StatusCode = (int)HttpStatusCode.Conflict;
                    break;
                case TooManyRequestsException:
                    response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                    break;
                case BadHttpRequestException badRequest:
                    // the server could not read the request, usually because it is over the size limit
                    response.StatusCode = badRequest.StatusCode;
                    if (badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge)
                        clientMessage = "That is too large to send.";
                    break;
                case KeyNotFoundException:
                    // not found error
                    response.StatusCode = (int)HttpStatusCode.NotFound;
                    break;
                default:
                    // unhandled error
                    _logger.LogError(error, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);
                    response.StatusCode = (int)HttpStatusCode.InternalServerError;
                    clientMessage = GenericUnexpectedErrorMessage;
                    break;
            }

            var result = JsonSerializer.Serialize(new { message = clientMessage });
            await response.WriteAsync(result);
        }
    }
}
