using System.Collections.Generic;
using System.Windows.Media;

namespace DarkUI.WPF.Theming.VsCode;

/// <summary>
/// A node of the expression tree that a VS Code colour default is written in (see vscode-color-defaults.md for the grammar).
/// </summary>
public abstract record VsCodeColorExpression;

/// <summary>A literal colour, <c>#RRGGBB</c> or <c>#RRGGBBAA</c>.</summary>
public sealed record VsCodeLiteralExpression(Color Color) : VsCodeColorExpression;

/// <summary>A reference to another colour key, <c>@id</c>.</summary>
public sealed record VsCodeReferenceExpression(string Id) : VsCodeColorExpression;

/// <summary><c>transparent(value, factor)</c>: multiplies the alpha of the value by the factor.</summary>
public sealed record VsCodeTransparentExpression(VsCodeColorExpression Value, double Factor) : VsCodeColorExpression;

/// <summary><c>withOpacity(value, opacity)</c>: replaces the alpha of the value.</summary>
public sealed record VsCodeWithOpacityExpression(VsCodeColorExpression Value, double Opacity) : VsCodeColorExpression;

/// <summary><c>lighten(value, factor)</c>: raises the HSL lightness by lightness * factor.</summary>
public sealed record VsCodeLightenExpression(VsCodeColorExpression Value, double Factor) : VsCodeColorExpression;

/// <summary><c>darken(value, factor)</c>: lowers the HSL lightness by lightness * factor.</summary>
public sealed record VsCodeDarkenExpression(VsCodeColorExpression Value, double Factor) : VsCodeColorExpression;

/// <summary><c>opaque(value, background)</c>: composites the value over an opaque background.</summary>
public sealed record VsCodeOpaqueExpression(VsCodeColorExpression Value, VsCodeColorExpression Background) : VsCodeColorExpression;

/// <summary><c>mix(color, with, ratio)</c>: linear interpolation of all four channels from the colour to the other one.</summary>
public sealed record VsCodeMixExpression(VsCodeColorExpression Color, VsCodeColorExpression With, double Ratio) : VsCodeColorExpression;

/// <summary><c>oneOf(a, b, ...)</c>: the first candidate that resolves to a colour.</summary>
public sealed record VsCodeOneOfExpression(IReadOnlyList<VsCodeColorExpression> Values) : VsCodeColorExpression;

/// <summary><c>ifDefinedThenElse(@id, then, else)</c>: depends on whether the theme itself defines the key.</summary>
public sealed record VsCodeIfDefinedThenElseExpression(string Id, VsCodeColorExpression Then, VsCodeColorExpression Else) : VsCodeColorExpression;

/// <summary><c>lessProminent(value, background, factor, transparency)</c>: a lighter or darker, more transparent variant of the value.</summary>
public sealed record VsCodeLessProminentExpression(
    VsCodeColorExpression Value, VsCodeColorExpression Background, double Factor, double Transparency) : VsCodeColorExpression;
