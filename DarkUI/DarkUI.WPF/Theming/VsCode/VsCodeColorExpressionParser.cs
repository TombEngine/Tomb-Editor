using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Media;

namespace DarkUI.WPF.Theming.VsCode;

/// <summary>
/// Parses the expression grammar of vscode-color-defaults.json into a <see cref="VsCodeColorExpression"/> tree.
/// </summary>
public sealed class VsCodeColorExpressionParser
{
    private readonly string _text;
    private int _position;

    private VsCodeColorExpressionParser(string text)
        => _text = text;

    /// <summary>
    /// Parses a complete expression.
    /// </summary>
    /// <exception cref="VsCodeColorParseException">The text is not a valid expression.</exception>
    public static VsCodeColorExpression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var parser = new VsCodeColorExpressionParser(text);
        var expression = parser.ParseExpression();

        parser.SkipWhitespace();

        if (parser._position != text.Length)
            throw parser.Error("Unexpected text after the expression");

        return expression;
    }

    private VsCodeColorExpression ParseExpression()
    {
        SkipWhitespace();

        if (_position >= _text.Length)
            throw Error("Unexpected end of the expression");

        return _text[_position] switch
        {
            '#' => ParseLiteral(),
            '@' => new VsCodeReferenceExpression(ParseReferenceId()),
            _ => ParseFunction()
        };
    }

    private VsCodeLiteralExpression ParseLiteral()
    {
        int start = _position;
        _position++;

        while (_position < _text.Length && Uri.IsHexDigit(_text[_position]))
            _position++;

        string digits = _text[(start + 1).._position];

        // Same shapes as VS Code's Color.Format.CSS.parseHex.
        if (digits.Length is not (3 or 4 or 6 or 8))
        {
            _position = start;
            throw Error("A colour literal needs 3, 4, 6 or 8 hex digits");
        }

        if (digits.Length <= 4)
        {
            Span<char> doubled = stackalloc char[digits.Length * 2];

            for (int i = 0; i < digits.Length; i++)
            {
                doubled[i * 2] = digits[i];
                doubled[i * 2 + 1] = digits[i];
            }

            digits = new string(doubled);
        }

        byte red = ParseByte(digits, 0);
        byte green = ParseByte(digits, 2);
        byte blue = ParseByte(digits, 4);
        byte alpha = digits.Length == 8 ? ParseByte(digits, 6) : (byte)255;

        return new VsCodeLiteralExpression(Color.FromArgb(alpha, red, green, blue));
    }

    private static byte ParseByte(string digits, int index)
        => byte.Parse(digits.AsSpan(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private string ParseReferenceId()
    {
        int start = _position;
        _position++;

        while (_position < _text.Length && IsIdentifierChar(_text[_position]))
            _position++;

        if (_position == start + 1)
            throw Error("A reference needs an identifier after @");

        return _text[(start + 1).._position];
    }

    private static bool IsIdentifierChar(char c)
        => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_';

    private VsCodeColorExpression ParseFunction()
    {
        int start = _position;

        while (_position < _text.Length && char.IsAsciiLetterOrDigit(_text[_position]))
            _position++;

        if (_position == start)
            throw Error("Expected a colour, a reference or a function name");

        string name = _text[start.._position];
        int nameEnd = _position;

        SkipWhitespace();

        if (_position >= _text.Length || _text[_position] != '(')
        {
            _position = nameEnd;
            throw Error($"Expected ( after the function name \"{name}\"");
        }

        _position++;

        var arguments = ParseArguments();

        switch (name)
        {
            case "transparent":
                Require(name, arguments, 2, start);
                return new VsCodeTransparentExpression(Expr(arguments, 0), Num(arguments, 1));

            case "withOpacity":
                Require(name, arguments, 2, start);
                return new VsCodeWithOpacityExpression(Expr(arguments, 0), Num(arguments, 1));

            case "lighten":
                Require(name, arguments, 2, start);
                return new VsCodeLightenExpression(Expr(arguments, 0), Num(arguments, 1));

            case "darken":
                Require(name, arguments, 2, start);
                return new VsCodeDarkenExpression(Expr(arguments, 0), Num(arguments, 1));

            case "opaque":
                Require(name, arguments, 2, start);
                return new VsCodeOpaqueExpression(Expr(arguments, 0), Expr(arguments, 1));

            case "mix":
                Require(name, arguments, 3, start);
                return new VsCodeMixExpression(Expr(arguments, 0), Expr(arguments, 1), Num(arguments, 2));

            case "lessProminent":
                Require(name, arguments, 4, start);
                return new VsCodeLessProminentExpression(Expr(arguments, 0), Expr(arguments, 1), Num(arguments, 2), Num(arguments, 3));

            case "ifDefinedThenElse":
                Require(name, arguments, 3, start);

                if (Expr(arguments, 0) is not VsCodeReferenceExpression condition)
                {
                    _position = start;
                    throw Error("The first argument of ifDefinedThenElse must be a reference");
                }

                return new VsCodeIfDefinedThenElseExpression(condition.Id, Expr(arguments, 1), Expr(arguments, 2));

            case "oneOf":
                if (arguments.Count == 0)
                {
                    _position = start;
                    throw Error("oneOf needs at least one argument");
                }

                var values = new List<VsCodeColorExpression>(arguments.Count);

                for (int i = 0; i < arguments.Count; i++)
                    values.Add(Expr(arguments, i));

                return new VsCodeOneOfExpression(values);

            default:
                _position = start;
                throw Error($"Unknown function \"{name}\"");
        }
    }

    // An argument is either an expression or a plain number.
    private List<(VsCodeColorExpression? Expression, double? Number, int Position)> ParseArguments()
    {
        var arguments = new List<(VsCodeColorExpression? Expression, double? Number, int Position)>();

        while (true)
        {
            SkipWhitespace();

            if (_position >= _text.Length)
                throw Error("Unexpected end of the expression, expected )");

            int position = _position;
            char c = _text[_position];

            if (char.IsAsciiDigit(c) || c is '-' or '+' or '.')
                arguments.Add((null, ParseNumber(), position));
            else
                arguments.Add((ParseExpression(), null, position));

            SkipWhitespace();

            if (_position >= _text.Length)
                throw Error("Unexpected end of the expression, expected )");

            if (_text[_position] == ',')
            {
                _position++;
                continue;
            }

            if (_text[_position] == ')')
            {
                _position++;
                return arguments;
            }

            throw Error("Expected , or )");
        }
    }

    private double ParseNumber()
    {
        int start = _position;

        while (_position < _text.Length && (char.IsAsciiDigit(_text[_position]) || _text[_position] is '-' or '+' or '.' or 'e' or 'E'))
            _position++;

        if (!double.TryParse(_text.AsSpan(start.._position), NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
        {
            _position = start;
            throw Error("Invalid number");
        }

        return number;
    }

    private void Require(string name, List<(VsCodeColorExpression? Expression, double? Number, int Position)> arguments, int count, int start)
    {
        if (arguments.Count == count)
            return;

        _position = start;
        throw Error($"{name} takes {count} arguments but {arguments.Count} were given");
    }

    private VsCodeColorExpression Expr(List<(VsCodeColorExpression? Expression, double? Number, int Position)> arguments, int index)
    {
        if (arguments[index].Expression is { } expression)
            return expression;

        _position = arguments[index].Position;
        throw Error("Expected a colour here, not a number");
    }

    private double Num(List<(VsCodeColorExpression? Expression, double? Number, int Position)> arguments, int index)
    {
        if (arguments[index].Number is { } number)
            return number;

        _position = arguments[index].Position;
        throw Error("Expected a number here, not a colour");
    }

    private void SkipWhitespace()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
            _position++;
    }

    private VsCodeColorParseException Error(string problem)
        => new(_text, _position, problem);
}
