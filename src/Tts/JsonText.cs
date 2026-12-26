using System;
using System.Globalization;
using System.Text;

namespace TTSAPI.Tts;

/// <summary>Small hand-built JSON helpers so the mod does not depend on Newtonsoft.Json.</summary>
public static class JsonText
{
    public static string Quote(string value) => "\"" + Escape(value) + "\"";

    public static string Escape(string value)
    {
        if (value == null)
            return "";

        var sb = new StringBuilder(value.Length + 8);
        foreach (char c in value)
        {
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
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Reads a top-level or nested string property by name. This is not a general JSON parser;
    /// it is enough for the single-field responses the TTS providers return.
    /// </summary>
    public static string ExtractString(string json, string field)
    {
        if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(field))
            return null;

        string needle = "\"" + field + "\"";
        int index = json.IndexOf(needle, StringComparison.Ordinal);
        if (index < 0)
            return null;

        int pos = index + needle.Length;
        while (pos < json.Length && char.IsWhiteSpace(json[pos]))
            pos++;
        if (pos >= json.Length || json[pos] != ':')
            return null;
        pos++;
        while (pos < json.Length && char.IsWhiteSpace(json[pos]))
            pos++;
        if (pos >= json.Length || json[pos] != '"')
            return null;
        pos++;

        var sb = new StringBuilder();
        while (pos < json.Length)
        {
            char c = json[pos++];
            if (c == '"')
                return sb.ToString();
            if (c != '\\')
            {
                sb.Append(c);
                continue;
            }

            if (pos >= json.Length)
                break;
            char esc = json[pos++];
            switch (esc)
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
                    if (pos + 4 <= json.Length &&
                        ushort.TryParse(json.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                    {
                        sb.Append((char)code);
                        pos += 4;
                    }
                    break;
                default:
                    sb.Append(esc);
                    break;
            }
        }

        return null;
    }

    public static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
