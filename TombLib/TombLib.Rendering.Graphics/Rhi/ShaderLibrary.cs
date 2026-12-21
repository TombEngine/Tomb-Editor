using System;
using System.IO;

namespace TombLib.Rendering.Graphics.Rhi;

/// <summary>Loads embedded desktop shader stages compiled from the shared HLSL sources.</summary>
public static class ShaderLibrary
{
    public static (ShaderBytecode Vs, ShaderBytecode Ps) Load(string name)
    {
        return (LoadStage(name, ShaderStage.Vertex), LoadStage(name, ShaderStage.Fragment));
    }

    private static ShaderBytecode LoadStage(string name, ShaderStage stage)
    {
        string suffix = stage == ShaderStage.Vertex ? "vs" : "ps";
        byte[] Read(string extension)
        {
            string resource = $"Shaders.{name}.{suffix}.{extension}";
            using var stream = typeof(ShaderLibrary).Assembly.GetManifestResourceStream(resource)
                ?? throw new FileNotFoundException($"Missing shader resource {resource}.", resource);

            var bytes = GC.AllocateUninitializedArray<byte>(checked((int)stream.Length));
            stream.ReadExactly(bytes);
            return bytes;
        }

        return new ShaderBytecode(stage, Read("dxbc"), Read("spv"), Read("glsl"), $"{suffix}_main");
    }
}
