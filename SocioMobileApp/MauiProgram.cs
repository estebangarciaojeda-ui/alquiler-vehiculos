using SocioMobileApp.Services;
using SocioMobileApp.ViewModels;
using SocioMobileApp.Views;

namespace SocioMobileApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Un solo HttpClient (y una sola cookie de sesión) para toda la app.
        builder.Services.AddSingleton<ApiService>();

        builder.Services.AddSingleton<CatalogoViewModel>();
        builder.Services.AddSingleton<CatalogoPage>();
        builder.Services.AddTransient<DetalleViewModel>();
        builder.Services.AddTransient<DetallePage>();
        builder.Services.AddTransient<MisReservasViewModel>();
        builder.Services.AddTransient<MisReservasPage>();
        builder.Services.AddTransient<VoucherViewModel>();
        builder.Services.AddTransient<VoucherQrPage>();
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<LoginPage>();

        return builder.Build();
    }
}
