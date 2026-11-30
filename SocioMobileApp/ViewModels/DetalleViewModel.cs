using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SocioMobileApp.Models;
using SocioMobileApp.Services;

namespace SocioMobileApp.ViewModels;

/// <summary>Detalle del auto, rango de fechas, disponibilidad y reserva atómica con Idempotency-Key.</summary>
public partial class DetalleViewModel(ApiService api) : ObservableObject, IQueryAttributable
{
    // Una por intento; se renueva solo tras el éxito o si cambian los datos de la reserva.
    private string _idempotencyKey = Guid.NewGuid().ToString();
    private int _versionDisponibilidad;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeReservar))]
    private ServicioModel? servicio;

    public DateTime Hoy => DateTime.Today;

    [ObservableProperty] private DateTime? fechaRetiro = DateTime.Today.AddDays(1);
    [ObservableProperty] private TimeSpan? horaRetiro = new(10, 0, 0);
    [ObservableProperty] private DateTime? fechaDevolucion = DateTime.Today.AddDays(3);
    [ObservableProperty] private TimeSpan? horaDevolucion = new(10, 0, 0);

    [ObservableProperty] private string desglose = "";
    [ObservableProperty] private string disponibilidadTexto = "";
    [ObservableProperty] private Color disponibilidadColor = Colors.Gray;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeReservar))]
    private bool disponibleEnFechas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeReservar))]
    private bool fechasValidas;

    // Datos del conductor y pago simulado (campos exactos del CrearReservaDto del backend)
    [ObservableProperty] private string nombre = "";
    [ObservableProperty] private string telefono = "";
    [ObservableProperty] private string identificacion = "";
    [ObservableProperty] private string tarjetaNumero = "";
    [ObservableProperty] private string tarjetaVencimiento = "";
    [ObservableProperty] private string tarjetaCvv = "";

    [ObservableProperty] private string? error;
    [ObservableProperty] private string sesionTexto = "";

    /// <summary>Cooldown y mantenimiento salen de la API: mientras duren, "Reservar" queda deshabilitado.</summary>
    public bool PuedeReservar => Servicio is { EnMantenimiento: false, EnInspeccion: false } && FechasValidas && DisponibleEnFechas;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("servicio", out var s) && s is ServicioModel servicioRecibido)
        {
            Servicio = servicioRecibido;
            _ = RefrescarAsync();
        }
    }

    /// <summary>Llamar desde DetallePage.OnAppearing (también al volver del inicio de sesión).</summary>
    public async Task AlAparecerAsync()
    {
        ActualizarSesion();
        if (api.Sesion is null) { await api.VerificarSesionAsync(); ActualizarSesion(); }
    }

    private void ActualizarSesion()
    {
        SesionTexto = api.Sesion is { } c ? $"Reservas como {c.Email}" : "Debes iniciar sesión para reservar.";
        if (api.Sesion is { } cuenta && string.IsNullOrWhiteSpace(Nombre)) Nombre = cuenta.Nombre;
    }

    [RelayCommand]
    private async Task RefrescarAsync()
    {
        if (Servicio is null) return;
        try { Servicio = await api.GetVehiculoAsync(Servicio.Id); }
        catch (ApiException) { /* se conserva el último dato real recibido */ }
        Recalcular();
    }

    partial void OnFechaRetiroChanged(DateTime? value) => DatosCambiaron();
    partial void OnHoraRetiroChanged(TimeSpan? value) => DatosCambiaron();
    partial void OnFechaDevolucionChanged(DateTime? value) => DatosCambiaron();
    partial void OnHoraDevolucionChanged(TimeSpan? value) => DatosCambiaron();

    private void DatosCambiaron()
    {
        _idempotencyKey = Guid.NewGuid().ToString(); // otros datos = otra intención de compra
        Recalcular();
    }

    /// <summary>Días como los calcula el backend (calcularDias): diferencia de fechas de calendario.</summary>
    public static int DiasRenta(DateTime retiro, DateTime devolucion) => (devolucion.Date - retiro.Date).Days;

    private void Recalcular()
    {
        if (Servicio is null || FechaRetiro is not DateTime r || FechaDevolucion is not DateTime d) return;
        var dias = DiasRenta(r, d);
        FechasValidas = dias >= 1 && r.Date >= DateTime.Today;
        if (!FechasValidas)
        {
            Desglose = r.Date < DateTime.Today ? "La fecha de retiro no puede estar en el pasado."
                : "La devolución debe ser al menos un día después del retiro.";
            DisponibilidadTexto = "";
            return;
        }
        Desglose = Servicio.Precio is double p
            ? $"{dias} día(s) × US$ {p:0.00} = US$ {dias * p:0.00}\nEl total final lo confirma el servidor."
            : $"{dias} día(s) · Precio no disponible";
        _ = ConsultarDisponibilidadAsync(r, d);
    }

    private async Task ConsultarDisponibilidadAsync(DateTime desde, DateTime hasta)
    {
        if (Servicio is null) return;
        var version = ++_versionDisponibilidad;
        DisponibilidadTexto = "Consultando disponibilidad…";
        DisponibilidadColor = Colors.Gray;
        DisponibleEnFechas = false;
        try
        {
            var auto = await api.GetDisponibilidadAsync(Servicio.Id, desde, hasta);
            if (version != _versionDisponibilidad) return; // respuesta vieja: el usuario ya cambió las fechas
            var libre = auto is not null && JsonCampos.Booleano(auto.Campos, "disponibleEnFechas") != false;
            DisponibleEnFechas = libre;
            if (libre)
            {
                DisponibilidadTexto = "Disponible en esas fechas";
                DisponibilidadColor = Color.FromArgb("#2E7D32");
            }
            else
            {
                var desdeTexto = auto is not null && JsonCampos.Texto(auto.Campos, "disponibleDesde") is { } dd ? $" Disponible desde {dd}." : "";
                DisponibilidadTexto = $"No disponible en esas fechas.{desdeTexto}";
                DisponibilidadColor = Color.FromArgb("#C62828");
            }
        }
        catch (ApiException e)
        {
            if (version != _versionDisponibilidad) return;
            DisponibilidadTexto = $"No se pudo consultar la disponibilidad. {e.Message}";
            DisponibilidadColor = Color.FromArgb("#C62828");
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)] // el botón se deshabilita mientras se ejecuta: no hay doble toque
    private async Task ReservarAsync()
    {
        Error = null;
        if (!PuedeReservar) { Error = "Revisa las fechas y la disponibilidad del auto."; return; }
        if (api.Sesion is null && await api.VerificarSesionAsync() is null)
        {
            await Shell.Current.GoToAsync("login");
            return;
        }
        try
        {
            var reserva = await api.CrearReservaAsync(ConstruirPayload(), _idempotencyKey);
            _idempotencyKey = Guid.NewGuid().ToString();
            await Shell.Current.GoToAsync("voucher", new Dictionary<string, object> { ["reserva"] = reserva });
        }
        catch (ApiException e) when (e.Status == 401)
        {
            ActualizarSesion();
            await Shell.Current.GoToAsync("login");
        }
        catch (ApiException e)
        {
            Error = e.Status is 0 ? $"{e.Message} Reintenta: no se duplicará tu reserva." : e.Message;
        }
    }

    private JsonObject ConstruirPayload()
    {
        var payload = new JsonObject
        {
            ["vehiculoId"] = int.TryParse(Servicio!.Id, out var id) ? id : 0,
            ["fechaRecogida"] = FechaRetiro!.Value.ToString("yyyy-MM-dd"),
            ["horaRecogida"] = (HoraRetiro ?? new TimeSpan(10, 0, 0)).ToString(@"hh\:mm"),
            ["fechaDevolucion"] = FechaDevolucion!.Value.ToString("yyyy-MM-dd"),
            ["horaDevolucion"] = (HoraDevolucion ?? new TimeSpan(10, 0, 0)).ToString(@"hh\:mm"),
            ["nombreCliente"] = Nombre.Trim(),
            ["email"] = api.Sesion!.Email,
            ["telefono"] = Telefono.Trim(),
            ["pago"] = new JsonObject
            {
                ["numero"] = TarjetaNumero.Trim(),
                ["vencimiento"] = TarjetaVencimiento.Trim(),
                ["cvv"] = TarjetaCvv.Trim(),
            },
        };
        if (!string.IsNullOrWhiteSpace(Identificacion)) payload["identificacion"] = Identificacion.Trim();
        return payload;
    }

    [RelayCommand]
    private Task IrAMisReservasAsync() => Shell.Current.GoToAsync("misreservas");
}
