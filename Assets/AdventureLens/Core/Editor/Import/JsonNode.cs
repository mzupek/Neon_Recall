using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AdventureLens.Core.Editor.Import
{
    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>
    /// Small JSON tree with a path on every node, so import errors can say exactly where they are.
    /// Kept inside Core.Editor so the importer needs no package dependency.
    /// </summary>
    public sealed class JsonNode
    {
        private bool _bool;
        private double _number;
        private string _raw;
        private string _string;
        private List<JsonNode> _items;
        private List<string> _keys;
        private Dictionary<string, JsonNode> _fields;

        private JsonNode(JsonKind kind)
        {
            Kind = kind;
            Path = "$";
            if (kind == JsonKind.Array)
            {
                _items = new List<JsonNode>();
            }
            else if (kind == JsonKind.Object)
            {
                _keys = new List<string>();
                _fields = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
            }
        }

        public JsonKind Kind { get; }

        /// <summary>JSONPath-style location, e.g. $.triggers[2].effects[0].</summary>
        public string Path { get; internal set; }

        public static JsonNode NewNull() => new JsonNode(JsonKind.Null);
        public static JsonNode NewBool(bool value) => new JsonNode(JsonKind.Bool) { _bool = value };
        public static JsonNode NewString(string value) => new JsonNode(JsonKind.String) { _string = value ?? string.Empty };
        public static JsonNode NewArray() => new JsonNode(JsonKind.Array);
        public static JsonNode NewObject() => new JsonNode(JsonKind.Object);

        public static JsonNode NewNumber(double value) =>
            new JsonNode(JsonKind.Number) { _number = value, _raw = value.ToString("R", CultureInfo.InvariantCulture) };

        internal static JsonNode NewNumber(double value, string raw) =>
            new JsonNode(JsonKind.Number) { _number = value, _raw = raw };

        public bool IsNull => Kind == JsonKind.Null;
        public bool IsObject => Kind == JsonKind.Object;
        public bool IsArray => Kind == JsonKind.Array;
        public bool IsString => Kind == JsonKind.String;
        public bool IsNumber => Kind == JsonKind.Number;
        public bool IsBool => Kind == JsonKind.Bool;

        public bool BoolValue => _bool;
        public double NumberValue => _number;
        public string StringValue => _string;

        public int Count => Kind == JsonKind.Array ? _items.Count : Kind == JsonKind.Object ? _keys.Count : 0;

        public IReadOnlyList<JsonNode> Items => (IReadOnlyList<JsonNode>)_items ?? Array.Empty<JsonNode>();

        public IReadOnlyList<string> Keys => (IReadOnlyList<string>)_keys ?? Array.Empty<string>();

        public JsonNode this[int index] => Kind == JsonKind.Array && index >= 0 && index < _items.Count ? _items[index] : null;

        /// <summary>Field value, or null when this is not an object or the key is missing.</summary>
        public JsonNode Get(string key)
        {
            if (Kind != JsonKind.Object || key == null)
            {
                return null;
            }

            return _fields.TryGetValue(key, out var value) ? value : null;
        }

        public bool Has(string key) => Get(key) != null;

        /// <summary>True for a whole number that fits in an int.</summary>
        public bool TryGetInt(out int value)
        {
            value = 0;
            if (Kind != JsonKind.Number || double.IsNaN(_number) || double.IsInfinity(_number))
            {
                return false;
            }

            if (Math.Floor(_number) != _number || _number > int.MaxValue || _number < int.MinValue)
            {
                return false;
            }

            value = (int)_number;
            return true;
        }

        public void Set(string key, JsonNode value)
        {
            if (Kind != JsonKind.Object)
            {
                throw new InvalidOperationException("Set needs an object node.");
            }

            if (!_fields.ContainsKey(key))
            {
                _keys.Add(key);
            }

            _fields[key] = value ?? NewNull();
        }

        public bool Remove(string key)
        {
            if (Kind != JsonKind.Object || !_fields.Remove(key))
            {
                return false;
            }

            _keys.Remove(key);
            return true;
        }

        public void Add(JsonNode value)
        {
            if (Kind != JsonKind.Array)
            {
                throw new InvalidOperationException("Add needs an array node.");
            }

            _items.Add(value ?? NewNull());
        }

        internal void AddParsedField(string key, JsonNode value)
        {
            _keys.Add(key);
            _fields[key] = value;
        }

        internal bool HasField(string key) => _fields.ContainsKey(key);

        public string ToJson()
        {
            var sb = new StringBuilder();
            Write(sb);
            return sb.ToString();
        }

        public override string ToString() => ToJson();

        private void Write(StringBuilder sb)
        {
            switch (Kind)
            {
                case JsonKind.Null:
                    sb.Append("null");
                    break;
                case JsonKind.Bool:
                    sb.Append(_bool ? "true" : "false");
                    break;
                case JsonKind.Number:
                    sb.Append(_raw ?? _number.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case JsonKind.String:
                    WriteString(sb, _string);
                    break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (var i = 0; i < _items.Count; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(',');
                        }

                        _items[i].Write(sb);
                    }

                    sb.Append(']');
                    break;
                case JsonKind.Object:
                    sb.Append('{');
                    for (var i = 0; i < _keys.Count; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(',');
                        }

                        WriteString(sb, _keys[i]);
                        sb.Append(':');
                        _fields[_keys[i]].Write(sb);
                    }

                    sb.Append('}');
                    break;
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            sb.Append('"');
        }
    }

    public sealed class JsonParseException : Exception
    {
        public JsonParseException(string message, int line, int column)
            : base($"JSON parse error at line {line}, column {column}: {message}")
        {
            Line = line;
            Column = column;
        }

        public int Line { get; }
        public int Column { get; }
    }

    /// <summary>Strict JSON parser (RFC 8259). Duplicate keys are an error.</summary>
    public static class JsonParser
    {
        private const int MaxDepth = 256;

        public static JsonNode Parse(string text)
        {
            if (text == null)
            {
                throw new JsonParseException("no text", 1, 1);
            }

            var p = new State(text);
            if (p.Pos < text.Length && text[p.Pos] == '\uFEFF')
            {
                p.Pos++;
            }

            p.SkipWhitespace();
            var root = p.ReadValue("$", 0);
            p.SkipWhitespace();
            if (p.Pos != text.Length)
            {
                throw p.Fail("unexpected text after the end of the JSON value");
            }

            return root;
        }

        private sealed class State
        {
            private readonly string _s;
            public int Pos;

            public State(string s)
            {
                _s = s;
            }

            public JsonParseException Fail(string message)
            {
                var line = 1;
                var col = 1;
                for (var i = 0; i < Pos && i < _s.Length; i++)
                {
                    if (_s[i] == '\n')
                    {
                        line++;
                        col = 1;
                    }
                    else
                    {
                        col++;
                    }
                }

                return new JsonParseException(message, line, col);
            }

            public void SkipWhitespace()
            {
                while (Pos < _s.Length)
                {
                    var c = _s[Pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                    {
                        Pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public JsonNode ReadValue(string path, int depth)
            {
                if (depth > MaxDepth)
                {
                    throw Fail("nesting is too deep");
                }

                if (Pos >= _s.Length)
                {
                    throw Fail("unexpected end of text");
                }

                JsonNode node;
                var c = _s[Pos];
                switch (c)
                {
                    case '{':
                        node = ReadObject(path, depth);
                        break;
                    case '[':
                        node = ReadArray(path, depth);
                        break;
                    case '"':
                        node = JsonNode.NewString(ReadString());
                        break;
                    case 't':
                        Expect("true");
                        node = JsonNode.NewBool(true);
                        break;
                    case 'f':
                        Expect("false");
                        node = JsonNode.NewBool(false);
                        break;
                    case 'n':
                        Expect("null");
                        node = JsonNode.NewNull();
                        break;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            node = ReadNumber();
                            break;
                        }

                        throw Fail($"unexpected character '{c}'");
                }

                node.Path = path;
                return node;
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(_s, Pos, word, 0, word.Length) != 0)
                {
                    throw Fail($"expected '{word}'");
                }

                Pos += word.Length;
            }

            private JsonNode ReadObject(string path, int depth)
            {
                var obj = JsonNode.NewObject();
                Pos++;
                SkipWhitespace();
                if (Pos < _s.Length && _s[Pos] == '}')
                {
                    Pos++;
                    return obj;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (Pos >= _s.Length || _s[Pos] != '"')
                    {
                        throw Fail("expected a quoted key");
                    }

                    var keyStart = Pos;
                    var key = ReadString();
                    if (obj.HasField(key))
                    {
                        Pos = keyStart;
                        throw Fail($"duplicate key \"{key}\"");
                    }

                    SkipWhitespace();
                    if (Pos >= _s.Length || _s[Pos] != ':')
                    {
                        throw Fail("expected ':'");
                    }

                    Pos++;
                    SkipWhitespace();
                    obj.AddParsedField(key, ReadValue(ChildPath(path, key), depth + 1));
                    SkipWhitespace();
                    if (Pos >= _s.Length)
                    {
                        throw Fail("unexpected end of text inside an object");
                    }

                    if (_s[Pos] == ',')
                    {
                        Pos++;
                        continue;
                    }

                    if (_s[Pos] == '}')
                    {
                        Pos++;
                        return obj;
                    }

                    throw Fail("expected ',' or '}'");
                }
            }

            private JsonNode ReadArray(string path, int depth)
            {
                var arr = JsonNode.NewArray();
                Pos++;
                SkipWhitespace();
                if (Pos < _s.Length && _s[Pos] == ']')
                {
                    Pos++;
                    return arr;
                }

                var index = 0;
                while (true)
                {
                    SkipWhitespace();
                    arr.Add(ReadValue($"{path}[{index}]", depth + 1));
                    index++;
                    SkipWhitespace();
                    if (Pos >= _s.Length)
                    {
                        throw Fail("unexpected end of text inside an array");
                    }

                    if (_s[Pos] == ',')
                    {
                        Pos++;
                        continue;
                    }

                    if (_s[Pos] == ']')
                    {
                        Pos++;
                        return arr;
                    }

                    throw Fail("expected ',' or ']'");
                }
            }

            private string ReadString()
            {
                Pos++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (Pos >= _s.Length)
                    {
                        throw Fail("unterminated string");
                    }

                    var c = _s[Pos++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }

                    if (c < 0x20)
                    {
                        Pos--;
                        throw Fail("control character inside a string");
                    }

                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }

                    if (Pos >= _s.Length)
                    {
                        throw Fail("unterminated escape");
                    }

                    var e = _s[Pos++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (Pos + 4 > _s.Length ||
                                !int.TryParse(_s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                            {
                                throw Fail("bad \\u escape");
                            }

                            sb.Append((char)code);
                            Pos += 4;
                            break;
                        default:
                            Pos--;
                            throw Fail($"bad escape '\\{e}'");
                    }
                }
            }

            private JsonNode ReadNumber()
            {
                var start = Pos;
                if (_s[Pos] == '-')
                {
                    Pos++;
                }

                if (Pos >= _s.Length || !char.IsDigit(_s[Pos]))
                {
                    throw Fail("bad number");
                }

                if (_s[Pos] == '0')
                {
                    Pos++;
                }
                else
                {
                    while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9')
                    {
                        Pos++;
                    }
                }

                if (Pos < _s.Length && _s[Pos] == '.')
                {
                    Pos++;
                    if (Pos >= _s.Length || _s[Pos] < '0' || _s[Pos] > '9')
                    {
                        throw Fail("bad number: digit expected after '.'");
                    }

                    while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9')
                    {
                        Pos++;
                    }
                }

                if (Pos < _s.Length && (_s[Pos] == 'e' || _s[Pos] == 'E'))
                {
                    Pos++;
                    if (Pos < _s.Length && (_s[Pos] == '+' || _s[Pos] == '-'))
                    {
                        Pos++;
                    }

                    if (Pos >= _s.Length || _s[Pos] < '0' || _s[Pos] > '9')
                    {
                        throw Fail("bad number: digit expected in exponent");
                    }

                    while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9')
                    {
                        Pos++;
                    }
                }

                var raw = _s.Substring(start, Pos - start);
                var value = double.Parse(raw, NumberStyles.Float, CultureInfo.InvariantCulture);
                return JsonNode.NewNumber(value, raw);
            }

            private static string ChildPath(string parent, string key)
            {
                foreach (var ch in key)
                {
                    if (!(char.IsLetterOrDigit(ch) || ch == '_'))
                    {
                        return $"{parent}[\"{key}\"]";
                    }
                }

                return key.Length == 0 ? $"{parent}[\"\"]" : $"{parent}.{key}";
            }
        }
    }
}
