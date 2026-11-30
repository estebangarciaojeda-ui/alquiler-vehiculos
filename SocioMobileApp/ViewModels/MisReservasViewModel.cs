using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SocioMobileApp.Models;
using SocioMobileApp.Services;

namespace SocioMobileApp.ViewModels;

/// <summary>Historial del cliente con sesión, regla de 24 h y cancelación con refresco inmediato.</summary>
public partial class MisReservasViewModel(ApiService api) : ObservableObject
{
    private IDispatcherTimer? _sondeo;
    private int _epoch; // descarta respuestas de sondeo iniciadas antes de cancelar o refrescar

    public ObservableCollection<ReservaModel> Reservas { get; } = new();

    [ObservableProperty] private bool isRefreshing;
    [ObservableProperty] private string mensajeVacio = "Cargando…";
    [ObservableProperty] private string cuentaTexto = "";

    /// <summary>Llamar desde MisReservasPage.OnAppearing.</summary>
    public async Task IniciarAsync(IDispatcher dispatcher)
    {
        if (api.Sesion is null && await api.VerificarSesionAsync() is null)
        {
            await Shell.Current.GoToAsync("login");
            return;
        }
        CuentaTexto = $"Reservas de {api.Sesion!.Email}";
        _sondeo ??= dispatcher.CreateTimer();
        _sondeo.Interval = TimeSpan.FromSeconds(12);
        _sondeo.Tick -= OnTick;
        _sondeo.Tick += OnTick;
        _sondeo.Start();
        await CargarAsync(silencioso: false);
    }

    public void Detener() => _sondeo?.Stop();

    private async void OnTick(object? sender, EventArgs e) => await CargarAsync(silencioso: true);

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try { _epoch++; await CargarAsync(silencioso: false); }
        finally { IsRefreshing = false; }
    }

    private async Task CargarAsync(bool silencioso)
    {
        if (api.Sesion is null) return;
        var epoch = _epoch;
        try
        {
            var lista = await api.GetMisReservasAsync(api.Sesion.Email);
            if (epoch != _epoch) return; // un GET lento no repinta CONFIRMADA sobre una tarjeta recién cancelada
            Reservas.Clear();
            foreach (var r in lista) Reservas.Add(r);
            MensajeVacio = "Todavía no tienes reservas.";
        }
        catch (ApiException e)
        {
            if (e.Status == 401) { await Shell.Current.GoToAsync("login"); return; }
            if (!silencioso && epoch == _epoch) MensajeVacio = $"No se pudieron cargar tus reservas. {e.Message}";
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task CancelarAsync(ReservaModel? reserva)
    {
        if (reserva is null || !reserva.PuedeCancelar) return;
        var confirmar = await Shell.Current.DisplayAlertAsync("Cancelar reserva",
            $"¿Cancelar la reserva {reserva.Codigo}? El auto vuelve a quedar disponible y se reembolsa el 100 %.", "Sí, cancelar", "Volver");
        if (!confirmar) return;

        _epoch++;
        try
        {
            await api.CancelarReservaAsync(reserva.Id, Guid.NewGuid().ToString());
            reserva.Estado = "CANCELADA"; // la tarjeta cambia al instante
            _epoch++;
            await CargarAsync(silencioso: false); // y luego se muestra lo que registró el servidor
        }
        catch (ApiException e)
        {
            await Shell.Current.DisplayAlertAsync("No se pudo cancelar", e.Message, "Aceptar");
        }
    }

    [RelayCommand]
    private Task VerVoucherAsync(ReservaModel? reserva) =>
        reserva is null ? Task.CompletedTask
            : Shell.Current.GoToAsync("voucher", new Dictionary<string, object> { ["reservaModelo"] = reserva });

    [RelayCommand]
    private async Task CerrarSesionAsync()
    {
        Detener();
        try { await api.LogoutAsync(); } catch (ApiException) { }
        Reservas.Clear();
        await Shell.Current.GoToAsync("..");
    }
}
