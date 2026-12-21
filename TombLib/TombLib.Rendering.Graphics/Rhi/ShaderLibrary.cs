using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;

namespace TombLib.Rendering.Graphics.Rhi;

/// <summary>Shares embedded shader stages across devices and loads each format on first use.</summary>
public static class ShaderLibrary
{
    private static readonly ConcurrentDictionary<string, (ShaderBytecode Vs, ShaderBytecode Ps)> s_programs = new(StringComparer.Ordinal);

    public static (ShaderBytecode Vs, ShaderBytecode Ps) Load(string name)
    {
        return s_programs.GetOrAdd(name, static key => (
            LoadStage(key, ShaderStage.Vertex, "vs"),
            LoadStage(key, ShaderStage.Fragment, "ps")));
    }

    private static ShaderBytecode LoadStage(string name, ShaderStage stage, string suffix)
    {
        string prefix = $"Shaders.{name}.{suffix}.";
        return new ShaderBytecode(stage,
            new Lazy<byte[]>(() => Read(prefix + "dxbc")),
            new Lazy<byte[]>(() => Read(prefix + "spv")),
            new Lazy<string>(() => Encoding.UTF8.GetString(Read(prefix + "glsl"))),
            $"{suffix}_main");
    }

    private static byte[] Read(string resource)
    {
        using var stream = typeof(ShaderLibrary).Assembly.GetManifestResourceStream(resource)
            ?? throw new FileNotFoundException($"Missing shader resource {resource}.", resource);

        var bytes = GC.AllocateUninitializedArray<byte>(checked((int)stream.Length));
        stream.ReadExactly(bytes);
        return bytes;
    }
}
