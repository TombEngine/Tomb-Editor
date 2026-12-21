#nullable enable

using System.Runtime.InteropServices;

namespace TombLib.LevelData.Compilers.Geometry;

[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal struct PortalPlane
{
    public readonly int SlopeX;
    public readonly int SlopeZ;
    public readonly int Height;

    public int EvaluateHeight(int x, int z)
    {
        return Height + x * SlopeX + z * SlopeZ;
    }

    public PortalPlane(int ankerX, int ankerY, int ankerZ, int slopeX, int slopeZ)
    {
        SlopeX = slopeX;
        SlopeZ = slopeZ;
        Height = ankerY - ankerX * slopeX - ankerZ * slopeZ;
    }

    public static unsafe bool FastEquals(PortalPlane first, PortalPlane second)
    {
        return *(ulong*)&first == *(ulong*)&second;
    }
}
