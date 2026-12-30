using System.Reflection;
using EmlakOfisi.Mobile.Pages;
using EmlakOfisi.Mobile.Services;

namespace EmlakOfisi.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Sunucu adresi derleme sırasında Office.props'tan gelir
        var baseUrl = typeof(MauiProgram).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "ApiBaseUrl").Value!;

        builder.Services.AddSingleton<ITokenStore, SecureTokenStore>();
        builder.Services.AddSingleton(new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(20) });
        builder.Services.AddSingleton<ApiClient>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<ContactsPage>();

        return builder.Build();
    }
}
