using System.Numerics;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Rendering;

/// <summary>
/// Draws a scene into a picture instead of a window. It takes no part in what a view keeps on the device, so a picture leaves the views alone and shows the level as it is.
/// </summary>
public static class LevelPictureRenderer
{
    // The memory of a larger picture would be more than some graphics cards have for smooth edges.
    private const int MaxSmoothPixels = 2048 * 2048;

    /// <summary>Draws a picture in the size of the scene.</summary>
    /// <param name="device">The graphics device of the thread that calls, on which no frame is being drawn.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="rooms">The rooms to draw, from the farthest to the nearest.</param>
    /// <param name="background">The color behind the rooms.</param>
    /// <param name="safeMode">Whether the textures of the level are packed into a small atlas.</param>
    /// <param name="antialias">Whether the edges are smooth, where the picture is not too large for it.</param>
    /// <returns>The picture, without anything see-through.</returns>
    public static ExtensionPicture Draw(IRhiDevice device, RenderScene scene, Room[] rooms, Vector4 background, bool safeMode, bool antialias)
    {
        (int width, int height) = (scene.ViewportSize.Width, scene.ViewportSize.Height);
        byte[] pixels;

        using (var renderer = new LevelRenderer(device, new WadSceneGeometry(), safeMode) { FinishesObjectLight = true })
        using (var surface = new OffscreenSurface(device, width, height, antialias && width * height <= MaxSmoothPixels))
            pixels = surface.Draw(background, commands => renderer.RenderFrame(commands, scene, rooms));

        // From blue, green and red to red, green and blue. The alpha of the target tells nothing.
        for (int i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 2], pixels[i + 3]) = (pixels[i + 2], pixels[i], byte.MaxValue);

        return new ExtensionPicture(width, height, pixels);
    }
}
