using EmlakOfisi.WebUI.Models;

namespace EmlakOfisi.WebUI.Extensions
{
    // /api altındaki beklenmeyen hatalar hata sayfası (HTML) yerine JSON döner; ayrıntı yanıta yazılmaz, loglanır.
    public static class ApiErrorExtensions
    {
        public static IApplicationBuilder UseApiJsonErrors(this IApplicationBuilder app) =>
            app.UseWhen(context => context.Request.Path.StartsWithSegments("/api"),
                api => api.UseExceptionHandler(handler => handler.Run(context =>
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    return context.Response.WriteAsJsonAsync(new ApiError("server_error",
                        "Sunucuda bir hata oluştu. Lütfen biraz sonra tekrar deneyin."));
                })));
    }
}
