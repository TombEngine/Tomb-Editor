#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using WadTool.Features.Dialogs.AnimEditor.UndoSteps;
using WadTool.Notifications;
using WadTool.Operations;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Changes the list of animations. The numbers and the links of the other animations follow, and every change is one undo step.</summary>
internal sealed class AnimationListEdits
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly AnimationEditor _editor;
    private readonly AnimationListSelection _selection;

    /// <summary>Initializes a new instance of the <see cref="AnimationListEdits"/> class.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="selection">The selection of the list, which an undo step brings back.</param>
    public AnimationListEdits(AnimationEditor editor, AnimationListSelection selection)
    {
        _editor = editor;
        _selection = selection;
    }

    /// <summary>Adds an animation at the end of the list.</summary>
    /// <param name="animation">The animation, whose index is the next one.</param>
    public void Add(AnimationNode animation)
    {
        var change = new AnimationListChange(_editor, _selection);

        _editor.Animations.Add(animation);
        _ = change.Push();
    }

    /// <summary>Deletes animations.</summary>
    /// <param name="animations">The animations.</param>
    /// <returns><see langword="true"/> when one of them was in the list.</returns>
    public bool Delete(IReadOnlyList<AnimationNode> animations)
    {
        var change = new AnimationListChange(_editor, _selection);

        foreach (AnimationNode animation in animations.Where(_editor.Animations.Contains))
            Remove(animation);

        return change.Push();
    }

    /// <summary>Splits an animation. The second half comes to the end of the list, and the links to its frames go there.</summary>
    /// <param name="animation">The animation, which becomes the first half.</param>
    /// <param name="keyFrame">The index of the key frame at which it is split.</param>
    public void Split(AnimationNode animation, int keyFrame)
    {
        var change = new AnimationListChange(_editor, _selection);

        change.Keep(animation.Index);

        int secondIndex = _editor.Animations.Count;
        int cut = AnimationSplit.GetCut(animation.WadAnimation, keyFrame);

        animation.StoreKeyFrames();

        WadAnimation second = animation.WadAnimation.Clone();
        second.Name += AnimationSplit.SecondNameSuffix;

        animation.EditKeyFrames(first => AnimationSplit.Divide(first, keyFrame, second));
        _editor.Animations.Add(new AnimationNode(second, Animation.FromWad2(_editor.Moveable.Bones, second), secondIndex));

        foreach (AnimationNode node in _editor.Animations)
            _ = AnimationSplit.MoveLinks(node.WadAnimation, animation.Index, secondIndex, cut);

        _ = change.Push();
    }

    /// <summary>Puts the key frames of a file in place of those of an animation, which keeps everything else. The links to its frames follow.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="source">The animation of the file.</param>
    /// <param name="hasTiming">Whether the file has a frame rate, an end frame and collision boxes.</param>
    /// <returns>What else changed, in words for the user.</returns>
    public IReadOnlyList<string> ImportFrames(AnimationNode animation, WadAnimation source, bool hasTiming)
    {
        var change = new AnimationListChange(_editor, _selection);

        change.Keep(animation.Index);

        KeyFrameImportReport? report = null;
        bool linksMoved = false;

        animation.EditKeyFrames(edited => report = KeyFrameImport.Import(edited, source, hasTiming));

        foreach (AnimationNode node in _editor.Animations)
            linksMoved |= AnimationFrameLinks.MoveLinks(node.WadAnimation, animation.Index, report!.Map);

        _ = change.Push();

        return WadAnimationImport.Describe(report!, linksMoved);
    }

    /// <summary>Imports the numbered animation files of a folder in place of the animations with these numbers.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="notifications">Gets what the reader of the files finds.</param>
    /// <param name="askToFillSlots">Asks once, for the first file behind the end of the list, whether empty animations fill the slots before it. Without them the file is ignored.</param>
    /// <returns>The numbers of the animations that were imported, one for each file, and the number of the files that were ignored.</returns>
    public (IReadOnlyList<int> Imported, int ErrorCount) Import(string folder, INotificationService notifications, Func<bool> askToFillSlots)
    {
        var change = new AnimationListChange(_editor, _selection);
        List<int> imported = [];
        int errorCount = 0;
        bool? fillsSlots = null;

        foreach ((int number, string file) in WadAnimationFiles.FindNumbered(folder))
        {
            try
            {
                WadAnimation animation = AnimationFilePrompts.ImportXml(notifications, file) ?? throw new InvalidDataException("The animation file " + file + " could not be read.");

                if (animation.KeyFrames[0].Angles.Count != _editor.Moveable.Bones.Count)
                    throw new InvalidDataException("Incorrect amount of bones in animation imported from file " + file);

                if (_editor.Animations.Count <= number)
                {
                    fillsSlots ??= askToFillSlots();

                    if (!fillsSlots.Value)
                        throw new InvalidDataException("Animation index is out of range for animation file " + file);

                    while (_editor.Animations.Count <= number)
                        _editor.Animations.Add(new AnimationNode(new WadAnimation { Name = "Empty animation " + _editor.Animations.Count }, new Animation(), _editor.Animations.Count));
                }

                change.Keep(number);

                _editor.Animations[number].WadAnimation = animation;
                _editor.Animations[number].DirectXAnimation = Animation.FromWad2(_editor.Moveable.Bones, animation);
                imported.Add(number);
            }
            catch (Exception ex)
            {
                s_logger.Error(ex, "Batch import of animation file '{File}' failed.", file);
                errorCount++;
            }
        }

        _ = change.Push();

        return (imported, errorCount);
    }

    // Moves the numbers of the animations behind the removed one, also in the links to them.
    private void Remove(AnimationNode removed)
    {
        int index = _editor.Animations.IndexOf(removed);

        _editor.Animations.RemoveAt(index);

        foreach (AnimationNode node in _editor.Animations)
        {
            if (node.Index > index)
                node.Index--;

            WadAnimationEdits.MoveLinksDown(node.WadAnimation, index);
        }
    }
}
