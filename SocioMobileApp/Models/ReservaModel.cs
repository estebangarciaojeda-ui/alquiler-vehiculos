using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SocioMobileApp.Models;

/// <summary>Reserva de AutoSpot (GET /api/v1/reservas). Estado observable para refrescar la tarjeta al cancelar.</summary>
public partial class ReservaModel : ObservableObject
{
    public Dictionary<string, JsonElement> Campos { get; }

    public ReservaModel(JsonElement el)
    {
        Campos = JsonCampos.Diccionario(el);
        estado = JsonCampos.Texto(Campos, "estado", "status") ?? "DESCONOCIDO";
    }

    public string Id => JsonCampos.Texto(Campos, "id", "reserva_id", "order_id") ?? "";

    /// <summary>Código real que devuelve el backend (AS-XXXXXX). Es el contenido del QR.</summary>
    public string Codigo => JsonCampos.Texto(Campos, "codigo", "code", "pnr", "order_id") ?? Id;

    public string Vehiculo
    {
        get
        {
            if (Campos.TryGetValue("vehiculo", out var v) && v.ValueKind == JsonValueKind.Object)
            {
                var s = ServicioModel.Desde(v);
                return s.Titulo;
            }
            return "Vehículo";
        }
    }

    public string FechaRecogida => JsonCampos.Texto(Campos, "fechaRecogida") ?? "";
    public string HoraRecogida => JsonCampos.Texto(Campos, "horaRecogida") ?? "10:00";
    public string FechaDevolucion => JsonCampos.Texto(Campos, "fechaDevolucion") ?? "";
    public string HoraDevolucion => JsonCampos.Texto(Campos, "horaDevolucion") ?? "10:00";

    public string Periodo => $"{FechaRecogida} {HoraRecogida} → {FechaDevolucion} {HoraDevolucion}";

    public string Recogida => JsonCampos.TextoAnidado(Campos, "sucursalRecogida", "nombre") is { } n
        ? $"Recogida: {n}, {JsonCampos.TextoAnidado(Campos, "sucursalRecogida", "ciudad")}" : "";

    public string TotalTexto => JsonCampos.Numero(Campos, "total") is double t ? $"US$ {t:0.00}" : "Total no disponible";

    public bool Entregada => JsonCampos.Texto(Campos, "entregadaEn") is not null;

    /// <summary>Fecha y hora del retiro en la zona de Ecuador (UTC-5), como la calcula el backend.</summary>
    public DateTimeOffset? FechaServicio =>
        DateTimeOffset.TryParse($"{FechaRecogida}T{HoraRecogida}:00-05:00", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeCancelar))]
    [NotifyPropertyChangedFor(nameof(EstadoTexto))]
    [NotifyPropertyChangedFor(nameof(EstadoColor))]
    [NotifyPropertyChangedFor(nameof(AvisoCancelacion))]
    private string estado;

    /// <summary>El backend decide; la app solo refleja la regla de 24 h para no ofrecer un botón que fallará.</summary>
    public bool PuedeCancelar => Estado == "CONFIRMADA" && !Entregada &&
                                 FechaServicio is { } f && (f - DateTimeOffset.Now).TotalHours >= 24;

    public string AvisoCancelacion =>
        PuedeCancelar || Estado is "CANCELADA" or "COMPLETADA" || Entregada ? ""
            : "Cancelación no disponible: faltan menos de 24 h para el retiro.";

    public string EstadoTexto => Estado switch
    {
        "CANCELADA" => "Cancelada",
        "COMPLETADA" => "Completada",
        "CONFIRMADA" when Entregada => "Vehículo entregado",
        "CONFIRMADA" => "Confirmada",
        _ => Estado,
    };

    public Color EstadoColor => Estado switch
    {
        "CANCELADA" => Color.FromArgb("#C62828"),
        "COMPLETADA" => Color.FromArgb("#546E7A"),
        _ when Entregada => Color.FromArgb("#1565C0"),
        _ => Color.FromArgb("#2E7D32"),
    };
}
