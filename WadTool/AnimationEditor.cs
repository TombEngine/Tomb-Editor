#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Editors;
using WadTool.Notifications;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool
{
    public enum AnimTransformMode
    {
        Simple,         // Brutally overwrite all properties for all frames
        Smooth,         // Smootherstep interpolation
        SmoothReverse,
        Linear,         // Do simple linear interpolation, a-la WadMerger
        LinearReverse,
        Symmetric,      // Nifty symmetric smoothstep interpolation
        SymmetricLinear // Linear symmetric interpolation
    }

    public class AnimationEditor
    {
        /// <summary>Gets the animations as they are edited. The moveable gets them with <see cref="SaveChanges"/>.</summary>
        public List<AnimationNode> Animations { get; }

        /// <summary>Gets or sets the animation that is edited, or <see langword="null"/> when there is none.</summary>
        public AnimationNode CurrentAnim { get; set; }

        /// <summary>Gets or sets the index of the key frame at the cursor.</summary>
        public int CurrentFrameIndex { get; set; }

        /// <summary>Gets or sets the first and the last selected key frame. Both are -1 without a selection.</summary>
        public VectorInt2 Selection { get; set; }

        // The editor session of the window: the moveable of its target, its undo stack and its messenger
        public EditorSession Session { get; }
        public WadToolUndoManager UndoManager { get; }

        /// <summary>Gets the edit that goes on, whose next changes belong to the undo step of its first one.</summary>
        public ContinuedEdit Edit { get; }

        public IMessenger Messenger { get; }
        public IReferenceLevelService ReferenceLevel { get; }
        public Configuration Configuration { get; }
        public Wad2 Wad { get; private set; }
        public WadMoveable Moveable { get; private set; }

        /// <summary>Gets or sets how a transform goes on over the selected key frames.</summary>
        public AnimTransformMode TransformMode { get; set; }

        // The notifications of the window of the editor, which shows what the checks find
        private readonly INotificationService _notifications;

        // Internal state, used for transform functions
        private List<Vector3> _backupRot = new List<Vector3>();
        private List<Quaternion> _backupQuat = new List<Quaternion>();
        private List<Vector3> _backupPos = new List<Vector3>();
        private Vector3 _initialPos;
        private Vector3 _initialRot;
        private Quaternion _initialQuat;

        // The values from before a transform belong to the key frames that were selected then
        private object TransformSubject => (nameof(UpdateTransform), CurrentFrameIndex, Selection);

        // Helpers
        public bool IsTransforming => Edit.Is(TransformSubject);
        public bool SelectionIsEmpty => Selection.X == -1 || Selection.Y == -1;
        public bool ValidAnimationAndFrames => CurrentAnim is not null && CurrentAnim.DirectXAnimation.KeyFrames.Count > 0;

        public int GetRealNumberOfFrames(int animNumber = -1)
        {
            if (animNumber < 0)
            {
                if (CurrentAnim is null) return 0;
                animNumber = CurrentAnim.Index;
            }

            if (Animations.Count <= animNumber)
                return -1;
            else
                return Animations[animNumber].WadAnimation.GetRealNumberOfFrames(Animations[animNumber].DirectXAnimation.KeyFrames.Count);
        }

        public int GetRealFrameNumber(int keyFrameNumber = -1, int animNumber = -1)
        {
            if (CurrentAnim is null) return 0;

            if (animNumber < 0) animNumber = CurrentAnim.Index;
            if (keyFrameNumber < 0) keyFrameNumber = CurrentFrameIndex;

            if (Animations.Count <= animNumber)
                return -1;
            else
                return Animations[animNumber].WadAnimation.FrameRate * keyFrameNumber;
        }

        public KeyFrame CurrentKeyFrame
        {
            get
            {
                if (CurrentAnim is null || CurrentAnim.DirectXAnimation.KeyFrames.Count <= 0)
                    return null;

                if (CurrentFrameIndex >= CurrentAnim.DirectXAnimation.KeyFrames.Count)
                    CurrentFrameIndex = 0;
                return CurrentAnim.DirectXAnimation.KeyFrames[CurrentFrameIndex];
            }
        }

        public List<KeyFrame> ActiveFrames
        {
            get
            {
                if (SelectionIsEmpty)
                    return new List<KeyFrame>() { CurrentKeyFrame };
                else
                    return CurrentAnim.DirectXAnimation.KeyFrames.GetRange(Selection.X, Selection.Y - Selection.X + 1);
            }
        }

        public AnimationEditor(EditorSession session, Configuration configuration, IReferenceLevelService referenceLevel, INotificationService notifications, WadMoveableId idToEdit)
        {
            Session = session;
            UndoManager = WadToolUndoManager.Of(session);
            Edit = new ContinuedEdit(UndoManager);
            Messenger = session.Messenger;
            ReferenceLevel = referenceLevel;
            Configuration = configuration;
            _notifications = notifications;
            Wad = session.Target.Wad;
            Moveable = Wad.Moveables.ContainsKey(idToEdit) ? Wad.Moveables[idToEdit] : null;

            // NOTE: we work with a pair WadAnimation - Animation. All changes to animation data like name,
            // framerate, next animation, state changes... will be saved directly to WadAnimation.
            // All changes to keyframes will be instead stored directly in the renderer's Animation class.
            // While saving, WadAnimation and Animation will be combined and original animations will be overwritten.

            Animations = new List<AnimationNode>();
            for (int i = 0; i < Moveable.Animations.Count; i++)
            {
                var animation = Moveable.Animations[i].Clone(); ;
                Animations.Add(new AnimationNode(animation, Animation.FromWad2(Moveable.Bones, animation), i));
            }
        }

        public WadAnimation GetSavedAnimation(AnimationNode animation)
        {
            var wadAnim = animation.WadAnimation.Clone();

            // I need only to convert DX keyframes to Wad2 keyframes
            wadAnim.KeyFrames.Clear();
            wadAnim.KeyFrames.AddRange(animation.DirectXAnimation.KeyFrames.Select(static keyFrame => keyFrame.ToWad()));

            return wadAnim;
        }

        public bool CheckAnimationIntegrity(WadAnimation anim)
        {
            if (anim is null)
                return true;

            if (anim.StateChanges.Any(sc => sc.Dispatches.Any(d => d.NextAnimation >= Animations.Count)))
            {
                _notifications.Notify("Some state changes refer to non-existent animations.", PopupType.Warning);
                return false;
            }
            else if (anim.NextAnimation >= Animations.Count)
            {
                _notifications.Notify("Next animation field refers to non-existent animation.", PopupType.Warning);
                return false;
            }
            else if (anim.NextFrame > Animations[anim.NextAnimation].WadAnimation.GetRealNumberOfFrames())
            {
                _notifications.Notify("Next frame field refers to non-existent frame.", PopupType.Warning);
                return false;
            }

            return true;
        }

        public bool SaveChanges(IWindowOwner? owner = null)  // No owner - no confirmation!
        {
            if (owner is not null && UserDialogs.Show(owner, "Do you really want to save changes to animations?", "Save changes",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
                return false;

            // Clear the old animations
            Moveable.Animations.Clear();

            // Combine WadAnimation and Animation classes
            foreach (var animation in Animations)
                Moveable.Animations.Add(GetSavedAnimation(animation));

            Moveable.Version = DataVersion.GetNext();
            Session.Target.Document.MarkUnsaved();

            // The next edit is a change since this save, so it must not join the undo step from before it.
            Edit.End();
            return true;
        }

        private delegate Quaternion RotationStrategy(int index, float weight, bool evolve);

        private void UpdateTransform(int meshIndex, Vector3 newPos, RotationStrategy rotStrategy)
        {
            if (CurrentAnim is null || CurrentKeyFrame is null)
                return;

            // Backup everything and push undo on first occurrence of editing
            if (!IsTransforming)
            {
                _initialPos = CurrentKeyFrame.Translations[0];
                _initialRot = CurrentKeyFrame.Rotations[meshIndex];
                _initialQuat = CurrentKeyFrame.Quaternions[meshIndex];

                _backupPos.Clear();
                _backupRot.Clear();
                _backupQuat.Clear();

                ActiveFrames.ForEach(f =>
                {
                    _backupRot.Add(f.Rotations[meshIndex]);
                    _backupQuat.Add(f.Quaternions[meshIndex]);
                    _backupPos.Add(f.Translations[0]);
                });

                Edit.Push(TransformSubject, () => new AnimationUndoInstance(this, CurrentAnim));
            }

            // Calculate deltas for other frames processing
            var deltaPos = newPos - _initialPos;

            // Define animation properties
            bool evolve  = TransformMode != AnimTransformMode.Simple && ActiveFrames.Count > 1;
            bool smooth  = TransformMode == AnimTransformMode.Smooth || TransformMode == AnimTransformMode.SmoothReverse || TransformMode == AnimTransformMode.Symmetric;
            bool reverse = TransformMode == AnimTransformMode.LinearReverse || TransformMode == AnimTransformMode.SmoothReverse;
            bool loop    = TransformMode == AnimTransformMode.Symmetric || TransformMode == AnimTransformMode.SymmetricLinear;

            // Calculate evolution
            float frameCount = loop || reverse ? Selection.Y - Selection.X : CurrentFrameIndex - Selection.X;
            float currentStep = 0;

            int index = 0;
            foreach (var keyframe in ActiveFrames)
            {
                float midFrame = loop ? CurrentFrameIndex - Selection.X : (reverse ? CurrentFrameIndex : frameCount);
                float bias = (currentStep <= midFrame) ? (reverse ? 1.0f : currentStep / midFrame) : (frameCount - currentStep) / (frameCount - midFrame);

                // Single-pass smoothstep doesn't look organic on fast animations, hence we're using 2-pass smootherstep here.
                float weight = smooth ? (float)MathC.SmoothStep(0, 1, MathC.SmoothStep(0, 1, bias)) : bias;

                var translation = _backupPos[index] + deltaPos;

                if (evolve)
                    translation = Vector3.Lerp(_backupPos[index], translation, weight);

                if (float.IsNaN(translation.X)) translation.X = _backupPos[index].X;
                if (float.IsNaN(translation.Y)) translation.Y = _backupPos[index].Y;
                if (float.IsNaN(translation.Z)) translation.Z = _backupPos[index].Z;

                keyframe.Translations[0] = translation;
                keyframe.TranslationsMatrices[0] = Matrix4x4.CreateTranslation(translation);

                var finalQuat = rotStrategy(index, weight, evolve);
                finalQuat = Quaternion.Normalize(finalQuat);

                var euler = MathC.QuaternionToEuler(finalQuat);
                if (float.IsNaN(euler.X)) euler.X = _backupRot[index].X;
                if (float.IsNaN(euler.Y)) euler.Y = _backupRot[index].Y;
                if (float.IsNaN(euler.Z)) euler.Z = _backupRot[index].Z;

                keyframe.Quaternions[meshIndex] = finalQuat;
                keyframe.Rotations[meshIndex] = euler;

                index++;
                currentStep++;

                if (currentStep > frameCount)
                    currentStep = frameCount;
            }
        }

        public void UpdateTransform(int meshIndex, Vector3 newRot, Vector3 newPos)
        {
            Quaternion EulerStrategy(int index, float weight, bool evolve)
            {
                var deltaRot = newRot - _initialRot;
                var currRot = _backupRot[index] + deltaRot;

                if (!evolve)
                    return Quaternion.CreateFromYawPitchRoll(currRot.Y, currRot.X, currRot.Z);

                var src = Quaternion.CreateFromYawPitchRoll(_backupRot[index].Y, _backupRot[index].X, _backupRot[index].Z);
                var dst = Quaternion.CreateFromYawPitchRoll(currRot.Y, currRot.X, currRot.Z);

                if (Quaternion.Dot(src, dst) < 0)
                    src = Quaternion.Negate(src);

                return Quaternion.Lerp(src, dst, weight);
            }

            UpdateTransform(meshIndex, newPos, EulerStrategy);
        }

        public void UpdateTransform(int meshIndex, Quaternion targetQuat, Vector3 newPos)
        {
            Quaternion QuatStrategy(int index, float weight, bool evolve)
            {
                var deltaQuat = Quaternion.Inverse(_initialQuat) * targetQuat;
                var destQuat = _backupQuat[index] * deltaQuat;

                if (!evolve)
                    return destQuat;

                if (Quaternion.Dot(_backupQuat[index], destQuat) < 0)
                    destQuat = Quaternion.Negate(destQuat);

                return Quaternion.Slerp(_backupQuat[index], destQuat, weight);
            }

            UpdateTransform(meshIndex, newPos, QuatStrategy);
        }

        /// <summary>
        /// Replaces every anim command of every animation that matches <paramref name="oldCommand"/> (see
        /// <see cref="WadAnimCommand.DistinctiveEquals"/>, frames not considered) with its own clone of <paramref name="newCommand"/>.
        /// A frame-based command keeps the frame (<see cref="WadAnimCommand.Parameter1"/>) of the command that it replaces. This is the
        /// operation of the Replace button of the Replace anim commands dialog for all of its matches; the dialog itself replaces or
        /// deletes only the selected matches, so it has its own loop. The animations that change are pushed to the undo stack first and
        /// reported afterwards.
        /// </summary>
        /// <returns>The number of replaced commands.</returns>
        public int ReplaceAnimCommands(WadAnimCommand oldCommand, WadAnimCommand newCommand)
        {
            var changed = Animations
                .Where(anim => anim.WadAnimation.AnimCommands.Any(command => WadAnimCommand.DistinctiveEquals(command, oldCommand, false)))
                .ToList();

            if (changed.Count == 0)
                return 0;

            UndoManager.PushAnimationChanged(this, changed);

            int count = 0;

            foreach (var anim in changed)
            {
                var commands = anim.WadAnimation.AnimCommands;

                for (int i = 0; i < commands.Count; i++)
                {
                    if (!WadAnimCommand.DistinctiveEquals(commands[i], oldCommand, false))
                        continue;

                    var replacement = newCommand.Clone();

                    if (replacement.FrameBased && commands[i].FrameBased)
                        replacement.Parameter1 = commands[i].Parameter1;

                    commands[i] = replacement;
                    count++;
                }
            }

            foreach (var anim in changed)
                AnimationChanged(anim, false);

            return count;
        }

        /// <summary>Tells the parts of the editor, on the messenger of its session, that an animation changed and whether the list of animations selects it.</summary>
        public void AnimationChanged(AnimationNode animation, bool focus)
            => Messenger.Send(new AnimationChangedMessage(animation, focus));

        /// <summary>Tells the parts of the editor, on the messenger of its session, that the playback started or stopped.</summary>
        public void PlaybackToggled(bool playing, bool chained)
            => Messenger.Send(new PlaybackToggledMessage(playing, chained));
    }
}
