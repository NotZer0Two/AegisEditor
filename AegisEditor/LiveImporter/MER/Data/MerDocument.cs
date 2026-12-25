using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AegisEditor.LiveImporter.MER.Data;

/// <summary>
/// Reads MER files: the block YAML of maps and the JSON of schematics.
/// Maps become <see cref="MerMap"/>, lists become <see cref="List{T}"/> and everything else a string.
/// </summary>
public sealed class MerDocument
{
    private readonly string[] _lines;
    private int _line;

    private MerDocument(string text) => _lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();

    /// <summary>
    /// Reads a file.
    /// </summary>
    public static object Load(string path) => Parse(File.ReadAllText(path));

    /// <summary>
    /// Parses a text.
    /// </summary>
    public static object Parse(string text)
    {
        text = text.TrimStart('\uFEFF');
        string start = text.TrimStart();

        if (start.StartsWith("{") || start.StartsWith("["))
        {
            int index = 0;
            return Flow(start, ref index);
        }

        return new MerDocument(text).Block();
    }

    private static int Indent(string line) => line.Length - line.TrimStart(' ').Length;

    private static bool IsItem(string content) => content == "-" || content.StartsWith("- ");

    private bool Next(out int indent, out string content)
    {
        for (; _line < _lines.Length; _line++)
        {
            content = _lines[_line].Trim();

            if (content.Length == 0 || content.StartsWith("#") || content == "---")
                continue;

            indent = Indent(_lines[_line]);
            return true;
        }

        indent = -1;
        content = string.Empty;
        return false;
    }

    private object Block()
    {
        if (!Next(out int indent, out string content))
            return new MerMap();

        if (IsItem(content))
            return Sequence(indent);

        if (KeyEnd(content) >= 0)
            return Mapping(indent);

        _line++;
        return Value(content, indent - 1);
    }

    private List<object> Sequence(int indent)
    {
        List<object> list = new();

        while (Next(out int current, out string content) && current == indent && IsItem(content))
        {
            string rest = content.Substring(1).TrimStart();

            if (rest.Length == 0)
            {
                _line++;
                list.Add(Next(out int child, out _) && child > indent ? Block() : null);
            }
            else if (IsItem(rest) || (KeyEnd(rest) >= 0 && rest[0] is not ('{' or '[')))
            {
                _lines[_line] = new string(' ', indent + content.Length - rest.Length) + rest;
                list.Add(Block());
            }
            else
            {
                _line++;
                list.Add(Value(rest, indent));
            }
        }

        return list;
    }

    private MerMap Mapping(int indent)
    {
        MerMap map = new();

        while (Next(out int current, out string content) && current == indent && !IsItem(content))
        {
            int split = KeyEnd(content);
            _line++;

            if (split < 0)
                continue;

            string key = Unquote(content.Substring(0, split).Trim());
            string rest = content.Substring(split + 1).Trim();

            if (rest.Length > 0)
                map[key] = Value(rest, indent);
            else if (Next(out int child, out string next) && (child > indent || (child == indent && IsItem(next))))
                map[key] = Block();
            else
                map[key] = null;
        }

        return map;
    }

    private object Value(string value, int indent)
    {
        switch (value[0])
        {
            case '|':
            case '>':
                return BlockScalar(value, indent);
            case '{':
            case '[':
            {
                StringBuilder flow = new(value);

                while (!Balanced(flow) && _line < _lines.Length)
                    flow.Append('\n').Append(_lines[_line++]);

                int index = 0;
                return Flow(flow.ToString(), ref index);
            }
            case '"':
            case '\'':
            {
                StringBuilder quoted = new(value);

                while (!Closed(quoted) && _line < _lines.Length)
                    quoted.Append('\n').Append(_lines[_line++]);

                return Unquote(quoted.ToString());
            }
        }

        StringBuilder plain = new(value);

        while (Next(out int current, out string content) && current > indent)
        {
            plain.Append(' ').Append(content);
            _line++;
        }

        string result = plain.ToString();
        return result is "~" or "null" ? null : result;
    }

    private string BlockScalar(string header, int indent)
    {
        List<string> lines = new();
        int inner = -1;

        for (; _line < _lines.Length; _line++)
        {
            string line = _lines[_line];

            if (line.Trim().Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            if (Indent(line) <= indent)
                break;

            if (inner < 0)
                inner = Indent(line);

            lines.Add(line.Substring(Math.Min(inner, Indent(line))));
        }

        while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            lines.RemoveAt(lines.Count - 1);

        string text = header[0] == '|' ? string.Join("\n", lines) : Fold(lines);
        return header.Contains('-') ? text : text + "\n";
    }

    private static string Fold(IEnumerable<string> lines)
    {
        StringBuilder text = new();
        bool separate = false;

        foreach (string line in lines)
        {
            if (line.Length == 0)
            {
                text.Append('\n');
                separate = false;
                continue;
            }

            if (separate)
                text.Append(' ');

            text.Append(line);
            separate = true;
        }

        return text.ToString();
    }

    private static int KeyEnd(string content)
    {
        int start = 0;

        if (content.Length > 0 && content[0] is '"' or '\'')
        {
            start = content.IndexOf(content[0], 1);

            if (start < 0)
                return -1;
        }

        for (int i = start; i < content.Length; i++)
        {
            if (content[i] == ':' && (i == content.Length - 1 || content[i + 1] == ' '))
                return i;
        }

        return -1;
    }

    private static bool Closed(StringBuilder text)
    {
        char quote = text[0];

        for (int i = 1; i < text.Length; i++)
        {
            if (quote == '"' && text[i] == '\\')
            {
                i++;
                continue;
            }

            if (text[i] != quote)
                continue;

            if (quote == '\'' && i + 1 < text.Length && text[i + 1] == '\'')
            {
                i++;
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool Balanced(StringBuilder text)
    {
        int depth = 0;
        char quote = '\0';

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if (quote != '\0')
            {
                if (c == '\\' && quote == '"')
                    i++;
                else if (c == quote)
                    quote = '\0';
            }
            else if (c is '"' or '\'')
                quote = c;
            else if (c is '{' or '[')
                depth++;
            else if (c is '}' or ']')
                depth--;
        }

        return depth <= 0;
    }

    private static string Unquote(string text)
    {
        if (text.Length < 2 || text[0] is not ('"' or '\''))
            return text;

        char quote = text[0];
        string[] lines = text.Substring(1, text.LastIndexOf(quote) - 1).Split('\n');
        StringBuilder joined = new(lines[0]);
        bool blank = false;

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].TrimStart();

            if (line.Length == 0 && i < lines.Length - 1)
            {
                joined.Append(quote == '"' ? "\\n" : "\n");
                blank = true;
                continue;
            }

            if (quote == '"' && joined.Length > 0 && joined[joined.Length - 1] == '\\' && !blank)
                joined.Length--;
            else if (!blank)
                joined.Append(' ');

            joined.Append(line);
            blank = false;
        }

        return quote == '\'' ? joined.ToString().Replace("''", "'") : Unescape(joined.ToString());
    }

    private static string Unescape(string text)
    {
        StringBuilder result = new();

        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i + 1 >= text.Length)
            {
                result.Append(text[i]);
                continue;
            }

            char c = text[++i];

            if (c == 'u' && i + 4 < text.Length)
            {
                result.Append((char)Convert.ToInt32(text.Substring(i + 1, 4), 16));
                i += 4;
                continue;
            }

            result.Append(c switch { 'n' => '\n', 'r' => '\r', 't' => '\t', _ => c });
        }

        return result.ToString();
    }

    private static void Skip(string text, ref int index)
    {
        while (index < text.Length && (char.IsWhiteSpace(text[index]) || text[index] == ','))
            index++;
    }

    private static object Flow(string text, ref int index)
    {
        Skip(text, ref index);

        if (index >= text.Length)
            return null;

        char open = text[index];

        if (open == '{')
        {
            MerMap map = new();
            index++;
            Skip(text, ref index);

            while (index < text.Length && text[index] != '}')
            {
                string key = Token(text, ref index);
                Skip(text, ref index);

                if (index < text.Length && text[index] == ':')
                    index++;

                map[key] = Flow(text, ref index);
                Skip(text, ref index);
            }

            index++;
            return map;
        }

        if (open == '[')
        {
            List<object> list = new();
            index++;
            Skip(text, ref index);

            while (index < text.Length && text[index] != ']')
            {
                list.Add(Flow(text, ref index));
                Skip(text, ref index);
            }

            index++;
            return list;
        }

        string token = Token(text, ref index);
        return open is not ('"' or '\'') && token == "null" ? null : token;
    }

    private static string Token(string text, ref int index)
    {
        int start = index;
        char first = text[index];

        if (first is '"' or '\'')
        {
            for (index++; index < text.Length && text[index] != first; index++)
            {
                if (first == '"' && text[index] == '\\')
                    index++;
            }

            index++;
            return Unquote(text.Substring(start, Math.Min(index, text.Length) - start));
        }

        while (index < text.Length && text[index] is not (',' or '}' or ']' or ':'))
            index++;

        if (index == start)
            index++;

        return text.Substring(start, index - start).Trim();
    }
}
