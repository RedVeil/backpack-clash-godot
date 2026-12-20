using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BackpackClash.Simulation.Snapshot;

/// <summary>Deterministic JSON encoding; port of <c>src/snapshot/canonical.ts</c>.</summary>
public static class CanonicalJson
{
    private const int MaxDepth = 40;
    private const long MaxSafeInteger = 9_007_199_254_740_991L;
    /// <summary>|value| in [<see cref="MinDecimalMagnitude"/>, <see cref="MaxDecimalMagnitude"/>) uses decimal notation in JSON.stringify.</summary>
    private const double MinDecimalMagnitude = 1e-6;
    private const double MaxDecimalMagnitude = 1e21;

    public static string Encode(JsonElement value) => EncodeValue(value, 0);

    public static string Encode(object? value)
    {
        var json = JsonSerializer.SerializeToElement(value);
        return Encode(json);
    }

    public static bool CanonicalEqual(JsonElement left, JsonElement right) =>
        Encode(left) == Encode(right);

    private static string EncodeValue(JsonElement value, int depth)
    {
        if (depth > MaxDepth)
            throw new SnapshotValidationException("Snapshot JSON is nested too deeply.");

        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
                return "null";
            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";
            case JsonValueKind.String:
                return EncodeString(value.GetString()!);
            case JsonValueKind.Number:
                return EncodeNumber(value);
            case JsonValueKind.Array:
            {
                var list = value.EnumerateArray().ToList();
                for (var i = 0; i < list.Count; i++)
                {
                    if (list[i].ValueKind == JsonValueKind.Undefined)
                        throw new SnapshotValidationException("Snapshot JSON cannot contain a sparse array.");
                }

                return "[" + string.Join(",", list.Select(e => EncodeValue(e, depth + 1))) + "]";
            }
            case JsonValueKind.Object:
            {
                var props = value.EnumerateObject()
                    .OrderBy(p => p.Name, StringComparer.Ordinal)
                    .ToList();
                var body = string.Join(",", props.Select(p =>
                    $"{EncodeString(p.Name)}:{EncodeValue(p.Value, depth + 1)}"));
                return "{" + body + "}";
            }
            default:
                throw new SnapshotValidationException("Snapshot JSON cannot contain this value.");
        }
    }

    /// <summary>Matches <c>JSON.stringify</c> for strings (same escapes as TypeScript canonical JSON).</summary>
    private static string EncodeString(string value)
    {
        var sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\b':
                    sb.Append("\\b");
                    break;
                case '\f':
                    sb.Append("\\f");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                default:
                    if (char.IsSurrogate(ch) || ch >= 0x20)
                        sb.Append(ch);
                    else
                    {
                        sb.Append("\\u");
                        sb.Append(((uint)ch).ToString("x4", CultureInfo.InvariantCulture));
                    }

                    break;
            }
        }

        sb.Append('"');
        return sb.ToString();
    }

    /// <summary>Matches <c>JSON.stringify(value === 0 ? 0 : value)</c> for finite values.</summary>
    private static string EncodeNumber(JsonElement value)
    {
        if (!value.TryGetDouble(out var num) || double.IsNaN(num) || double.IsInfinity(num))
            throw new SnapshotValidationException("Snapshot JSON cannot contain NaN or Infinity.");

        if (num == 0)
            return "0";

        if (value.TryGetInt64(out var asInt) && IsSafeInteger(asInt) && asInt == num)
            return asInt.ToString(CultureInfo.InvariantCulture);

        if (IsSafeIntegerRange(num) && num == Math.Truncate(num))
        {
            var truncated = (long)num;
            if (truncated == num)
                return truncated.ToString(CultureInfo.InvariantCulture);
        }

        return FormatDoubleLikeJavaScript(num);
    }

    private static bool IsSafeInteger(long value) =>
        value is >= -MaxSafeInteger and <= MaxSafeInteger;

    private static bool IsSafeIntegerRange(double value) =>
        value >= -MaxSafeInteger && value <= MaxSafeInteger;

    /// <summary>Decimal or scientific form aligned with V8 <c>JSON.stringify</c> magnitude thresholds.</summary>
    private static string FormatDoubleLikeJavaScript(double value)
    {
        var abs = Math.Abs(value);
        if (abs >= MinDecimalMagnitude && abs < MaxDecimalMagnitude)
            return FormatDecimalNotation(value);

        return FormatScientificNotation(value);
    }

    private static string FormatScientificNotation(double value)
    {
        var formatted = value.ToString("R", CultureInfo.InvariantCulture);
        if (formatted.Contains('E', StringComparison.OrdinalIgnoreCase))
            return NormalizeScientific(formatted.Replace('e', 'E'));

        formatted = value.ToString("G17", CultureInfo.InvariantCulture);
        if (!formatted.Contains('E', StringComparison.OrdinalIgnoreCase))
            return formatted;

        return NormalizeScientific(formatted.Replace('e', 'E'));
    }

    private static string FormatDecimalNotation(double value)
    {
        var shortest = ShortestRoundTripText(value);
        if (!shortest.Contains('E', StringComparison.OrdinalIgnoreCase))
            return shortest;

        return ExpandScientificToDecimal(shortest);
    }

    private static string ShortestRoundTripText(double value)
    {
        var round = value.ToString("R", CultureInfo.InvariantCulture);
        if (RoundTrips(round, value))
            return round;

        var general = value.ToString("G17", CultureInfo.InvariantCulture);
        if (RoundTrips(general, value))
            return general;

        return round;
    }

    private static bool RoundTrips(string text, double value)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            return false;

        return BitConverter.DoubleToInt64Bits(parsed) == BitConverter.DoubleToInt64Bits(value);
    }

    /// <summary>Expands a round-tripping scientific literal into decimal notation (JSON.stringify decimal range).</summary>
    private static string ExpandScientificToDecimal(string scientific)
    {
        var notation = scientific.Replace('e', 'E');
        var exponentIndex = notation.IndexOf('E', StringComparison.Ordinal);
        if (exponentIndex < 0)
            return scientific;

        var mantissa = notation[..exponentIndex];
        var exponent = int.Parse(notation[(exponentIndex + 1)..], CultureInfo.InvariantCulture);

        var negative = mantissa.StartsWith("-", StringComparison.Ordinal);
        if (negative)
            mantissa = mantissa[1..];

        var dotIndex = mantissa.IndexOf('.', StringComparison.Ordinal);
        var digits = dotIndex < 0 ? mantissa : string.Concat(mantissa.AsSpan(0, dotIndex), mantissa.AsSpan(dotIndex + 1));
        var fractionDigits = dotIndex < 0 ? 0 : mantissa.Length - dotIndex - 1;

        digits = digits.TrimStart('0');
        if (digits.Length == 0)
            digits = "0";

        var shift = exponent - fractionDigits;
        var sign = negative ? "-" : string.Empty;

        if (shift >= 0)
            return sign + digits + new string('0', shift);

        var leadingFractionalZeros = -shift - digits.Length;
        if (leadingFractionalZeros > 0)
            return sign + "0." + new string('0', leadingFractionalZeros) + digits;

        var pointIndex = digits.Length + shift;
        return sign + digits[..pointIndex] + "." + digits[pointIndex..];
    }

    private static string NormalizeScientific(string text)
    {
        var eIndex = text.IndexOf('E', StringComparison.Ordinal);
        if (eIndex < 0)
            return text;

        var mantissa = text[..eIndex];
        var exponent = text[(eIndex + 1)..];
        if (exponent.StartsWith('+'))
            return $"{mantissa}e+{exponent[1..]}";
        if (exponent.StartsWith('-'))
        {
            var digits = exponent[1..].TrimStart('0');
            if (digits.Length == 0)
                digits = "0";
            return $"{mantissa}e-{digits}";
        }

        var normalized = exponent.TrimStart('0');
        if (normalized.Length == 0)
            normalized = "0";
        return $"{mantissa}e{normalized}";
    }
}

public sealed class SnapshotValidationException : Exception
{
    public SnapshotValidationException(string message) : base(message) { }
}