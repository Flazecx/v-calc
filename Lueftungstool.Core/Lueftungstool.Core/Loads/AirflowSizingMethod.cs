using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lueftungstool.Core.Loads;

/// <summary>Wie der Aussenluft-Volumenstrom eines Raums bemessen wird.</summary>
public enum AirflowSizingMethod
{
    /// <summary>Luftmengen je Person und je Fläche stehen direkt am Raum.</summary>
    Manuell,

    /// <summary>Luftmengen aus den Raten der gewählten Raumluft-Stufe (eigene Vorgaben des Anwenders).</summary>
    Stufe
}

/// <summary>
/// Liest und schreibt die Bemessungsmethode in Projektdateien. Die Methode «nach Stufe» steht
/// dort seit jeher unter dem Schlüssel <c>ida</c>; der Schlüssel bleibt, damit bestehende
/// Projektdateien und ältere Programmversionen sie weiterhin lesen.
/// </summary>
public sealed class AirflowSizingMethodJsonConverter : JsonConverter<AirflowSizingMethod>
{
    private const string StufeKey = "ida";
    private const string ManuellKey = "manuell";

    public override AirflowSizingMethod Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
            return reader.TryGetInt32(out var n) && n == (int)AirflowSizingMethod.Stufe
                ? AirflowSizingMethod.Stufe
                : AirflowSizingMethod.Manuell;

        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        return string.Equals(text, StufeKey, StringComparison.OrdinalIgnoreCase)
            || string.Equals(text, nameof(AirflowSizingMethod.Stufe), StringComparison.OrdinalIgnoreCase)
            ? AirflowSizingMethod.Stufe
            : AirflowSizingMethod.Manuell;
    }

    public override void Write(Utf8JsonWriter writer, AirflowSizingMethod value, JsonSerializerOptions options)
        => writer.WriteStringValue(value == AirflowSizingMethod.Stufe ? StufeKey : ManuellKey);
}
