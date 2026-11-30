using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SocioMobileApp.Models;

/// <summary>Un auto del catálogo de AutoSpot (GET /api/v1/vehiculos). Todos los campos se guardan como JsonElement.</summary>
public class ServicioModel
{
    /// <summary>TODOS los campos del socio, sin importar nombre ni tipo. Nunca lanza JsonException.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement> Campos { get; set; } = new();

    public static ServicioModel Desde(JsonElement el) => new() { Campos = JsonCampos.Diccionario(el) };

    // 1. Identificador tolerante (numérico o texto). "" si no viene: nunca un Guid aleatorio.
    public string Id => JsonCampos.Texto(Campos, "id", "_id", "auto_id", "vehicle_id", "vehiculo_id",
        "alojamiento_id", "atraccion_id", "offer_id", "offerId", "vuelo_id") ?? "";

    public string Titulo
    {
        get
        {
            var marcaModelo = string.Join(" ", new[] { JsonCampos.Texto(Campos, "marca", "brand"), JsonCampos.Texto(Campos, "modelo", "model") }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            return !string.IsNullOrWhiteSpace(marcaModelo) ? marcaModelo
                : JsonCampos.Texto(Campos, "nombre", "name", "titulo", "title", "vehiculo") ?? "Servicio sin nombre";
        }
    }

    public string? Ciudad => JsonCampos.TextoAnidado(Campos, "sucursal", "ciudad", "city")
        ?? JsonCampos.Texto(Campos, "ciudad", "city", "destino");

    public string? Sucursal => JsonCampos.TextoAnidado(Campos, "sucursal", "nombre", "name");

    public string Ubicacion => string.Join(", ", new[] { Sucursal, Ciudad }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct());

    public string Caracteristicas
    {
        get
        {
            var partes = new List<string>();
            if (JsonCampos.Texto(Campos, "categoria") is { } c) partes.Add(c);
            if (JsonCampos.Texto(Campos, "transmision") is { } t) partes.Add(t);
            if (JsonCampos.Numero(Campos, "pasajeros") is double p) partes.Add($"{p:0} pasajeros");
            if (JsonCampos.Numero(Campos, "maletas") is double m) partes.Add($"{m:0} maletas");
            if (JsonCampos.Texto(Campos, "combustible") is { } f) partes.Add(f);
            if (JsonCampos.Booleano(Campos, "aireAcondicionado") == true) partes.Add("A/C");
            return string.Join(" · ", partes);
        }
    }

    // 2. Precio tolerante. null = "Precio no disponible" (no se inventa).
    public double? Precio
    {
        get
        {
            var p = JsonCampos.Numero(Campos, "precioPorDia", "precio", "price", "precio_diario", "precio_por_noche",
                "precio_por_dia", "tarifa", "precio_base");
            return p is > 0 ? p : null;
        }
    }

    public string PrecioTexto => Precio is double p ? $"US$ {p:0.00} / día" : "Precio no disponible";

    // 3. Aforo/stock. null = el socio no lo informa.
    public int? CuposDisponibles => JsonCampos.Numero(Campos, "cupos_disponibles", "cupos", "stock", "available_spots")
        is double c ? (int)Math.Round(c) : null;

    // 4. Foto: lista de textos, lista de objetos {url} o campo directo. null = marcador de posición.
    public string? FotoPrincipal
    {
        get
        {
            foreach (var k in new[] { "photos", "fotos", "imagenes" })
            {
                if (!Campos.TryGetValue(k, out var el) || el.ValueKind != JsonValueKind.Array || el.GetArrayLength() == 0) continue;
                var primera = el[0];
                var url = primera.ValueKind switch
                {
                    JsonValueKind.String => primera.GetString(),
                    JsonValueKind.Object when primera.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String => u.GetString(),
                    _ => null,
                };
                if (url?.StartsWith("http") == true) return url;
            }
            var directa = JsonCampos.Texto(Campos, "foto_url", "fotoUrl", "imagen_url", "image_url", "imagen", "image");
            return directa?.StartsWith("http") == true ? directa : null;
        }
    }

    /// <summary>Lo que muestra la vista: la foto real o el ícono de marcador de posición.</summary>
    public string ImagenMostrar => FotoPrincipal ?? "auto_placeholder.png";

    // 5. Proveedor: objeto {nombre|name} o texto plano
    public string? Proveedor
    {
        get
        {
            if (Campos.TryGetValue("proveedor", out var p) && p.ValueKind == JsonValueKind.Object)
                return JsonCampos.Texto(JsonCampos.Diccionario(p), "nombre", "name");
            return JsonCampos.Texto(Campos, "proveedor", "proveedor_nombre", "company");
        }
    }

    // 6. Estado operativo y cooldown de 2 h que expone la API (estadoOperativo + disponibleDesde).
    public string? EstadoOperativo => JsonCampos.Texto(Campos, "estadoOperativo", "estado");

    public DateTimeOffset? FinCooldown =>
        JsonCampos.Texto(Campos, "disponibleDesde") is { } s &&
        DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : null;

    public bool EnMantenimiento => EstadoOperativo == "EN_MANTENIMIENTO";

    /// <summary>En limpieza/inspección: solo si la API lo informa y la hora de fin aún no pasó.</summary>
    public bool EnInspeccion => EstadoOperativo == "EN_LIMPIEZA" && (FinCooldown is null || FinCooldown > DateTimeOffset.Now);

    public string EstadoTexto
    {
        get
        {
            if (EnMantenimiento) return "En mantenimiento";
            if (EnInspeccion)
                return FinCooldown is { } fin
                    ? $"En inspección técnica — disponible a las {HoraEcuador(fin):HH:mm}"
                    : "En inspección técnica";
            return "Disponible";
        }
    }

    public Color EstadoColor => EnMantenimiento ? Color.FromArgb("#C62828") : EnInspeccion ? Color.FromArgb("#B26A00") : Color.FromArgb("#2E7D32");

    /// <summary>Hora local de Ecuador (UTC-5, sin horario de verano), la misma que usa el backend.</summary>
    public static DateTimeOffset HoraEcuador(DateTimeOffset d) => d.ToOffset(TimeSpan.FromHours(-5));
}
