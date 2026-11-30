using System.Globalization;
using System.Text.Json;

namespace SocioMobileApp.Models;

/// <summary>Helpers tolerantes sobre JsonElement: nunca lanzan por nombres o tipos distintos.</summary>
public static class JsonCampos
{
    /// <summary>Copia los campos de un objeto JSON a un diccionario (sin reflexión, seguro con el recorte de Release).</summary>
    public static Dictionary<string, JsonElement> Diccionario(JsonElement objeto)
    {
        var d = new Dictionary<string, JsonElement>();
        if (objeto.ValueKind != JsonValueKind.Object) return d;
        foreach (var p in objeto.EnumerateObject()) d[p.Name] = p.Value.Clone();
        return d;
    }

    /// <summary>Primer valor no vacío entre <paramref name="claves"/>, como texto (acepta números).</summary>
    public static string? Texto(IReadOnlyDictionary<string, JsonElement> campos, params string[] claves)
    {
        foreach (var k in claves)
        {
            if (!campos.TryGetValue(k, out var el)) continue;
            var s = el.ValueKind switch
            {
                JsonValueKind.String => el.GetString(),
                JsonValueKind.Number => el.GetRawText(),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(s)) return s.Trim();
        }
        return null;
    }

    /// <summary>Texto de un objeto anidado, p. ej. sucursal.ciudad.</summary>
    public static string? TextoAnidado(IReadOnlyDictionary<string, JsonElement> campos, string objeto, params string[] claves)
    {
        if (!campos.TryGetValue(objeto, out var el) || el.ValueKind != JsonValueKind.Object) return null;
        return Texto(Diccionario(el), claves);
    }

    public static bool? Booleano(IReadOnlyDictionary<string, JsonElement> campos, params string[] claves)
    {
        foreach (var k in claves)
        {
            if (!campos.TryGetValue(k, out var el)) continue;
            if (el.ValueKind == JsonValueKind.True) return true;
            if (el.ValueKind == JsonValueKind.False) return false;
        }
        return null;
    }

    /// <summary>Número desde 45, "45.00", "$1,250.50" u objeto {total|amount|adult|value}. null si no se puede.</summary>
    public static double? Numero(JsonElement el)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Number:
                return el.TryGetDouble(out var n) ? n : null;
            case JsonValueKind.String:
                var limpio = new string((el.GetString() ?? "").Where(c => char.IsDigit(c) || c is '.' or '-').ToArray());
                return double.TryParse(limpio, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? s : null;
            case JsonValueKind.Object:
                foreach (var k in new[] { "total", "amount", "adult", "value", "precio", "price" })
                    if (el.TryGetProperty(k, out var sub) && Numero(sub) is double v) return v;
                return null;
            default:
                return null;
        }
    }

    public static double? Numero(IReadOnlyDictionary<string, JsonElement> campos, params string[] claves)
    {
        foreach (var k in claves)
            if (campos.TryGetValue(k, out var el) && Numero(el) is double v) return v;
        return null;
    }

    /// <summary>Elementos de una respuesta `[...]`, `{data:[...]}`, `{items:[...]}` o `{results:[...]}`.</summary>
    public static IEnumerable<JsonElement> Lista(JsonElement raiz)
    {
        var lista = raiz;
        if (raiz.ValueKind == JsonValueKind.Object)
        {
            foreach (var k in new[] { "data", "items", "results", "content" })
                if (raiz.TryGetProperty(k, out var sub) && sub.ValueKind == JsonValueKind.Array) { lista = sub; break; }
        }
        if (lista.ValueKind != JsonValueKind.Array) yield break;
        foreach (var item in lista.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Object) yield return item;
    }
}
