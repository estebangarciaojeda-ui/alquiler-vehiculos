using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SocioMobileApp.Models;

namespace SocioMobileApp.Services;

public class ApiException(int status, string mensaje) : Exception(mensaje)
{
    public int Status { get; } = status;
}

/// <summary>Cuenta de cliente con sesión iniciada (respuesta de /cuentas/login, /cuentas/registro y /cuentas/yo).</summary>
public record Cuenta(string Id, string Email, string Nombre);

/// <summary>
/// Cliente HTTP de la API de AutoSpot ya desplegada. Solo consume rutas existentes (ver README de esta carpeta).
/// La sesión del cliente es la cookie firmada "cliente_session" que crea el backend; se guarda en el CookieContainer.
/// </summary>
public class ApiService
{
    // URL HTTPS vigente de la API desplegada, terminada en "/"
    public const string BaseUrl = "https://alquiler-vehiculos-ijx3.onrender.com/api/v1/";

    // El plan gratuito del servidor se duerme: la primera lectura puede tardar ~50 s en despertar.
    private static readonly TimeSpan TimeoutLectura = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan TimeoutReserva = TimeSpan.FromSeconds(45); // reservas y cancelaciones

    private readonly HttpClient _http = new(new HttpClientHandler { UseCookies = true, CookieContainer = new CookieContainer() })
    {
        BaseAddress = new Uri(BaseUrl),
        Timeout = Timeout.InfiniteTimeSpan,
    };

    public Cuenta? Sesion { get; private set; }

    private async Task<JsonElement> EnviarAsync(HttpMethod metodo, string ruta, JsonNode? cuerpo, string? idempotencyKey, TimeSpan timeout)
    {
        // Cabeceras por petición: nunca se toca DefaultRequestHeaders (lo comparten el sondeo y las reservas).
        using var req = new HttpRequestMessage(metodo, ruta);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString());
        if (idempotencyKey is not null) req.Headers.Add("Idempotency-Key", idempotencyKey);
        if (cuerpo is not null)
            req.Content = new StringContent(cuerpo.ToJsonString(), Encoding.UTF8, "application/json");

        using var cts = new CancellationTokenSource(timeout);
        HttpResponseMessage res;
        try
        {
            res = await _http.SendAsync(req, cts.Token);
        }
        catch (OperationCanceledException)
        {
            throw new ApiException(0, "El servidor tardó demasiado en responder.");
        }
        catch (HttpRequestException)
        {
            throw new ApiException(0, "No se pudo conectar con el servidor. Revisa tu conexión.");
        }

        using (res)
        {
            var texto = await res.Content.ReadAsStringAsync();
            JsonElement json = default;
            try { if (!string.IsNullOrWhiteSpace(texto)) json = JsonDocument.Parse(texto).RootElement.Clone(); } catch (JsonException) { }

            if (res.IsSuccessStatusCode) return json;

            if (res.StatusCode == HttpStatusCode.Unauthorized) Sesion = null;

            // ProblemDetails RFC 7807 ({ title, detail }) o el formato de NestJS ({ message } texto o lista).
            var mensaje = $"Error del servidor (HTTP {(int)res.StatusCode}).";
            if (json.ValueKind == JsonValueKind.Object)
            {
                foreach (var k in new[] { "detail", "message", "title" })
                {
                    if (!json.TryGetProperty(k, out var m)) continue;
                    if (m.ValueKind == JsonValueKind.String) { mensaje = m.GetString()!; break; }
                    if (m.ValueKind == JsonValueKind.Array && m.GetArrayLength() > 0)
                    {
                        mensaje = string.Join("\n", m.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()));
                        break;
                    }
                }
            }
            throw new ApiException((int)res.StatusCode, mensaje);
        }
    }

    // ---------- Catálogo y disponibilidad: GET /api/v1/vehiculos ----------

    /// <summary>Catálogo. Lanza ApiException: la VISTA decide qué mostrar. Un ítem malformado se omite.</summary>
    public async Task<List<ServicioModel>> GetCatalogoAsync()
    {
        var raiz = await EnviarAsync(HttpMethod.Get, "vehiculos", null, null, TimeoutLectura);
        return ALista(raiz);
    }

    /// <summary>Detalle actualizado de un auto: GET /api/v1/vehiculos/{id}.</summary>
    public async Task<ServicioModel> GetVehiculoAsync(string id)
    {
        var raiz = await EnviarAsync(HttpMethod.Get, $"vehiculos/{Uri.EscapeDataString(id)}", null, null, TimeoutLectura);
        return ServicioModel.Desde(raiz);
    }

    /// <summary>
    /// Disponibilidad de un auto en unas fechas: GET /api/v1/vehiculos?desde&amp;hasta&amp;incluirNoDisponibles=true.
    /// Devuelve el auto con disponibleEnFechas, disponibleDesde y alternativas, o null si la API no lo incluye.
    /// </summary>
    public async Task<ServicioModel?> GetDisponibilidadAsync(string id, DateTime desde, DateTime hasta)
    {
        var ruta = $"vehiculos?desde={desde:yyyy-MM-dd}&hasta={hasta:yyyy-MM-dd}&incluirNoDisponibles=true";
        var raiz = await EnviarAsync(HttpMethod.Get, ruta, null, null, TimeoutLectura);
        return ALista(raiz).FirstOrDefault(s => s.Id == id);
    }

    private static List<ServicioModel> ALista(JsonElement raiz)
    {
        var items = new List<ServicioModel>();
        foreach (var el in JsonCampos.Lista(raiz))
        {
            try { items.Add(ServicioModel.Desde(el)); }
            catch (Exception) { /* ítem malformado: se omite, nunca se inventa */ }
        }
        return items;
    }

    // ---------- Sesión del cliente: /api/v1/cuentas ----------

    public async Task<Cuenta> LoginAsync(string email, string contrasena)
    {
        var r = await EnviarAsync(HttpMethod.Post, "cuentas/login", new JsonObject { ["email"] = email, ["contrasena"] = contrasena }, null, TimeoutLectura);
        return Sesion = ACuenta(r);
    }

    public async Task<Cuenta> RegistroAsync(string nombre, string email, string contrasena)
    {
        var cuerpo = new JsonObject { ["nombre"] = nombre, ["email"] = email, ["contrasena"] = contrasena };
        var r = await EnviarAsync(HttpMethod.Post, "cuentas/registro", cuerpo, null, TimeoutLectura);
        return Sesion = ACuenta(r);
    }

    /// <summary>Confirma la sesión con GET /api/v1/cuentas/yo. null si no hay sesión válida.</summary>
    public async Task<Cuenta?> VerificarSesionAsync()
    {
        try { return Sesion = ACuenta(await EnviarAsync(HttpMethod.Get, "cuentas/yo", null, null, TimeoutLectura)); }
        catch (ApiException e) when (e.Status == 401) { return Sesion = null; }
    }

    public async Task LogoutAsync()
    {
        try { await EnviarAsync(HttpMethod.Post, "cuentas/logout", null, null, TimeoutLectura); }
        finally { Sesion = null; }
    }

    private static Cuenta ACuenta(JsonElement r)
    {
        var c = JsonCampos.Diccionario(r);
        return new Cuenta(JsonCampos.Texto(c, "id") ?? "", JsonCampos.Texto(c, "email") ?? "", JsonCampos.Texto(c, "nombre") ?? "");
    }

    // ---------- Reservas: /api/v1/reservas ----------

    /// <summary>Reserva atómica (POST /api/v1/reservas, requiere sesión) con la clave de idempotencia del intento actual.</summary>
    public Task<JsonElement> CrearReservaAsync(JsonObject payload, string idempotencyKey) =>
        EnviarAsync(HttpMethod.Post, "reservas", payload, idempotencyKey, TimeoutReserva);

    /// <summary>Reservas del correo de la cuenta con sesión: GET /api/v1/reservas?email=.</summary>
    public async Task<List<ReservaModel>> GetMisReservasAsync(string email)
    {
        var raiz = await EnviarAsync(HttpMethod.Get, $"reservas?email={Uri.EscapeDataString(email)}", null, null, TimeoutLectura);
        var lista = new List<ReservaModel>();
        foreach (var el in JsonCampos.Lista(raiz))
        {
            try { lista.Add(new ReservaModel(el)); }
            catch (Exception) { }
        }
        return lista;
    }

    /// <summary>Cancelación: PATCH /api/v1/reservas/{id}/cancelar (el backend aplica la regla de 24 h).</summary>
    public Task<JsonElement> CancelarReservaAsync(string reservaId, string idempotencyKey) =>
        EnviarAsync(HttpMethod.Patch, $"reservas/{Uri.EscapeDataString(reservaId)}/cancelar", null, idempotencyKey, TimeoutReserva);
}
