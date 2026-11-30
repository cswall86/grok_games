using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Inkbound
{
    public static class JsonLite
    {
        public static object Parse(string text)
        {
            if (text == null) throw new FormatException("JSON text was empty.");
            var parser = new Parser(text);
            object value = parser.ParseValue();
            parser.Skip();
            if (!parser.End) throw new FormatException("Unexpected trailing JSON.");
            return value;
        }

        public static string Quote(string value)
        {
            if (value == null) return "null";
            var sb = new StringBuilder(value.Length + 2);
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        sealed class Parser
        {
            readonly string s;
            int i;

            public Parser(string s) { this.s = s; }
            public bool End { get { return i >= s.Length; } }

            public void Skip()
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            public object ParseValue()
            {
                Skip();
                if (i >= s.Length) throw new FormatException("Unexpected end of JSON.");
                char c = s[i];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') return Literal("true", true);
                if (c == 'f') return Literal("false", false);
                if (c == 'n') return Literal("null", null);
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                throw new FormatException("Unexpected JSON character.");
            }

            object Literal(string word, object value)
            {
                if (i + word.Length > s.Length || string.CompareOrdinal(s, i, word, 0, word.Length) != 0)
                    throw new FormatException("Invalid JSON literal.");
                i += word.Length;
                return value;
            }

            Dictionary<string, object> ParseObject()
            {
                i++;
                var obj = new Dictionary<string, object>();
                Skip();
                if (i < s.Length && s[i] == '}') { i++; return obj; }
                while (true)
                {
                    Skip();
                    if (i >= s.Length || s[i] != '"') throw new FormatException("Expected a JSON object key.");
                    string key = ParseString();
                    Skip();
                    if (i >= s.Length || s[i] != ':') throw new FormatException("Expected ':' in JSON object.");
                    i++;
                    obj[key] = ParseValue();
                    Skip();
                    if (i >= s.Length) throw new FormatException("Unterminated JSON object.");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; break; }
                    throw new FormatException("Expected ',' or '}' in JSON object.");
                }
                return obj;
            }

            List<object> ParseArray()
            {
                i++;
                var list = new List<object>();
                Skip();
                if (i < s.Length && s[i] == ']') { i++; return list; }
                while (true)
                {
                    list.Add(ParseValue());
                    Skip();
                    if (i >= s.Length) throw new FormatException("Unterminated JSON array.");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; break; }
                    throw new FormatException("Expected ',' or ']' in JSON array.");
                }
                return list;
            }

            string ParseString()
            {
                i++;
                var sb = new StringBuilder();
                while (i < s.Length)
                {
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (i >= s.Length) throw new FormatException("Bad JSON escape.");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"':
                        case '\\':
                        case '/': sb.Append(e); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw new FormatException("Bad JSON unicode escape.");
                            int code = int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            sb.Append((char)code);
                            i += 4;
                            break;
                        default:
                            throw new FormatException("Bad JSON escape.");
                    }
                }
                throw new FormatException("Unterminated JSON string.");
            }

            double ParseNumber()
            {
                int start = i;
                if (s[i] == '-') i++;
                if (i >= s.Length || s[i] < '0' || s[i] > '9') throw new FormatException("Invalid JSON number.");
                if (s[i] == '0') i++;
                else while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
                if (i < s.Length && s[i] == '.')
                {
                    i++;
                    if (i >= s.Length || s[i] < '0' || s[i] > '9') throw new FormatException("Invalid JSON number.");
                    while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
                }
                if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
                {
                    i++;
                    if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                    if (i >= s.Length || s[i] < '0' || s[i] > '9') throw new FormatException("Invalid JSON number.");
                    while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
                }
                string raw = s.Substring(start, i - start);
                double n;
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out n))
                    throw new FormatException("Invalid JSON number.");
                return n;
            }
        }
    }
}
