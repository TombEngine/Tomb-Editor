#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TombLib.Utils;

/// <summary>
/// The kind of a value in a JSON5 document.
/// </summary>
internal enum Json5Kind
{
    Object,
    Array,
    String,
    Literal
}

/// <summary>
/// A value of a JSON5 document with the place it has in the text. <see cref="End"/> is the position after the value.
/// </summary>
internal sealed class Json5Node
{
    public Json5Node(Json5Kind kind, int start, int end)
    {
        Kind = kind;
        Start = start;
        End = end;
    }

    public Json5Kind Kind { get; }

    public int Start { get; }

    public int End { get; }

    /// <summary>The characters of a string (the escapes decoded), or the text of a literal.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>The quote of a string, <c>"</c> or <c>'</c>.</summary>
    public char Quote { get; set; }

    public List<Json5Member> Members { get; } = [];

    public List<Json5Node> Items { get; } = [];

    public Json5Member? Find(string name)
    {
        foreach (Json5Member member in Members)
        {
            if (member.Name == name)
                return member;
        }

        return null;
    }
}

/// <summary>
/// A property of an object: its name, the place of the whole property in the text (name, colon, value and the comma after it), and its value.
/// </summary>
internal sealed record Json5Member(string Name, int Start, int End, Json5Node Value);

/// <summary>
/// A tolerant reader of JSON5 documents that keeps the places of the values in the text, so that a value can be changed without writing the document again (every other byte, comments
/// and layout included, stays). It reads what the game flow files of the TRX games use: comments, trailing commas, unquoted names and strings in single or double quotes.
/// </summary>
internal sealed class Json5Scanner
{
    private readonly string _text;
    private int _position;

    private Json5Scanner(string text)
        => _text = text;

    /// <summary>
    /// Reads a document.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The root value, or <see langword="null"/> when the text is not a JSON5 value.</returns>
    public static Json5Node? Parse(string text)
    {
        var scanner = new Json5Scanner(text);

        try
        {
            scanner.SkipTrivia();

            Json5Node root = scanner.ReadValue();

            return root;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// Writes a string as the characters between the quotes of a string literal.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="quote">The quote of the literal.</param>
    /// <returns>The escaped characters.</returns>
    public static string Escape(string value, char quote)
    {
        var builder = new StringBuilder(value.Length + 2);

        foreach (char character in value)
        {
            if (character == '\\' || character == quote)
                builder.Append('\\');

            builder.Append(character);
        }

        return builder.ToString();
    }

    private Json5Node ReadValue()
    {
        if (_position >= _text.Length)
            throw new FormatException("The document ends where a value is expected.");

        return _text[_position] switch
        {
            '{' => ReadObject(),
            '[' => ReadArray(),
            '"' or '\'' => ReadString(),
            _ => ReadLiteral()
        };
    }

    private Json5Node ReadObject()
    {
        int start = _position;
        var members = new List<Json5Member>();

        _position++;

        SkipTrivia();

        while (true)
        {
            if (_position >= _text.Length)
                throw new FormatException("The object is not closed.");

            if (_text[_position] == '}')
            {
                _position++;

                break;
            }

            int memberStart = _position;
            string name = ReadName();

            SkipTrivia();

            if (_position >= _text.Length || _text[_position] != ':')
                throw new FormatException("A colon is expected after the name.");

            _position++;

            SkipTrivia();

            Json5Node value = ReadValue();
            int memberEnd = _position;

            SkipTrivia();

            if (_position < _text.Length && _text[_position] == ',')
            {
                _position++;
                memberEnd = _position;
            }

            members.Add(new Json5Member(name, memberStart, memberEnd, value));

            SkipTrivia();
        }

        var node = new Json5Node(Json5Kind.Object, start, _position);

        node.Members.AddRange(members);

        return node;
    }

    private Json5Node ReadArray()
    {
        int start = _position;
        var items = new List<Json5Node>();

        _position++;

        SkipTrivia();

        while (true)
        {
            if (_position >= _text.Length)
                throw new FormatException("The array is not closed.");

            if (_text[_position] == ']')
            {
                _position++;

                break;
            }

            items.Add(ReadValue());

            SkipTrivia();

            if (_position < _text.Length && _text[_position] == ',')
                _position++;

            SkipTrivia();
        }

        var node = new Json5Node(Json5Kind.Array, start, _position);

        node.Items.AddRange(items);

        return node;
    }

    private string ReadName()
    {
        if (_position < _text.Length && _text[_position] is '"' or '\'')
            return ReadString().Text;

        int start = _position;

        while (_position < _text.Length && (char.IsLetterOrDigit(_text[_position]) || _text[_position] is '_' or '$'))
            _position++;

        if (_position == start)
            throw new FormatException("A name is expected.");

        return _text[start.._position];
    }

    private Json5Node ReadString()
    {
        int start = _position;
        char quote = _text[_position++];
        var builder = new StringBuilder();

        while (true)
        {
            if (_position >= _text.Length)
                throw new FormatException("The string is not closed.");

            char character = _text[_position++];

            if (character == quote)
                break;

            if (character != '\\')
            {
                builder.Append(character);

                continue;
            }

            if (_position >= _text.Length)
                throw new FormatException("The string is not closed.");

            char escaped = _text[_position++];

            switch (escaped)
            {
                case 'n':
                    builder.Append('\n');
                    break;

                case 'r':
                    builder.Append('\r');
                    break;

                case 't':
                    builder.Append('\t');
                    break;

                case 'u' when _position + 4 <= _text.Length && int.TryParse(_text.AsSpan(_position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code):
                    builder.Append((char)code);
                    _position += 4;
                    break;

                default:
                    builder.Append(escaped);
                    break;
            }
        }

        return new Json5Node(Json5Kind.String, start, _position) { Text = builder.ToString(), Quote = quote };
    }

    private Json5Node ReadLiteral()
    {
        int start = _position;

        while (_position < _text.Length && !char.IsWhiteSpace(_text[_position]) && _text[_position] is not (',' or '}' or ']' or '/'))
            _position++;

        if (_position == start)
            throw new FormatException("A value is expected.");

        return new Json5Node(Json5Kind.Literal, start, _position) { Text = _text[start.._position] };
    }

    // White space and the two kinds of comments.
    private void SkipTrivia()
    {
        while (_position < _text.Length)
        {
            char character = _text[_position];

            if (char.IsWhiteSpace(character))
            {
                _position++;
            }
            else if (character == '/' && _position + 1 < _text.Length && _text[_position + 1] == '/')
            {
                while (_position < _text.Length && _text[_position] != '\n')
                    _position++;
            }
            else if (character == '/' && _position + 1 < _text.Length && _text[_position + 1] == '*')
            {
                int end = _text.IndexOf("*/", _position + 2, StringComparison.Ordinal);

                _position = end < 0 ? _text.Length : end + 2;
            }
            else
            {
                break;
            }
        }
    }
}
