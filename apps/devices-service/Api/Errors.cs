using DevicesService.Services;

namespace DevicesService.Api;

public static class Errors
{
    /// <summary>Returns all errors in the format described in the API specification.</summary>
    public static void UseApiErrors(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next();
            }
            catch (ApiException e)
            {
                await WriteAsync(context, e.StatusCode, e.Code, e.Message);
            }
            catch (BadHttpRequestException)
            {
                await WriteAsync(context, 400, "bad_request", "Одно из полей в неверном формате");
            }
            catch (Exception e) when (!context.RequestAborted.IsCancellationRequested)
            {
                app.Logger.LogError(e, "Unhandled error");
                await WriteAsync(context, 500, "internal_error", "Внутренняя ошибка сервера");
            }
        });
    }

    private static Task WriteAsync(HttpContext context, int status, string code, string message)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ErrorResponse(code, message));
    }
}
