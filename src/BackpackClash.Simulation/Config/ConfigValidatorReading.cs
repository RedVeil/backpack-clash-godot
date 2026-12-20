using System.Text.Json;
using System.Text.RegularExpressions;
using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Config;

internal static class ConfigValidatorReading
{
    public static readonly Regex Identifier = new("^[A-Za-z][A-Za-z0-9]{0,63}$", RegexOptions.CultureInvariant);

    internal enum MaybeStatus { Absent, Invalid, Ok }

    internal readonly record struct Maybe<T>(MaybeStatus Status, T? Value)
    {
        public static Maybe<T> Absent { get; } = new(MaybeStatus.Absent, default);
        public static Maybe<T> Invalid() => new(MaybeStatus.Invalid, default);
        public static Maybe<T> Ok(T value) => new(MaybeStatus.Ok, value);
    }

    public static void RejectUnknown(JsonElement record, IReadOnlyList<string> allowed, List<ConfigIssue> issues, string parent = "")
    {
        foreach (var prop in record.EnumerateObject())
        {
            if (allowed.Contains(prop.Name)) continue;
            var path = string.IsNullOrEmpty(parent) ? prop.Name : $"{parent}.{prop.Name}";
            issues.Add(new ConfigIssue("unknown-field", path, $"{path} is not part of the configuration schema."));
        }
    }

    public static JsonElement? RequireObject(JsonElement parent, string key, List<ConfigIssue> issues, string parentPath = "")
    {
        var path = string.IsNullOrEmpty(parentPath) ? key : $"{parentPath}.{key}";
        if (!parent.TryGetProperty(key, out var value))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return null;
        }
        if (value.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", path, $"{path} must be an object."));
            return null;
        }
        return value;
    }

    public static JsonElement? Object(JsonElement value, IReadOnlyList<string> keys, string path, List<ConfigIssue> issues)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", path, $"{path} must be an object."));
            return null;
        }
        foreach (var prop in value.EnumerateObject())
        {
            if (!keys.Contains(prop.Name))
                issues.Add(new ConfigIssue("unknown-field", $"{path}.{prop.Name}", $"{prop.Name} is not a supported field."));
        }
        return value;
    }

    public static int? Integer(JsonElement value, int min, int max, string path, List<ConfigIssue> issues)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n >= min && n <= max) return n;
        issues.Add(new ConfigIssue("range", path, $"{path} must be an integer from {min} to {max}."));
        return null;
    }

    public static double? RequireNumber(JsonElement parent, string key, List<ConfigIssue> issues, NumRule rule, string parentPath = "")
    {
        var path = string.IsNullOrEmpty(parentPath) ? key : $"{parentPath}.{key}";
        if (!parent.TryGetProperty(key, out var el))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return null;
        }
        return ReadNumber(el, path, issues, rule);
    }

    public static double? ReadNumber(JsonElement value, string path, List<ConfigIssue> issues, NumRule rule)
    {
        if (value.ValueKind != JsonValueKind.Number)
        {
            issues.Add(new ConfigIssue("type", path, $"{path} must be a number."));
            return null;
        }
        if (!value.TryGetDouble(out var n) || double.IsNaN(n) || double.IsInfinity(n))
        {
            issues.Add(new ConfigIssue("finite", path, $"{path} must be a finite number."));
            return null;
        }
        var ok = true;
        if (rule.Integer)
        {
            if (!value.TryGetInt64(out var i) || i < int.MinValue || i > int.MaxValue || n != i)
            {
                issues.Add(new ConfigIssue("integer", path, $"{path} must be an integer."));
                ok = false;
            }
        }
        if (rule.Min is not null)
        {
            var tooLow = rule.ExclusiveMin ? n <= rule.Min : n < rule.Min;
            if (tooLow) { issues.Add(new ConfigIssue("range", path, RangeMessage(path, rule))); ok = false; }
        }
        if (rule.Max is not null && n > rule.Max)
        {
            issues.Add(new ConfigIssue("range", path, RangeMessage(path, rule)));
            ok = false;
        }
        return ok ? n : null;
    }

    public static void RequireBoolean(JsonElement parent, string key, List<ConfigIssue> issues, string parentPath)
    {
        var path = $"{parentPath}.{key}";
        if (!parent.TryGetProperty(key, out var el))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return;
        }
        if (el.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            issues.Add(new ConfigIssue("type", path, $"{path} must be a boolean."));
    }

    public static void RequireEnum(JsonElement parent, string key, List<ConfigIssue> issues, IReadOnlyList<string> allowed, string parentPath)
    {
        var path = $"{parentPath}.{key}";
        if (!parent.TryGetProperty(key, out var el))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return;
        }
        if (el.ValueKind != JsonValueKind.String || !allowed.Contains(el.GetString()!))
            issues.Add(new ConfigIssue("type", path, $"{path} must be one of {string.Join(", ", allowed)}."));
    }

    public static void RequireLabel(JsonElement parent, string key, List<ConfigIssue> issues, string parentPath)
    {
        var path = $"{parentPath}.{key}";
        if (!parent.TryGetProperty(key, out var el))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return;
        }
        if (el.ValueKind != JsonValueKind.String)
        {
            issues.Add(new ConfigIssue("type", path, $"{path} must be a string."));
            return;
        }
        var s = el.GetString()!;
        if (s.Length < 1 || s.Length > ConfigLimits.Label)
            issues.Add(new ConfigIssue("range", path, $"{path} must be 1 to {ConfigLimits.Label} characters."));
    }

    public static string? RequireIdent(JsonElement parent, string key, List<ConfigIssue> issues, string parentPath)
    {
        var path = $"{parentPath}.{key}";
        if (!parent.TryGetProperty(key, out var el))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return null;
        }
        var parsed = ReadMaybeIdent(el, path, issues);
        return parsed.Status == MaybeStatus.Ok ? parsed.Value : null;
    }

    public static Maybe<string> ReadMaybeIdent(JsonElement value, string path, List<ConfigIssue> issues)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            issues.Add(new ConfigIssue("type", path, $"{path} must be a string."));
            return Maybe<string>.Invalid();
        }
        var s = value.GetString()!;
        if (!Identifier.IsMatch(s))
        {
            issues.Add(new ConfigIssue("type", path,
                $"{path} must be an identifier of letters and digits, starting with a letter."));
            return Maybe<string>.Invalid();
        }
        return Maybe<string>.Ok(s);
    }

    public static Maybe<double> ReadMaybeNumber(JsonElement value, string path, List<ConfigIssue> issues, NumRule rule)
    {
        var parsed = ReadNumber(value, path, issues, rule);
        return parsed is null ? Maybe<double>.Invalid() : Maybe<double>.Ok(parsed.Value);
    }

    public static Maybe<double> ReadOptionalNumber(JsonElement parent, string key, string parentPath, List<ConfigIssue> issues, NumRule rule)
    {
        if (!JsonPlainObject.HasProperty(parent, key)) return Maybe<double>.Absent;
        return ReadMaybeNumber(parent.GetProperty(key), $"{parentPath}.{key}", issues, rule);
    }

    public static bool? ReadOptionalBoolean(JsonElement parent, string key, string parentPath, List<ConfigIssue>? issues)
    {
        if (!JsonPlainObject.HasProperty(parent, key)) return null;
        var path = $"{parentPath}.{key}";
        var v = parent.GetProperty(key);
        if (v.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            issues?.Add(new ConfigIssue("type", path, $"{path} must be a boolean."));
            return null;
        }
        return v.GetBoolean();
    }

    public static Footprint? ReadFootprint(JsonElement spec, List<ConfigIssue> issues, string path, bool schema2)
    {
        var shapePath = $"{path}.shape";
        if (!JsonPlainObject.HasProperty(spec, "shape"))
        {
            issues.Add(new ConfigIssue("required", shapePath, $"{shapePath} is required."));
            return null;
        }
        var shape = spec.GetProperty("shape").GetString();
        var explicitCells = shape == "cells";
        if (explicitCells && !schema2)
        {
            issues.Add(new ConfigIssue("type", shapePath,
                $"{shapePath} must be \"rect\". Explicit cell footprints need a schema 2 document with a territory section."));
            return null;
        }
        if (shape is not ("rect" or "cells"))
        {
            issues.Add(new ConfigIssue("type", shapePath, $"{shapePath} must be \"rect\" or \"cells\"."));
            return null;
        }
        if (!schema2)
        {
            foreach (var key in new[] { "cells", "output" })
            {
                if (JsonPlainObject.HasProperty(spec, key))
                    issues.Add(new ConfigIssue("unknown-field", $"{path}.{key}",
                        $"{path}.{key} needs a schema 2 document with a territory section."));
            }
        }
        Footprint? footprint = explicitCells ? ReadCells(spec, issues, path) : ReadRect(spec, issues, path);
        if (footprint is not null && JsonPlainObject.HasProperty(spec, "output") && schema2)
            footprint = ReadOutput(spec, footprint, issues, path);
        return footprint;
    }

    private static Footprint? ReadRect(JsonElement spec, List<ConfigIssue> issues, string path)
    {
        var limit = new NumRule { Integer = true, Min = ConfigLimits.Footprint.Min, Max = ConfigLimits.Footprint.Max };
        var w = RequireNumber(spec, "w", issues, limit, path);
        var h = RequireNumber(spec, "h", issues, limit, path);
        if (JsonPlainObject.HasProperty(spec, "cells"))
            issues.Add(new ConfigIssue("contradiction", $"{path}.cells",
                $"{path}.cells belongs to shape \"cells\". A rect states w and h."));
        return w is null || h is null ? null : FootprintGeometry.RectFootprint((int)w, (int)h);
    }

    private static Footprint? ReadCells(JsonElement spec, List<ConfigIssue> issues, string path)
    {
        foreach (var key in new[] { "w", "h" })
        {
            if (JsonPlainObject.HasProperty(spec, key))
                issues.Add(new ConfigIssue("contradiction", $"{path}.{key}",
                    $"{path}.{key} is derived from cells and cannot be stated for shape \"cells\"."));
        }
        var cellsPath = $"{path}.cells";
        if (!JsonPlainObject.HasProperty(spec, "cells"))
        {
            issues.Add(new ConfigIssue("required", cellsPath, $"{cellsPath} is required."));
            return null;
        }
        var cells = spec.GetProperty("cells");
        if (cells.ValueKind != JsonValueKind.Array)
        {
            issues.Add(new ConfigIssue("type", cellsPath, $"{cellsPath} must be an array of {{x, y}} cells."));
            return null;
        }
        var list = cells.EnumerateArray().ToList();
        var shaped = true;
        for (var index = 0; index < list.Count; index++)
        {
            var cell = list[index];
            if (cell.ValueKind != JsonValueKind.Object)
            {
                shaped = false;
                issues.Add(new ConfigIssue("type", $"{cellsPath}[{index}]",
                    $"{cellsPath}[{index}] must be an object with x and y."));
                continue;
            }
            RejectUnknown(cell, ["x", "y"], issues, $"{cellsPath}[{index}]");
        }
        if (!shaped) return null;
        var problem = FootprintGeometry.FirstFootprintIssue(list);
        if (problem is not null)
        {
            var code = problem.Code switch
            {
                "coordinate" => "integer",
                "limit" => "range",
                "duplicate" => "duplicate",
                _ => "contradiction",
            };
            issues.Add(new ConfigIssue(code, cellsPath, $"{cellsPath}: {problem.Message}"));
            return null;
        }
        var typed = list.Select(c => new FootprintCell(c.GetProperty("x").GetInt32(), c.GetProperty("y").GetInt32())).ToList();
        return FootprintGeometry.CellsFootprint(typed);
    }

    private static Footprint ReadOutput(JsonElement spec, Footprint footprint, List<ConfigIssue> issues, string path)
    {
        var outputPath = $"{path}.output";
        var output = spec.GetProperty("output");
        if (output.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", outputPath, $"{outputPath} must be an object with x, y and facing."));
            return footprint;
        }
        RejectUnknown(output, ["facing", "x", "y"], issues, outputPath);
        var problem = FootprintGeometry.OutputIssue(footprint.Cells, output);
        if (problem is not null)
        {
            issues.Add(new ConfigIssue("contradiction", outputPath, $"{outputPath}: {problem.Message}"));
            return footprint;
        }
        var anchor = new OutputAnchor(output.GetProperty("x").GetInt32(), output.GetProperty("y").GetInt32(),
            output.GetProperty("facing").GetInt32());
        var cells = footprint.Cells.Select(c => new FootprintCell(c.X, c.Y)).ToList();
        return FootprintGeometry.CellsFootprint(cells, anchor);
    }

    private static string RangeMessage(string path, NumRule rule)
    {
        string? low = rule.Min switch
        {
            null => null,
            not null when rule.ExclusiveMin => $"greater than {rule.Min}",
            not null => $"at least {rule.Min}",
        };
        string? high = rule.Max is null ? null : $"at most {rule.Max}";
        if (low is not null && high is not null) return $"{path} must be {low} and {high}.";
        if (low is not null) return $"{path} must be {low}.";
        if (high is not null) return $"{path} must be {high}.";
        return $"{path} is out of range.";
    }

    public sealed class NumRule
    {
        public bool Integer { get; init; }
        public double? Min { get; init; }
        public double? Max { get; init; }
        public bool ExclusiveMin { get; init; }
    }
}