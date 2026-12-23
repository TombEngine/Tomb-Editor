#nullable enable

using Assimp;
using Assimp.Configs;

namespace TombLib.GeometryIO;

internal static class AssimpRuntime
{
    public static AssimpContext CreateContext()
    {
        var context = new AssimpContext();
        context.SetConfig(new NormalSmoothingAngleConfig(90.0f));
        return context;
    }
}
