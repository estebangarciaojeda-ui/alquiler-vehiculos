using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SocioMobileApp.Services;

namespace SocioMobileApp.ViewModels;

/// <summary>Inicio de sesión o registro del cliente (POST /api/v1/cuentas/login | registro). La API no se toca ante un 401.</summary>
public partial class LoginViewModel(ApiService api) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBoton))]
    [NotifyPropertyChangedFor(nameof(TextoCambio))]
    private bool esRegistro;

    [ObservableProperty] private string nombre = "";
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string contrasena = "";
    [ObservableProperty] private string? error;

    public string TextoBoton => EsRegistro ? "Crear cuenta" : "Iniciar sesión";
    public string TextoCambio => EsRegistro ? "¿Ya tienes cuenta? Inicia sesión" : "¿No tienes cuenta? Regístrate";

    [RelayCommand]
    private void CambiarModo() { EsRegistro = !EsRegistro; Error = null; }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task EnviarAsync()
    {
        Error = null;
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrEmpty(Contrasena) || (EsRegistro && string.IsNullOrWhiteSpace(Nombre)))
        {
            Error = "Completa todos los campos.";
            return;
        }
        try
        {
            if (EsRegistro) await api.RegistroAsync(Nombre.Trim(), Email.Trim(), Contrasena);
            else await api.LoginAsync(Email.Trim(), Contrasena);
            Contrasena = "";
            await Shell.Current.GoToAsync("..");
        }
        catch (ApiException e)
        {
            Error = e.Message;
        }
    }
}
