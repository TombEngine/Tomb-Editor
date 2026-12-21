#nullable enable

namespace TombLib.Wad.MeshEditing;

/// <summary>The four slots of a vertex weight as a value: in each, the index of a bone and how much the bone moves the vertex (zero to one).</summary>
public readonly record struct MeshVertexWeight(int Bone0, float Weight0, int Bone1, float Weight1, int Bone2, float Weight2, int Bone3, float Weight3)
{
    /// <summary>Reads the slots of the weight of a vertex.</summary>
    /// <param name="weight">The weight of the vertex.</param>
    /// <returns>Its slots.</returns>
    public static MeshVertexWeight From(VertexWeight weight)
        => new(weight.Index[0], weight.Weight[0], weight.Index[1], weight.Weight[1], weight.Index[2], weight.Weight[2], weight.Index[3], weight.Weight[3]);

    /// <summary>Makes a new weight of a vertex with these slots, which shares nothing with the weight of another vertex.</summary>
    /// <returns>The weight.</returns>
    public VertexWeight ToVertexWeight()
    {
        var weight = new VertexWeight();
        weight.Index[0] = Bone0;
        weight.Index[1] = Bone1;
        weight.Index[2] = Bone2;
        weight.Index[3] = Bone3;
        weight.Weight[0] = Weight0;
        weight.Weight[1] = Weight1;
        weight.Weight[2] = Weight2;
        weight.Weight[3] = Weight3;
        return weight;
    }
}
