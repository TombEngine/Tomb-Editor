#nullable enable

using Assimp;
using System;
using System.IO;
using System.Xml.Linq;

namespace TombLib.GeometryIO.Exporters
{
    public class Assimp : BaseGeometryExporter
    {
        public enum Exporter
        {
            Collada,
            GLTF2,
            X3d
        }

        private GetTextureDelegate _callback;
        private Exporter _exporter;

        public Assimp(IOGeometrySettings settings, Exporter exporter, GetTextureDelegate getTexturePathCallback)
            : base(settings, getTexturePathCallback)
        {
            _callback = getTexturePathCallback;
            _exporter = exporter;
        }

        public override bool ExportToFile(IOModel model, string filename)
        {
            var directory = Path.GetDirectoryName(filename) ?? string.Empty;

            // The file has a name of its own, because exports into the folder can run at the same time, and the user can have any file there.
            var tempFile = Path.Combine(directory, "_proxy-" + Guid.NewGuid().ToString("N") + ".obj");
            var tempMtlFile = Path.ChangeExtension(tempFile, ".mtl");
            bool isExported = false;

            try
            {
                var objExporter = new ObjExporter(_settings, _callback);
                var objData = objExporter.ExportToFile(model, tempFile);

                using var context = AssimpRuntime.CreateContext();
                Scene scene = context.ImportFile(tempFile,
                    PostProcessPreset.TargetRealTimeFast ^
                    PostProcessSteps.Triangulate);

                // The library names the scene after the file, and the name of the helper file is another one each time.
                scene.RootNode.Name = "_proxy.obj";

                switch (_exporter)
                {
                    case Exporter.Collada:
                        {
                            isExported = context.ExportFile(scene, filename, "collada");

                            if (!isExported)
                                break;

                            // Open up exported collada file and fix all texture filenames to relative
                            XDocument exported = XDocument.Load(filename);
                            foreach (var node in exported.DescendantNodes())
                                if (node is XElement)
                                {
                                    var element = (XElement)node;
                                    if (element.Name.LocalName == "init_from" && element.Value.EndsWith(".png"))
                                        element.Value = Path.GetFileName(element.Value);
                                }
                            exported.Save(filename);
                        }
                        break;

                    case Exporter.GLTF2:
                        isExported = context.ExportFile(scene, filename, "gltf2");
                        break;

                    case Exporter.X3d:
                        isExported = context.ExportFile(scene, filename, "x3d");
                        break;
                }
            }
            finally
            {
                File.Delete(tempFile);
                File.Delete(tempMtlFile);
            }

            // The other exporters throw as well when the file is read-only or in use.
            if (!isExported)
                throw new IOException("The file could not be written.");

            return true;
        }
    }
}
