#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Features.AnimatedTextures;
using WadTool.Documents;
using WadTool.Sessions;

namespace WadTool;

/// <summary>
/// What the animated texture editor of TombLib.WPF works on in WadTool: the animated texture sets of an open wad, the textures of its meshes and the textures that the user loaded.
/// The context is invalidated, which closes the editor with its edits kept, when the content of the wad changes or another wad (or none) takes its role. It follows the messenger of
/// WadTool for that until it is disposed.
/// </summary>
public sealed class WadToolAnimatedTexturesContext : IAnimatedTexturesContext, IDisposable
{
    private readonly WadSession _session;
    private readonly IMessenger _messenger;
    private readonly List<WadTexture> _userTextures;

    /// <summary>Initializes a new instance of the <see cref="WadToolAnimatedTexturesContext"/> class.</summary>
    /// <param name="session">The session of the wad whose sets the editor edits.</param>
    /// <param name="messenger">The messenger of WadTool, on which the changes of the wad and of its role are announced.</param>
    /// <param name="userTextures">The textures that the user loaded, which the editor offers besides those of the meshes.</param>
    public WadToolAnimatedTexturesContext(WadSession session, IMessenger messenger, List<WadTexture> userTextures)
    {
        _session = session;
        _messenger = messenger;
        _userTextures = userTextures;

        // Only a change of the wad or of the wad in its role invalidates the context; other changes do not, because invalidating on them caused serious problems in the texture
        // grid when a level was reloaded or textures were unloaded.
        messenger.Register<WadToolAnimatedTexturesContext, WadSessionChangedMessage>(this, static (context, message) =>
        {
            if (message.Previous == context._session)
                context.OnContextInvalidated();
        });
        messenger.Register<WadToolAnimatedTexturesContext, WadChangedMessage>(this, static (context, message) =>
        {
            if (message.Session == context._session)
                context.OnContextInvalidated();
        });
    }

    /// <inheritdoc/>
    public TextureArea SelectedTexture { get; set; }

    /// <inheritdoc/>
    public List<Texture> AvailableTextures => _session.Wad.MeshTexturesUnique
        .Where(x => x is not null)
        .Union(_userTextures)
        .Cast<Texture>()
        .Distinct()
        .ToList();

    /// <inheritdoc/>
    public Action OnAnimatedTexturesChanged { get; set; } = static () => { };

    /// <inheritdoc/>
    public Action OnContextInvalidated { get; set; } = static () => { };

    /// <inheritdoc/>
    public List<AnimatedTextureSet> AnimatedTextureSets => _session.Wad.AnimatedTextureSets;

    /// <inheritdoc/>
    public TRVersion.Game Version => _session.Wad.GameVersion;

    /// <summary>Stops following the messenger.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);
}
