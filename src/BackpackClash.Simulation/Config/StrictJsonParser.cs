using System.Text.Json;
using System.Text.RegularExpressions;

namespace BackpackClash.Simulation.Config;

/// <summary>Strict JSON scan before <see cref="JsonDocument"/> parse; port of <c>src/config/json.ts</c>.</summary>
public static class StrictJsonParser
{
    private static readonly Regex Identifier = new("^[A-Za-z][A-Za-z0-9]{0,63}$", RegexOptions.CultureInvariant);
    private const int MaxDepth = 40;

    public static JsonElement Parse(string text)
    {
        new Scanner(text).Scan();
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            throw new ConfigValidationException([new ConfigIssue("syntax", "$", ex.Message)]);
        }
    }

    private sealed class Scanner
    {
        private readonly string _text;
        private int _index;
        private string _path = "$";
        private int _depth;

        public Scanner(string text) => _text = text;

        public void Scan()
        {
            ParseValue();
            SkipWs();
            if (!Eof())
                Fail("syntax", "Unexpected trailing data.");
        }

        private void ParseValue()
        {
            SkipWs();
            if (Eof())
                Fail("syntax", "Unexpected end of JSON.");
            if (_depth > MaxDepth)
                Fail("syntax", "Configuration JSON is nested too deeply.");
            var ch = Peek();
            switch (ch)
            {
                case '{': ParseObject(); return;
                case '[': ParseArray(); return;
                case '"': ParseString(); return;
                case 't': ConsumeLiteral("true"); return;
                case 'f': ConsumeLiteral("false"); return;
                case 'n': ConsumeLiteral("null"); return;
                default:
                    if (ch == '-' || IsDigit(ch)) { SkipNumber(); return; }
                    Fail("syntax", "Unexpected token.");
                    break;
            }
        }

        private void ParseObject()
        {
            Consume('{');
            _depth++;
            SkipWs();
            var seen = new HashSet<string>();
            if (Peek() == '}')
            {
                Consume('}');
                _depth--;
                return;
            }

            var parent = _path;
            while (true)
            {
                SkipWs();
                if (Peek() != '"')
                    Fail("syntax", "Expected an object key.");
                var key = ParseString();
                _path = parent == "$" ? key : $"{parent}.{key}";
                if (!Identifier.IsMatch(key))
                    Fail("type", $"Key \"{key}\" must be an identifier of letters and digits, starting with a letter.");
                if (!seen.Add(key))
                    Fail("duplicate", $"Duplicate key \"{key}\".");
                SkipWs();
                if (Peek() != ':')
                    Fail("syntax", "Expected \":\" after an object key.");
                Consume(':');
                ParseValue();
                _path = parent;
                SkipWs();
                if (Peek() == ',') { Consume(','); continue; }
                if (Peek() == '}') { Consume('}'); _depth--; return; }
                Fail("syntax", "Expected \",\" or \"}\" in an object.");
            }
        }

        private void ParseArray()
        {
            Consume('[');
            _depth++;
            SkipWs();
            if (Peek() == ']') { Consume(']'); _depth--; return; }
            var parent = _path;
            var index = 0;
            while (true)
            {
                _path = $"{parent}[{index}]";
                ParseValue();
                _path = parent;
                index++;
                SkipWs();
                if (Peek() == ',') { Consume(','); continue; }
                if (Peek() == ']') { Consume(']'); _depth--; return; }
                Fail("syntax", "Expected \",\" or \"]\" in an array.");
            }
        }

        private string ParseString()
        {
            Consume('"');
            var value = new System.Text.StringBuilder();
            while (!Eof())
            {
                var ch = Peek();
                if (ch == '"') { _index++; return value.ToString(); }
                if (ch == '\\')
                {
                    _index++;
                    value.Append(ParseEscape());
                    continue;
                }
                if (ch < 0x20)
                    Fail("syntax", "Unescaped control character in a string.");
                value.Append(ch);
                _index++;
            }
            Fail("syntax", "Unterminated string.");
            return "";
        }

        private char ParseEscape()
        {
            if (Eof()) Fail("syntax", "Unterminated string escape.");
            var ch = Peek();
            _index++;
            return ch switch
            {
                '"' or '\\' or '/' => ch,
                'b' => '\b',
                'f' => '\f',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                'u' => ParseUnicode(),
                _ => throw new ConfigValidationException([Issue("syntax", "Invalid string escape.")]),
            };
        }

        private char ParseUnicode()
        {
            var hex = _text.Substring(_index, Math.Min(4, _text.Length - _index));
            if (hex.Length < 4 || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var parsed))
            {
                Fail("syntax", "Invalid Unicode escape.");
                return '\0';
            }
            _index += 4;
            return (char)parsed;
        }

        private void SkipNumber()
        {
            if (Peek() == '-') _index++;
            if (Peek() == '0') _index++;
            else if (IsDigit(Peek()))
                while (IsDigit(Peek())) _index++;
            else Fail("syntax", "Invalid number.");
            if (Peek() == '.')
            {
                _index++;
                if (!IsDigit(Peek())) Fail("syntax", "Invalid number.");
                while (IsDigit(Peek())) _index++;
            }
            if (Peek() is 'e' or 'E')
            {
                _index++;
                if (Peek() is '+' or '-') _index++;
                if (!IsDigit(Peek())) Fail("syntax", "Invalid number.");
                while (IsDigit(Peek())) _index++;
            }
        }

        private void ConsumeLiteral(string literal)
        {
            if (!_text.AsSpan(_index).StartsWith(literal))
                Fail("syntax", "Unexpected token.");
            var nextIndex = _index + literal.Length;
            if (nextIndex < _text.Length && char.IsLetterOrDigit(_text[nextIndex]))
                Fail("syntax", "Unexpected token.");
            _index += literal.Length;
        }

        private void Consume(char c)
        {
            if (Peek() != c)
                Fail("syntax", $"Expected {JsonSerializer.Serialize(c.ToString())}.");
            _index++;
        }

        private void SkipWs()
        {
            while (!Eof() && Peek() is ' ' or '\n' or '\r' or '\t')
                _index++;
        }

        private char Peek() => _index < _text.Length ? _text[_index] : '\0';
        private bool Eof() => _index >= _text.Length;
        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        private void Fail(string code, string message) =>
            throw new ConfigValidationException([Issue(code, message)]);

        private ConfigIssue Issue(string code, string message) =>
            new(code, _path.Length == 0 ? "$" : _path, message);
    }
}