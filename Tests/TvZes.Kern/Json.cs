// Kurzschreibweisen für die JSON-Antworten von Tempus (System.Text.Json.Nodes).
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TvZes;

public static class Json
{
    public static readonly JsonSerializerOptions Optionen = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    /// <summary>Anonymes Objekt als JsonObject, z. B. O(new { day = d, from = "08:00" }).</summary>
    public static JsonObject O(object werte) => (JsonObject)JsonSerializer.SerializeToNode(werte)!;

    /// <summary>Kopie von basis, ergänzt bzw. überschrieben mit den Feldern aus aenderung.</summary>
    public static JsonObject Mit(this JsonObject basis, object aenderung)
    {
        var neu = (JsonObject)basis.DeepClone();
        var a = aenderung as JsonObject ?? O(aenderung);
        foreach (var (k, v) in a) neu[k] = v?.DeepClone();
        return neu;
    }

    public static int I(this JsonNode? n, string feld) => n?[feld] is JsonValue v ? (int)v.GetValue<double>() : throw new KeyNotFoundException($"Zahl «{feld}» fehlt in {n?.ToJsonString()}");
    public static int? IOpt(this JsonNode? n, string feld) => n?[feld] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? (int)v.GetValue<double>() : null;
    public static decimal D(this JsonNode? n, string feld) => n?[feld] is JsonValue v ? v.GetValue<decimal>() : throw new KeyNotFoundException($"Betrag «{feld}» fehlt in {n?.ToJsonString()}");
    public static string S(this JsonNode? n, string feld) => n?[feld] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : "";
    public static bool B(this JsonNode? n, string feld) => n?[feld] is JsonValue v && v.GetValueKind() == JsonValueKind.True;
    public static List<JsonNode> L(this JsonNode? n, string feld) => n?[feld] is JsonArray a ? a.Where(x => x is not null).Select(x => x!).ToList() : [];
    public static List<JsonNode> Liste(this JsonNode? n) => n is JsonArray a ? a.Where(x => x is not null).Select(x => x!).ToList() : [];

    public static bool Gleich(JsonNode? a, JsonNode? b) => JsonNode.DeepEquals(a, b);
    public static string Text(JsonNode? n) => n?.ToJsonString(Optionen) ?? "null";
    public static string Kompakt(JsonNode? n) => n?.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) ?? "null";
}
