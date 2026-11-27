using System.Net;
using fAInance.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace fAInance.Web.Infrastructure;

/// <summary>
/// Handles "MongoDB is unreachable" failures with a 503 instead of a generic 500:
/// API callers get a problem-details response, browsers get a readable page explaining how to fix it.
/// </summary>
public sealed class DatabaseUnavailableExceptionHandler(
    IProblemDetailsService problemDetails,
    MongoContext mongo,
    ILogger<DatabaseUnavailableExceptionHandler> logger) : IExceptionHandler
{
    private const string Title = "Database unavailable";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (!MongoContext.IsConnectionFailure(exception))
            return false;

        logger.LogWarning("Request {Path} failed because MongoDB at {ConnectionString} is unreachable.",
            httpContext.Request.Path, mongo.ConnectionString);

        var detail = $"fAInance can't reach MongoDB at {mongo.ConnectionString}. " +
                     "Make sure the MongoDB server is running, or update MongoDb:ConnectionString in appsettings.json.";

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = "10";

        if (httpContext.Request.Path.StartsWithSegments("/api"))
        {
            return await problemDetails.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = Title,
                    Detail = detail
                },
                Exception = exception
            });
        }

        httpContext.Response.ContentType = "text/html; charset=utf-8";
        await httpContext.Response.WriteAsync(BuildPage(mongo.ConnectionString), cancellationToken);
        return true;
    }

    private static string BuildPage(string connectionString)
    {
        var cs = WebUtility.HtmlEncode(connectionString);
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>{{Title}} · fAInance</title>
                <style>
                    body { font-family: system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; background: #f6f8f7; color: #212529; margin: 0; }
                    main { max-width: 640px; margin: 10vh auto; background: #fff; border-radius: 12px; padding: 2rem 2.25rem;
                           box-shadow: 0 1px 3px rgba(0,0,0,.08); border-top: 6px solid #c8402f; }
                    h1 { margin-top: 0; font-size: 1.5rem; }
                    code, pre { background: #f1f3f5; border-radius: 6px; }
                    code { padding: .1rem .35rem; }
                    pre { padding: .75rem 1rem; overflow-x: auto; }
                    a.button { display: inline-block; margin-top: 1rem; padding: .5rem 1rem; border-radius: 6px; background: #1d6b52; color: #fff; text-decoration: none; }
                </style>
            </head>
            <body>
                <main>
                    <h1>Can't reach the database</h1>
                    <p>fAInance couldn't connect to MongoDB at <code>{{cs}}</code>.</p>
                    <p>Start a MongoDB server on that address, for example with Docker from the project folder:</p>
                    <pre>docker compose up -d</pre>
                    <p>…or point the app at another server by changing <code>MongoDb:ConnectionString</code> in
                       <code>src/fAInance.Web/appsettings.json</code>.</p>
                    <a class="button" href="">Try again</a>
                </main>
            </body>
            </html>
            """;
    }
}
