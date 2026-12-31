using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.Types;

namespace TestSupport;

/// <summary>
/// Reads the private state of a level compiler by reflection and writes it as text for the goldens of the compiled output: a value of a compiler
/// structure as one line of its fields, a list as a count and a checksum of the lines of its entries. A field, a method or a nested value that was renamed
/// fails with a message that says so, so the test follows the change instead of passing on stale names.
/// </summary>
/// <remarks>
/// Floats are written with four decimals (<see cref="Invariant.F"/>): the C runtimes of Windows and Linux can differ in the last bit of a sine or a power,
/// and the goldens that run on both platforms must not see that. The Windows goldens keep the exact bytes of the file.
/// </remarks>
public static class CompilerStateText
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int MaxDepth = 8;

    /// <summary>Gets a private or public field of a compiler object.</summary>
    /// <param name="owner">The object.</param>
    /// <param name="name">The name of the field.</param>
    public static object? Field(object owner, string name)
    {
        FieldInfo field = FindField(owner.GetType(), name)
            ?? throw new InvalidOperationException($"The field {name} of {owner.GetType().Name} was not found; the test has to follow the change.");

        return field.GetValue(owner);
    }

    /// <summary>Gets a private or public field of a compiler object that must hold a value.</summary>
    /// <param name="owner">The object.</param>
    /// <param name="name">The name of the field.</param>
    public static object RequiredField(object owner, string name)
        => Field(owner, name) ?? throw new InvalidOperationException($"The field {name} of {owner.GetType().Name} is empty.");

    /// <summary>Sets a private or public field of a compiler object, for a test that runs single steps of a compile.</summary>
    /// <param name="owner">The object.</param>
    /// <param name="name">The name of the field.</param>
    /// <param name="value">The value.</param>
    public static void SetField(object owner, string name, object? value)
    {
        FieldInfo field = FindField(owner.GetType(), name)
            ?? throw new InvalidOperationException($"The field {name} of {owner.GetType().Name} was not found; the test has to follow the change.");

        field.SetValue(owner, value);
    }

    /// <summary>Gets a public property of a compiler object.</summary>
    /// <param name="owner">The object.</param>
    /// <param name="name">The name of the property.</param>
    public static object? Property(object owner, string name)
    {
        PropertyInfo property = owner.GetType().GetProperty(name, AnyInstance)
            ?? throw new InvalidOperationException($"The property {name} of {owner.GetType().Name} was not found; the test has to follow the change.");

        return property.GetValue(owner);
    }

    /// <summary>Calls a private or public method of a compiler object and returns what it returns.</summary>
    /// <param name="owner">The object.</param>
    /// <param name="name">The name of the method.</param>
    /// <param name="arguments">The arguments.</param>
    public static object? Call(object owner, string name, params object[] arguments)
    {
        MethodInfo method = owner.GetType().GetMethod(name, AnyInstance)
            ?? throw new InvalidOperationException($"The method {name} of {owner.GetType().Name} was not found; the test has to follow the change.");

        try
        {
            return method.Invoke(owner, arguments);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
    }

    /// <summary>Writes what a writer method of the compiler writes into memory and returns the bytes.</summary>
    /// <param name="write">The writer method, called with a writer over a memory stream.</param>
    public static byte[] Written(Action<BinaryWriterEx> write)
    {
        using var stream = new MemoryStream();
        var writer = new BinaryWriterEx(stream);
        write(writer);
        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Gets the entries of a list, an array or another sequence field.</summary>
    /// <param name="value">The sequence.</param>
    public static IReadOnlyList<object?> Entries(object? value)
        => value switch
        {
            null => [],
            IEnumerable sequence when value is not string => sequence.Cast<object?>().ToList(),
            _ => throw new InvalidOperationException($"A {value.GetType().Name} is no sequence.")
        };

    /// <summary>Writes a sequence as its count and the checksum of the lines of its entries.</summary>
    /// <param name="value">The sequence.</param>
    public static string Summary(object? value)
        => TextChecksum.OfLines(Entries(value).Select(entry => Line(entry)));

    /// <summary>Writes the bytes of a section as their length and checksum.</summary>
    /// <param name="bytes">The bytes.</param>
    public static string Summary(byte[] bytes)
        => "bytes=" + Invariant.I(bytes.Length) + " fnv=" + TextChecksum.Of(bytes);

    /// <summary>Gets the fields of a compiler object with their values, in the order of their declaration (auto-properties by their names).</summary>
    /// <param name="value">The object.</param>
    /// <param name="skip">Names of fields to leave out (helper data that the compiler does not write).</param>
    public static IEnumerable<(string Name, object? Value)> Members(object value, params string[] skip)
        => Fields(value.GetType())
            .Select(field => (Name: DisplayName(field), Value: field.GetValue(value)))
            .Where(member => !skip.Contains(member.Name, StringComparer.Ordinal));

    /// <summary>
    /// Writes a value as one line: numbers, flags and enums as they are, floats with four decimals, a room by its name, a sequence in brackets, and a
    /// structure as its fields in the order of their declaration (auto-properties by their names). Types of the level model other than a room and a
    /// blend curve (which TombEngine writes as its points) are written by their type name only, because their state is not part of the compiled output.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="skip">Names of fields of the top value to leave out (helper data that the compiler does not write).</param>
    public static string Line(object? value, params string[] skip)
    {
        var text = new StringBuilder();
        Append(text, value, 0, [], skip);
        return text.ToString();
    }

    private static void Append(StringBuilder text, object? value, int depth, HashSet<object> path, string[] skip)
    {
        switch (value)
        {
            case null:
                text.Append("null");
                return;
            case string word:
                text.Append('"').Append(word).Append('"');
                return;
            case bool flag:
                text.Append(flag ? "true" : "false");
                return;
            case float number:
                text.Append(Invariant.F(number));
                return;
            case double number:
                text.Append(Invariant.F((float)number));
                return;
            case Enum named:
                text.Append(named.ToString());
                return;
            case Room room:
                text.Append("room ").Append(room.Name);
                return;
            case BezierCurve2 curve:
                // A blend curve of the level model that TombEngine writes as its four points, in the order of the file.
                text.Append("{Start=");
                Append(text, curve.Start, depth + 1, path, []);
                text.Append(" End=");
                Append(text, curve.End, depth + 1, path, []);
                text.Append(" StartHandle=");
                Append(text, curve.StartHandle, depth + 1, path, []);
                text.Append(" EndHandle=");
                Append(text, curve.EndHandle, depth + 1, path, []);
                text.Append('}');
                return;
            case IConvertible convertible when value.GetType().IsPrimitive || value is decimal:
                text.Append(convertible.ToString(CultureInfo.InvariantCulture));
                return;
        }

        Type type = value.GetType();

        if (depth >= MaxDepth)
        {
            text.Append('<').Append(type.Name).Append('>');
            return;
        }

        if (value is IEnumerable sequence)
        {
            text.Append('[');
            bool first = true;

            foreach (object? entry in sequence)
            {
                if (!first)
                    text.Append(", ");

                Append(text, entry, depth + 1, path, []);
                first = false;
            }

            text.Append(']');
            return;
        }

        if (!type.IsValueType && !IsCompilerType(type))
        {
            text.Append('<').Append(type.Name).Append('>');
            return;
        }

        if (!type.IsValueType && !path.Add(value))
        {
            text.Append("<cycle>");
            return;
        }

        text.Append('{');
        bool firstField = true;

        foreach (FieldInfo field in Fields(type))
        {
            string name = DisplayName(field);

            if (skip.Contains(name, StringComparer.Ordinal))
                continue;

            if (!firstField)
                text.Append(' ');

            text.Append(name).Append('=');
            Append(text, field.GetValue(value), depth + 1, path, []);
            firstField = false;
        }

        text.Append('}');

        if (!type.IsValueType)
            path.Remove(value);
    }

    // The instance fields of a type and its base types, the base type first, each in the order of declaration.
    private static IEnumerable<FieldInfo> Fields(Type type)
    {
        var chain = new List<Type>();

        for (Type? current = type; current is not null && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
            chain.Insert(0, current);

        return chain.SelectMany(declaring => declaring.GetFields(AnyInstance | BindingFlags.DeclaredOnly).OrderBy(field => field.MetadataToken));
    }

    private static FieldInfo? FindField(Type type, string name)
    {
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            FieldInfo? field = current.GetField(name, AnyInstance | BindingFlags.DeclaredOnly);

            if (field is not null)
                return field;
        }

        return null;
    }

    // An auto-property is stored in a field named <Name>k__BackingField; it is shown by the name of the property.
    private static string DisplayName(FieldInfo field)
    {
        string name = field.Name;

        if (name.StartsWith('<'))
        {
            int end = name.IndexOf('>', StringComparison.Ordinal);
            return end > 1 ? name[1..end] : name;
        }

        return name;
    }

    private static bool IsCompilerType(Type type)
        => type.Namespace?.StartsWith("TombLib.LevelData.Compilers", StringComparison.Ordinal) == true;
}
