using System.Collections;
using System.Globalization;
using System.Text;

namespace CiplNew.BugTracking;

/// <summary>Writes ingest JSON without taking a serializer dependency on .NET Framework 4.5.</summary>
internal static class BugTrackJson
{
    public static string Serialize(object? value)
    {
        var builder = new StringBuilder();
        Write(builder, value);
        return builder.ToString();
    }

    private static void Write(StringBuilder builder, object? value)
    {
        switch (value)
        {
            case null:
                builder.Append("null");
                return;
            case string text:
                WriteString(builder, text);
                return;
            case bool flag:
                builder.Append(flag ? "true" : "false");
                return;
            case byte or sbyte or short or ushort or int or uint or long or ulong:
                builder.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            case float number:
                builder.Append(number.ToString("R", CultureInfo.InvariantCulture));
                return;
            case double number:
                builder.Append(number.ToString("R", CultureInfo.InvariantCulture));
                return;
            case decimal number:
                builder.Append(number.ToString(CultureInfo.InvariantCulture));
                return;
            case IDictionary dictionary:
                WriteObject(builder, dictionary);
                return;
            case IEnumerable list:
                WriteArray(builder, list);
                return;
            default:
                WriteString(builder, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
                return;
        }
    }

    private static void WriteObject(StringBuilder builder, IDictionary dictionary)
    {
        builder.Append('{');
        var first = true;
        foreach (DictionaryEntry entry in dictionary)
        {
            if (entry.Key == null)
                continue;
            if (!first)
                builder.Append(',');
            first = false;
            WriteString(builder, Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? "");
            builder.Append(':');
            Write(builder, entry.Value);
        }

        builder.Append('}');
    }

    private static void WriteArray(StringBuilder builder, IEnumerable list)
    {
        builder.Append('[');
        var first = true;
        foreach (var item in list)
        {
            if (!first)
                builder.Append(',');
            first = false;
            Write(builder, item);
        }

        builder.Append(']');
    }

    internal static void WriteString(StringBuilder builder, string value)
    {
        builder.Append('"');
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (ch < 32)
                        builder.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        builder.Append(ch);
                    break;
            }
        }

        builder.Append('"');
    }
}
