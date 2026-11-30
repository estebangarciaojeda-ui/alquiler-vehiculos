using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SocioMobileApp.Models;
using SocioMobileApp.Services;

namespace SocioMobileApp.ViewModels;

/// <summary>Catálogo en vivo: carga, pull-to-refresh, sondeo de 12 s y navegación al detalle.</summary>
public partial class CatalogoViewModel(ApiService api) : ObservableObject
{
    private IDispatcherTimer? _sondeo;
    private bool _enCurso;

    public ObservableCollection<ServicioModel> Servicios { get; } = new();

    [ObservableProperty] private bool isRefreshing;
    [ObservableProperty] private bool cargando = true;
    [ObservableProperty] private string mensajeVacio = "Cargando…";

    [RelayCommand]
    private async Task RefreshCatalogoAsync()
    {
        try { await CargarAsync(silencioso: false); }
        finally { IsRefreshing = false; }
    }

    private async Task CargarAsync(bool silencioso)
    {
        if (_enCurso) return; // no solapar peticiones
        _enCurso = true;
        if (!silencioso) { Cargando = true; MensajeVacio = "Cargando…"; }
        try
        {
            var items = await api.GetCatalogoAsync();
            Servicios.Clear();
            foreach (var s in items) Servicios.Add(s);
            MensajeVacio = "No hay servicios disponibles en este momento.";
        }
        catch (ApiException e)
        {
            // En el sondeo se conserva lo último real; en carga explícita se informa.
            if (!silencioso) MensajeVacio = $"No se pudo cargar el catálogo. {e.Message}";
        }
        finally
        {
            _enCurso = false;
            Cargando = false;
        }
    }

    /// <summary>Llamar desde CatalogoPage.OnAppearing.</summary>
    public async Task IniciarAsync(IDispatcher dispatcher)
    {
        _sondeo ??= dispatcher.CreateTimer();
        _sondeo.Interval = TimeSpan.FromSeconds(12);
        _sondeo.Tick -= OnTick;
        _sondeo.Tick += OnTick;
        _sondeo.Start();
        await CargarAsync(silencioso: Servicios.Count > 0);
    }

    /// <summary>Llamar desde CatalogoPage.OnDisappearing: sin esto sigue llamando a la API.</summary>
    public void Detener() => _sondeo?.Stop();

    private async void OnTick(object? sender, EventArgs e) => await CargarAsync(silencioso: true);

    [RelayCommand]
    private Task VerDetalleAsync(ServicioModel? servicio) =>
        servicio is null ? Task.CompletedTask
            : Shell.Current.GoToAsync("detalle", new Dictionary<string, object> { ["servicio"] = servicio });

    [RelayCommand]
    private Task IrAMisReservasAsync() => Shell.Current.GoToAsync("misreservas");
}
