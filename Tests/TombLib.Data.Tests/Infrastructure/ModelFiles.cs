#nullable enable

using System.Globalization;
using System.Text;
using TestSupport;
using TombLib.Utils;

namespace TombLib.Data.Tests.Infrastructure;

/// <summary>Writes small 3D models with their pictures to a folder, for the tests that import them.</summary>
internal static class ModelFiles
{
    /// <summary>The names of the bones of <see cref="WriteSkinned"/>, in the order in which the importer numbers them.</summary>
    public static readonly string[] BoneNames = ["Bone_1", "Bone_2", "Bone_3", "Bone_10", "Bone_11"];

    // Three meshes whose names sort by their numbers, faces with three and four corners, a corner whose two faces show other parts of the picture, one material for each kind of face and one
    // without a picture.
    private const string PartsObject =
        """
        mtllib parts.mtl
        v 0 0 0 1 0 0
        v 256 0 0 0 1 0
        v 256 256 0 0 0 1
        v 0 256 0 1 1 1
        v 512 0 16 0.5 0.5 0.5
        v 512 256 16 0.25 0.5 0.75
        v 0 0 256 0 0 0
        v 256 0 256 1 0.5 0
        vt 0 0
        vt 1 0
        vt 1 1
        vt 0 1
        vt 0.25 0.5
        vt 1.5 0.25
        vn 0 0 1
        vn 0 1 0
        vn 0.6 0 0.8
        o Part_10
        usemtl Plain
        f 1/1/1 2/2/1 3/3/1 4/4/1
        f 2/1/1 5/2/3 6/3/3 3/4/1
        o Part_2
        usemtl TeOpDS_Wood
        f 1/1/2 2/2/2 8/3/2
        f 1/1/2 8/5/2 7/6/2
        usemtl TeBl_Glass
        f 2/1/3 5/2/3 6/3/3 3/4/3
        o Part_1
        usemtl TeBlDS_Light
        f 1/1/1 2/2/1 3/3/1
        o Bare
        usemtl WithoutPicture
        f 1/1/1 2/2/1 3/3/1
        """;

    private const string PartsMaterials =
        """
        newmtl Plain
        Ns 500
        map_Kd first.png
        newmtl TeOpDS_Wood
        map_Kd second.png
        newmtl TeBl_Glass
        map_Kd first.png
        newmtl TeBlDS_Light
        map_Kd second.png
        newmtl WithoutPicture
        Kd 1 0 0
        """;

    /// <summary>Writes a model of several meshes and materials.</summary>
    /// <param name="folder">The folder of the files.</param>
    /// <returns>The path of the model.</returns>
    public static string WriteParts(string folder)
    {
        WritePictures(folder);
        File.WriteAllText(Path.Combine(folder, "parts.mtl"), PartsMaterials);

        return Write(folder, "parts.obj", PartsObject);
    }

    /// <summary>
    /// Writes a model of three bones: one of a square and a triangle, one with two materials, of which the second has the first name of all, and one with a square and a triangle in each of its two
    /// materials.
    /// </summary>
    /// <param name="folder">The folder of the files.</param>
    /// <returns>The path of the model.</returns>
    public static string WriteBones(string folder)
    {
        WritePictures(folder);
        File.WriteAllText(Path.Combine(folder, "bones.mtl"), "newmtl Skin\nmap_Kd first.png\nnewmtl A_Glass\nmap_Kd second.png\n");

        return Write(folder, "bones.obj",
            """
            mtllib bones.mtl
            v 0 0 0
            v 64 0 0
            v 64 64 0
            v 0 64 0
            v 32 96 0
            vt 0 0
            vt 1 0
            vt 1 1
            vt 0 1
            vn 0 0 1
            o Bone_1
            usemtl Skin
            f 1/1/1 2/2/1 3/3/1 4/4/1
            f 4/1/1 3/2/1 5/3/1
            o Bone_2
            usemtl Skin
            f 1/1/1 2/2/1 3/3/1
            usemtl A_Glass
            f 1/1/1 3/2/1 4/3/1
            f 4/1/1 3/2/1 5/3/1
            o Bone_10
            usemtl Skin
            f 1/1/1 2/2/1 3/3/1 4/4/1
            f 4/1/1 3/2/1 5/3/1
            usemtl A_Glass
            f 4/1/1 3/2/1 2/3/1 1/4/1
            f 5/1/1 3/2/1 4/3/1
            """);
    }

    /// <summary>Writes a square of two triangles with a material each, of which only one has colors at its vertices.</summary>
    /// <param name="folder">The folder of the files.</param>
    /// <param name="isFirstColored">Which of the two has the colors.</param>
    /// <returns>The path of the model.</returns>
    public static string WriteHalfColored(string folder, bool isFirstColored)
    {
        float[] numbers = [0, 0, 0, 64, 0, 0, 64, 64, 0, 0, 0, 0, 64, 64, 0, 0, 64, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0];
        string bytes = Convert.ToBase64String(numbers.SelectMany(BitConverter.GetBytes).ToArray());

        string Part(int positions, bool isColored)
            => $$"""{"attributes":{"POSITION":{{positions}}{{(isColored ? ",\"COLOR_0\":2" : string.Empty)}}},"material":{{positions}}}""";

        string accessors = string.Join(',', new[] { 0, 36, 72 }.Select(static offset =>
            $$"""{"bufferView":0,"byteOffset":{{offset}},"componentType":5126,"count":3,"type":"VEC3","min":[0,0,0],"max":[64,64,0]}"""));

        return Write(folder, "square.gltf",
            $$"""
            {"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0,"name":"Square"}],
            "meshes":[{"name":"Square","primitives":[{{Part(0, isFirstColored)}},{{Part(1, !isFirstColored)}}]}],
            "materials":[{"name":"First"},{"name":"Second"}],
            "accessors":[{{accessors}}],
            "bufferViews":[{"buffer":0,"byteLength":108}],
            "buffers":[{"byteLength":108,"uri":"data:application/octet-stream;base64,{{bytes}}"}]}
            """);
    }

    /// <summary>
    /// Writes a model in which many vertices lie at the same place: a wall of squares that each show the whole picture, folded so that some of the doubled ones differ in the normal or in the color,
    /// and some lie on both sides of zero by less than the importer keeps.
    /// </summary>
    /// <param name="folder">The folder of the files.</param>
    /// <returns>The path of the model.</returns>
    public static string WriteDoubledVertices(string folder)
    {
        const int size = 7;

        WritePictures(folder);
        File.WriteAllText(Path.Combine(folder, "wall.mtl"), "newmtl First\nmap_Kd first.png\nnewmtl Second\nmap_Kd second.png\n");

        var text = new StringBuilder("mtllib wall.mtl\no Wall\nvt 0 0\nvt 1 0\nvt 1 1\nvt 0 1\nvt 0.5 0.5\nvn 0 0 1\nvn 0 0.6 0.8\nvn 0.6 0 0.8\n");

        for (int face = 0; face < size * size; face++)
        {
            int x = face % size;
            int y = face / size;

            for (int corner = 0; corner < 4; corner++)
            {
                int cornerX = x + (corner is 1 or 2 ? 1 : 0);
                int cornerY = y + (corner >= 2 ? 1 : 0);
                string depth = (face % 3) switch { 0 => "0.0001", 1 => "-0.0001", _ => "0" };
                string color = face % 5 == 4 ? "0.25 0.5 0.75" : "0.5 0.5 0.5";

                text.Append(CultureInfo.InvariantCulture, $"v {cornerX * 64} {cornerY * 64} {depth} {color}\n");
            }
        }

        foreach (string material in new[] { "First", "Second" })
        {
            text.Append(CultureInfo.InvariantCulture, $"usemtl {material}\n");

            for (int face = material == "First" ? 0 : 1; face < size * size; face += 2)
            {
                int first = face * 4 + 1;
                int normal = face % 7 == 6 ? 2 : face % 11 == 10 ? 3 : 1;

                text.Append(face % 4 == 3
                    ? string.Create(CultureInfo.InvariantCulture, $"f {first}/1/{normal} {first + 1}/2/{normal} {first + 2}/5/{normal}\n")
                    : string.Create(CultureInfo.InvariantCulture, $"f {first}/1/{normal} {first + 1}/2/{normal} {first + 2}/3/{normal} {first + 3}/4/{normal}\n"));
            }
        }

        return Write(folder, "wall.obj", text.ToString());
    }

    /// <summary>Writes a square with a skin of five bones, and if there are seven vertices, a triangle at the place of its first three corners with another part of the picture.</summary>
    /// <param name="folder">The folder of the files.</param>
    /// <param name="weights">How strongly each vertex follows each bone of <see cref="BoneNames"/>, for the four or seven vertices.</param>
    /// <returns>The path of the model.</returns>
    public static string WriteSkinned(string folder, float[][] weights)
    {
        WritePictures(folder);

        static string Numbers(IEnumerable<float> numbers)
            => string.Join(' ', numbers.Select(static number => number.ToString("0.######", CultureInfo.InvariantCulture)));

        // Only what a bone holds is in the file, as programs write it.
        var held = weights.Select(static vertex => Enumerable.Range(0, vertex.Length).Where(bone => vertex[bone] > 0.0f).ToList()).ToList();
        var all = held.SelectMany((bones, vertex) => bones.Select(bone => (Bone: bone, Weight: weights[vertex][bone]))).ToList();

        bool hasTriangle = weights.Length > 4;
        string positions = "0 0 0 64 0 0 64 64 0 0 64 0" + (hasTriangle ? " 0 0 0 64 0 0 64 64 0" : string.Empty);
        string bones = string.Concat(BoneNames.Select(static name => $"""<node id="{name}" name="{name}" sid="{name}" type="JOINT"/>"""));

        return Write(folder, "skinned.dae",
            $"""
            <?xml version="1.0" encoding="utf-8"?>
            <COLLADA xmlns="http://www.collada.org/2005/11/COLLADASchema" version="1.4.1">
              <asset><unit name="meter" meter="1"/><up_axis>Y_UP</up_axis></asset>
              <library_images><image id="picture" name="picture"><init_from>first.png</init_from></image></library_images>
              <library_effects><effect id="effect"><profile_COMMON>
                <newparam sid="surface"><surface type="2D"><init_from>picture</init_from></surface></newparam>
                <newparam sid="sampler"><sampler2D><source>surface</source></sampler2D></newparam>
                <technique sid="common"><lambert><diffuse><texture texture="sampler" texcoord="UVMap"/></diffuse></lambert></technique>
              </profile_COMMON></effect></library_effects>
              <library_materials><material id="material" name="Skin"><instance_effect url="#effect"/></material></library_materials>
              <library_geometries><geometry id="body" name="Body"><mesh>
                <source id="positions"><float_array id="positions-array" count="{weights.Length * 3}">{positions}</float_array>
                  <technique_common><accessor source="#positions-array" count="{weights.Length}" stride="3"><param name="X" type="float"/><param name="Y" type="float"/><param name="Z" type="float"/></accessor></technique_common></source>
                <source id="normals"><float_array id="normals-array" count="3">0 0 1</float_array>
                  <technique_common><accessor source="#normals-array" count="1" stride="3"><param name="X" type="float"/><param name="Y" type="float"/><param name="Z" type="float"/></accessor></technique_common></source>
                <source id="map"><float_array id="map-array" count="10">0 0 1 0 1 1 0 1 0.5 0.5</float_array>
                  <technique_common><accessor source="#map-array" count="5" stride="2"><param name="S" type="float"/><param name="T" type="float"/></accessor></technique_common></source>
                <vertices id="vertices"><input semantic="POSITION" source="#positions"/></vertices>
                <polylist material="material" count="{(hasTriangle ? 2 : 1)}">
                  <input semantic="VERTEX" source="#vertices" offset="0"/><input semantic="NORMAL" source="#normals" offset="1"/><input semantic="TEXCOORD" source="#map" offset="2" set="0"/>
                  <vcount>4{(hasTriangle ? " 3" : string.Empty)}</vcount><p>0 0 0 1 0 1 2 0 2 3 0 3{(hasTriangle ? " 4 0 1 5 0 2 6 0 4" : string.Empty)}</p></polylist>
              </mesh></geometry></library_geometries>
              <library_controllers><controller id="skin"><skin source="#body">
                <bind_shape_matrix>1 0 0 0 0 1 0 0 0 0 1 0 0 0 0 1</bind_shape_matrix>
                <source id="joints"><Name_array id="joints-array" count="{BoneNames.Length}">{string.Join(' ', BoneNames)}</Name_array>
                  <technique_common><accessor source="#joints-array" count="{BoneNames.Length}" stride="1"><param name="JOINT" type="name"/></accessor></technique_common></source>
                <source id="poses"><float_array id="poses-array" count="{BoneNames.Length * 16}">{string.Join(' ', BoneNames.Select(static _ => "1 0 0 0 0 1 0 0 0 0 1 0 0 0 0 1"))}</float_array>
                  <technique_common><accessor source="#poses-array" count="{BoneNames.Length}" stride="16"><param name="TRANSFORM" type="float4x4"/></accessor></technique_common></source>
                <source id="weights"><float_array id="weights-array" count="{all.Count}">{Numbers(all.Select(static entry => entry.Weight))}</float_array>
                  <technique_common><accessor source="#weights-array" count="{all.Count}" stride="1"><param name="WEIGHT" type="float"/></accessor></technique_common></source>
                <joints><input semantic="JOINT" source="#joints"/><input semantic="INV_BIND_MATRIX" source="#poses"/></joints>
                <vertex_weights count="{weights.Length}"><input semantic="JOINT" source="#joints" offset="0"/><input semantic="WEIGHT" source="#weights" offset="1"/>
                  <vcount>{string.Join(' ', held.Select(static bones => bones.Count))}</vcount><v>{string.Join(' ', all.Select(static (entry, index) => $"{entry.Bone} {index}"))}</v></vertex_weights>
              </skin></controller></library_controllers>
              <library_visual_scenes><visual_scene id="scene" name="scene">
                <node id="Armature" name="Armature" type="NODE">{bones}
                  <node id="Body" name="Body" type="NODE"><instance_controller url="#skin"><skeleton>#Bone_1</skeleton>
                    <bind_material><technique_common><instance_material symbol="material" target="#material"/></technique_common></bind_material></instance_controller></node>
                </node></visual_scene></library_visual_scenes>
              <scene><instance_visual_scene url="#scene"/></scene>
            </COLLADA>
            """);
    }

    /// <summary>
    /// Writes two meshes with an animation: the first one moves and turns, the second one turns, and a node without a mesh turns too.
    /// </summary>
    /// <param name="folder">The folder of the files.</param>
    /// <returns>The path of the model.</returns>
    public static string WriteAnimated(string folder)
    {
        static string Source(string id, string values, int stride, string parameters)
            => $"""
                <source id="{id}"><float_array id="{id}-array" count="{values.Split(' ').Length}">{values}</float_array>
                  <technique_common><accessor source="#{id}-array" count="{values.Split(' ').Length / stride}" stride="{stride}">{parameters}</accessor></technique_common></source>
                """;

        static string Channel(string node, string property, string values, int stride)
            => $"""
                <animation id="{node}-{stride}">
                  {Source($"{node}-{stride}-time", "0 0.5 1", 1, """<param name="TIME" type="float"/>""")}
                  {Source($"{node}-{stride}-value", values, stride, string.Concat(Enumerable.Repeat("""<param name="VALUE" type="float"/>""", stride)))}
                  <source id="{node}-{stride}-curve"><Name_array id="{node}-{stride}-curve-array" count="3">LINEAR LINEAR LINEAR</Name_array>
                    <technique_common><accessor source="#{node}-{stride}-curve-array" count="3" stride="1"><param name="INTERPOLATION" type="name"/></accessor></technique_common></source>
                  <sampler id="{node}-{stride}-sampler"><input semantic="INPUT" source="#{node}-{stride}-time"/><input semantic="OUTPUT" source="#{node}-{stride}-value"/>
                    <input semantic="INTERPOLATION" source="#{node}-{stride}-curve"/></sampler>
                  <channel source="#{node}-{stride}-sampler" target="{node}/{property}"/>
                </animation>
                """;

        static string Node(string name, string geometry)
            => $"""
                <node id="{name}" name="{name}" type="NODE"><translate sid="location">0 0 0</translate><rotate sid="turn">0 1 0 0</rotate>{geometry}</node>
                """;

        const string triangle = """<instance_geometry url="#shape"/>""";

        return Write(folder, "animated.dae",
            $"""
            <?xml version="1.0" encoding="utf-8"?>
            <COLLADA xmlns="http://www.collada.org/2005/11/COLLADASchema" version="1.4.1">
              <asset><unit name="meter" meter="1"/><up_axis>Y_UP</up_axis></asset>
              <library_geometries>
                <geometry id="shape" name="shape"><mesh>
                {Source("positions", "0 0 0 64 0 0 64 64 0", 3, """<param name="X" type="float"/><param name="Y" type="float"/><param name="Z" type="float"/>""")}
                <vertices id="vertices"><input semantic="POSITION" source="#positions"/></vertices>
                <triangles count="1"><input semantic="VERTEX" source="#vertices" offset="0"/><p>0 1 2</p></triangles></mesh></geometry>
              </library_geometries>
              <library_animations>
                {Channel("Part_1", "location", "0 0 0 10 20 30 20 40 60", 3)}
                {Channel("Part_1", "turn.ANGLE", "0 45 90", 1)}
                {Channel("Part_2", "turn.ANGLE", "0 -30 -60", 1)}
                {Channel("Lamp", "turn.ANGLE", "0 10 20", 1)}
              </library_animations>
              <library_visual_scenes><visual_scene id="scene" name="scene">
                {Node("Part_1", triangle)}{Node("Part_2", triangle)}{Node("Lamp", string.Empty)}
              </visual_scene></library_visual_scenes>
              <scene><instance_visual_scene url="#scene"/></scene>
            </COLLADA>
            """);
    }

    private static void WritePictures(string folder)
    {
        Save(WadFixture.GradientTexture(64, 32), "first.png");
        Save(WadFixture.GradientTexture(32, 32, 1), "second.png");

        void Save(Texture texture, string name)
            => texture.Image.SaveToFile(Path.Combine(folder, name));
    }

    private static string Write(string folder, string name, string text)
    {
        string path = Path.Combine(folder, name);
        File.WriteAllText(path, text);

        return path;
    }
}
