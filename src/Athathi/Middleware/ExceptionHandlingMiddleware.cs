namespace Athathi.Middleware;

// Catches any error that nobody else handled, writes it to the log, and shows the friendly error page.
// In Development it rethrows, so the developer still sees the full error details.
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _log;
    private readonly IHostEnvironment _env;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> log, IHostEnvironment env)
    {
        _next = next; _log = log; _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);

            // If the response already started we cannot change it, so let the error bubble up.
            if (_env.IsDevelopment() || context.Response.HasStarted) throw;

            context.Response.Clear();
            context.Response.Redirect("/Error");
        }
    }
}
