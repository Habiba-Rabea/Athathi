using System.Diagnostics;

namespace Athathi.Middleware;

// Writes one log line per request: method, path, status code and how long it took.
// Useful to spot slow pages. It never logs request bodies (they may contain passwords).
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _log;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> log)
    {
        _next = next; _log = log;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var timer = Stopwatch.StartNew();
        await _next(context);
        timer.Stop();

        _log.LogInformation("{Method} {Path} -> {Status} in {Elapsed} ms",
            context.Request.Method, context.Request.Path, context.Response.StatusCode, timer.ElapsedMilliseconds);
    }
}
