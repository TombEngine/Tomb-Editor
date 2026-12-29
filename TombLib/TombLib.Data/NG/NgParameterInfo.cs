using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Triggers;
using TombLib.Utils;

namespace TombLib.NG
{
    public static class NgParameterInfo
    {
        // The condition and the flip effects whose target, timer or extra value is the number of an animated texture set
        private const ushort AnimationRangeCondition = 32;
        private const ushort AnimationRangeExtraFlipEffect = 94;
        private static readonly ushort[] _animationRangeTimerFlipEffects = [56, 57, 60];

        // The only target of a trigger that finishes the level, where the engine does not read its number
        private static readonly NgParameterRange _nextLevel = new(new SortedDictionary<ushort, TriggerParameterUshort> { [0] = new TriggerParameterUshort(0, "The next level") });

        // One list for all ranges of plain numbers, because two ranges are the same only when they share it
        private static readonly List<NgLinearParameter> _plainNumber = [new NgLinearParameter { Factor = 1 }];

        /// <summary>Gets the types that a trigger of a level can have.</summary>
        /// <param name="levelSettings">The settings of the level.</param>
        /// <param name="existing">The trigger as the level has it, when one is changed. It keeps a type that is not offered for a new trigger but still written.</param>
        /// <returns>The types.</returns>
        public static IEnumerable<TriggerType> GetTriggerTypeRange(LevelSettings levelSettings, TriggerInstance existing = null)
        {
            TriggerRules rules = levelSettings.Engine.Triggers;

            return existing is not null && rules.MisreadTypes.Contains(existing.TriggerType) ? rules.Types.Append(existing.TriggerType) : rules.Types;
        }

        /// <summary>Gets the target types that a trigger of a level can have.</summary>
        /// <param name="levelSettings">The settings of the level.</param>
        /// <param name="triggerType">The type of the trigger.</param>
        /// <param name="existing">The trigger as the level has it, when one is changed. It keeps a target type that is not offered for a new trigger but still written.</param>
        /// <returns>The target types.</returns>
        public static IEnumerable<TriggerTargetType> GetTargetTypeRange(LevelSettings levelSettings, TriggerType triggerType, TriggerInstance existing = null)
        {
            if (triggerType == TriggerType.ConditionNg)
                return [TriggerTargetType.ParameterNg];

            EngineSpec engine = levelSettings.Engine;
            bool hasFlybys = engine.Cameras.HasFlybys(levelSettings);

            IEnumerable<TriggerTargetType> offered = engine.Triggers.TargetTypes.Where(targetType => targetType != TriggerTargetType.FlyByCamera || hasFlybys);

            return existing is not null && engine.Triggers.IgnoredTargetTypes.Contains(existing.TargetType) ? offered.Append(existing.TargetType) : offered;
        }

        public static NgParameterRange ToParameterRange(this IEnumerable @this)
        {
            var sortedDictionary = new SortedDictionary<ushort, TriggerParameterUshort>();
            foreach (object value in @this)
                sortedDictionary.Add((ushort)value, new TriggerParameterUshort((ushort)value, value.ToString()));
            return new NgParameterRange(sortedDictionary);
        }

        /// <summary>Gets what the target of a trigger takes.</summary>
        /// <param name="levelSettings">The settings of the level.</param>
        /// <param name="triggerType">The type of the trigger.</param>
        /// <param name="targetType">The target type of the trigger.</param>
        /// <param name="timer">The timer of the trigger, which the range of a TRNG action or condition depends on.</param>
        /// <param name="plugin">The TRNG plugin of the trigger.</param>
        /// <param name="existing">The trigger as the level has it, when one is changed. It keeps a target that is not offered for a new trigger but still written.</param>
        /// <returns>The range.</returns>
        public static NgParameterRange GetTargetRange(LevelSettings levelSettings, TriggerType triggerType,
            TriggerTargetType targetType, ITriggerParameter timer, ITriggerParameter plugin, TriggerInstance existing = null)
        {
            string trgFilePath = TryGetTRGFilePath(levelSettings, plugin);
            TRGFile trgFile = trgFilePath is not null ? new TRGFile(trgFilePath) : null;
            bool isTombNextGeneration = trgFile is null;

            switch (triggerType)
            {
                case TriggerType.ConditionNg:
                    if (timer is not TriggerParameterUshort)
                        return new NgParameterRange(NgParameterKind.Empty);

                    if (isTombNextGeneration)
                    {
                        ushort condition = ((TriggerParameterUshort)timer).Key;
                        NgParameterRange conditionTarget = NgCatalog.Instance.ConditionTrigger.MainList.TryGetOrDefault(condition)?.Target ?? new NgParameterRange(NgParameterKind.Empty);
                        return condition == AnimationRangeCondition ? NameAnimationRanges(levelSettings, conditionTarget) : conditionTarget;
                    }
                    else
                        return trgFile.GetParameterRange(TriggerField.ConditionNg, ((TriggerParameterUshort)timer).Key, ListPrefix.ObjectToTrigger);

                default:
                    switch (targetType)
                    {
                        case TriggerTargetType.Object:
                            return new NgParameterRange(NgParameterKind.MoveablesInLevel);

                        case TriggerTargetType.Camera:
                            return new NgParameterRange(NgParameterKind.CamerasInLevel);

                        case TriggerTargetType.Sink:
                            return new NgParameterRange(NgParameterKind.SinksInLevel);

                        case TriggerTargetType.Target:
                            // Actually it is possible to not only target Target objects, but all movables.
                            // This is also useful: It makes sense to target egg a trap or an enemy.
                            return new NgParameterRange(NgParameterKind.MoveablesInLevel);

                        case TriggerTargetType.FlyByCamera:
                            return new NgParameterRange(NgParameterKind.FlybyCamerasInLevel);

                        case TriggerTargetType.FlipMap:
                        case TriggerTargetType.FlipOn:
                        case TriggerTargetType.FlipOff:
                            if (levelSettings.Engine.Triggers.MaxFlipMap is not { } maxFlipMap)
                                return new NgParameterRange(NgParameterKind.AnyNumber);

                            return WithNumberOf(Numbers(0, (ushort)maxFlipMap), maxFlipMap, existing is not null && existing.NamesFlipMap() ? existing.Target : null);

                        case TriggerTargetType.FinishLevel when levelSettings.Engine.Triggers.FinishesToNextLevelOnly:
                            return WithNumberOf(_nextLevel, 0, existing?.TargetType == TriggerTargetType.FinishLevel ? existing.Target : null);

                        case TriggerTargetType.FlipEffect:
                            if (levelSettings.Engine.Triggers.FlipEffects == FlipEffectSet.Extended)
                            {
                                if (isTombNextGeneration)
                                    return new NgParameterRange(NgCatalog.Instance.FlipEffectTrigger.MainList.DicSelect(e => (TriggerParameterUshort)e.Value));
                                else
                                    return trgFile.GetTriggerFieldSection(TriggerField.FlipEffect);
                            }
                            else if (levelSettings.Engine.Triggers.FlipEffects == FlipEffectSet.Tr4)
                                return new NgParameterRange(NgCatalog.Instance.FlipEffectTrigger.MainList
                                    .DicWhere(entry => entry.Value.Name.Contains("OldFlip"))
                                    .DicSelect(e => (TriggerParameterUshort)e.Value));
                            else
                                return new NgParameterRange(NgParameterKind.AnyNumber);

                        case TriggerTargetType.ActionNg:
                            if (timer is not TriggerParameterUshort)
                                return new NgParameterRange(NgParameterKind.Empty);

                            if (isTombNextGeneration)
                            {
                                NgTriggerSubtype actionSubtriggerType = NgCatalog.Instance.ActionTrigger.MainList.TryGetOrDefault(((TriggerParameterUshort)timer).Key);
                                return actionSubtriggerType?.Target ?? new NgParameterRange(NgParameterKind.Empty);
                            }
                            else
                                return trgFile.GetParameterRange(TriggerField.ActionNG, ((TriggerParameterUshort)timer).Key, ListPrefix.ObjectToTrigger);

                        case TriggerTargetType.TimerfieldNg:
                            return NgCatalog.Instance.TimerFieldTrigger;

                        case TriggerTargetType.VolumeEvent:
                            if (levelSettings.Engine.Triggers.TargetTypes.Contains(targetType))
                                return new NgParameterRange(NgParameterKind.VolumeEventSets);
                            else
                                return new NgParameterRange(NgParameterKind.AnyNumber);

                        case TriggerTargetType.GlobalEvent:
                            if (levelSettings.Engine.Triggers.TargetTypes.Contains(targetType))
                                return new NgParameterRange(NgParameterKind.GlobalEventSets);
                            else
                                return new NgParameterRange(NgParameterKind.AnyNumber);

                        default:
                            return new NgParameterRange(NgParameterKind.AnyNumber);
                    }
            }
        }

        public static NgParameterRange GetTimerRange(LevelSettings levelSettings, TriggerType triggerType,
            TriggerTargetType targetType, ITriggerParameter target, ITriggerParameter plugin)
        {
            string trgFilePath = TryGetTRGFilePath(levelSettings, plugin);
            TRGFile trgFile = trgFilePath is not null ? new TRGFile(trgFilePath) : null;
            bool isTombNextGeneration = trgFile is null;

            switch (triggerType)
            {
                case TriggerType.ConditionNg:
                    if (isTombNextGeneration)
                        return new NgParameterRange(NgCatalog.Instance.ConditionTrigger.MainList.DicSelect(e => (TriggerParameterUshort)e.Value));
                    else
                        return trgFile.GetTriggerFieldSection(TriggerField.ConditionNg);

                default:
                    switch (targetType)
                    {
                        case TriggerTargetType.FlipEffect:
                            if (target is not TriggerParameterUshort)
                                return new NgParameterRange(NgParameterKind.Empty);

                            if (levelSettings.Engine.Triggers.FlipEffects == FlipEffectSet.AnyNumber)
                                return new NgParameterRange(NgParameterKind.AnyNumber);

                            if (isTombNextGeneration)
                            {
                                ushort flipEffect = ((TriggerParameterUshort)target).Key;
                                NgParameterRange flipEffectTimer = NgCatalog.Instance.FlipEffectTrigger.MainList.TryGetOrDefault(flipEffect)?.Timer ?? new NgParameterRange(NgParameterKind.Empty);
                                return _animationRangeTimerFlipEffects.Contains(flipEffect) ? NameAnimationRanges(levelSettings, flipEffectTimer) : flipEffectTimer;
                            }
                            else
                                return trgFile.GetParameterRange(TriggerField.FlipEffect, ((TriggerParameterUshort)target).Key, ListPrefix.Timer);

                        case TriggerTargetType.ActionNg:
                            if (isTombNextGeneration)
                                return new NgParameterRange(NgCatalog.Instance.ActionTrigger.MainList.DicSelect(e => (TriggerParameterUshort)e.Value));
                            else
                                return trgFile.GetTriggerFieldSection(TriggerField.ActionNG);

                        case TriggerTargetType.TimerfieldNg:
                            return new NgParameterRange(NgParameterKind.Empty);

                        case TriggerTargetType.VolumeEvent:
                            return new NgParameterRange(NgParameterKind.VolumeEventTypes);

                        case TriggerTargetType.GlobalEvent:
                            return new NgParameterRange(NgParameterKind.GlobalEventTypes);

                        default:
                            return new NgParameterRange(NgParameterKind.AnyNumber);
                    }
            }
        }

        public static NgParameterRange GetExtraRange(LevelSettings levelSettings, TriggerType triggerType,
            TriggerTargetType targetType, ITriggerParameter target, ITriggerParameter timer, ITriggerParameter plugin,
            out bool isButtons)
        {
            isButtons = false;

            if (!levelSettings.Engine.Triggers.HasExtraValue)
                return new NgParameterRange(NgParameterKind.Empty);

            string trgFilePath = TryGetTRGFilePath(levelSettings, plugin);
            TRGFile trgFile = trgFilePath is not null ? new TRGFile(trgFilePath) : null;
            bool isTombNextGeneration = trgFile is null;

            switch (triggerType)
            {
                case TriggerType.ConditionNg:
                    if (timer is not TriggerParameterUshort)
                        return new NgParameterRange(NgParameterKind.Empty);

                    if (isTombNextGeneration)
                    {
                        NgTriggerSubtype conditionSubtriggerType = NgCatalog.Instance.ConditionTrigger.MainList.TryGetOrDefault(((TriggerParameterUshort)timer).Key);
                        return conditionSubtriggerType?.Extra ?? new NgParameterRange(NgParameterKind.Empty);
                    }
                    else
                        return trgFile.GetParameterRange(TriggerField.ConditionNg, ((TriggerParameterUshort)timer).Key, ListPrefix.Extra, out isButtons);

                default:
                    switch (targetType)
                    {
                        case TriggerTargetType.FlipEffect:
                            if (target is not TriggerParameterUshort)
                                return new NgParameterRange(NgParameterKind.Empty);

                            if (isTombNextGeneration)
                            {
                                NgTriggerSubtype flipEffectSubtriggerType = NgCatalog.Instance.FlipEffectTrigger.MainList.TryGetOrDefault(((TriggerParameterUshort)target).Key);
                                NgParameterRange flipEffectExtra = flipEffectSubtriggerType?.Extra ?? new NgParameterRange(NgParameterKind.Empty);

                                if (((TriggerParameterUshort)target).Key == AnimationRangeExtraFlipEffect)
                                    return NameAnimationRanges(levelSettings, flipEffectExtra);

                                // The engine finds only the slots that fit into the extra value.
                                return flipEffectExtra.Kind == NgParameterKind.WadSlots ? new NgParameterRange(NgParameterKind.LowWadSlots) : flipEffectExtra;
                            }
                            else
                                return trgFile.GetParameterRange(TriggerField.FlipEffect, ((TriggerParameterUshort)target).Key, ListPrefix.Extra, out isButtons);

                        case TriggerTargetType.ActionNg:
                            if (timer is not TriggerParameterUshort)
                                return new NgParameterRange(NgParameterKind.Empty);

                            if (isTombNextGeneration)
                            {
                                NgTriggerSubtype actionSubtriggerType = NgCatalog.Instance.ActionTrigger.MainList.TryGetOrDefault(((TriggerParameterUshort)timer).Key);
                                return actionSubtriggerType?.Extra ?? new NgParameterRange(NgParameterKind.Empty);
                            }
                            else
                                return trgFile.GetParameterRange(TriggerField.ActionNG, ((TriggerParameterUshort)timer).Key, ListPrefix.Extra, out isButtons);

                        default:
                            return new NgParameterRange(NgParameterKind.Empty);
                    }
            }
        }

        // The numbers that are offered, and behind them a higher one that a trigger already has
        private static NgParameterRange WithNumberOf(NgParameterRange offered, int highest, ITriggerParameter existing)
            => existing is TriggerParameterUshort number && number.Key > highest ? new NgParameterRange([offered, Numbers(number.Key, number.Key)]) : offered;

        private static NgParameterRange Numbers(ushort first, ushort last)
            => new(new NgLinearModel { Parameters = _plainNumber, Start = first, EndInclusive = last });

        private static NgParameterRange NameAnimationRanges(LevelSettings levelSettings, NgParameterRange range)
            => levelSettings.Engine.Triggers.FlipEffects == FlipEffectSet.Extended ? range.AsAnimationRanges() : range;

        private static string TryGetTRGFilePath(LevelSettings levelSettings, ITriggerParameter plugin)
        {
            if (plugin is not TriggerParameterUshort pluginParam || pluginParam.Key == 0) // Is null or Tomb_NextGeneration
                return null;

            if (string.IsNullOrEmpty(pluginParam.Name)) // Only key was given
            {
                NgParameterRange pluginRange = GetPluginRange(levelSettings);
                pluginRange.FixedEnumeration.TryGetValue(pluginParam.Key, out pluginParam);

                if (pluginParam is null)
                    return null;
            }

            string[] trgFiles = levelSettings.TryGetTRGFiles();

            return trgFiles.FirstOrDefault(file
                => Path.GetFileNameWithoutExtension(file).Equals(pluginParam.Name, StringComparison.OrdinalIgnoreCase));
        }

        public static NgParameterRange GetPluginRange(LevelSettings levelSettings)
            => new(levelSettings.GetPluginRange(), NgParameterKind.PluginEnumeration);

        /// <summary>Gets whether the engine of a level has a trigger with these values. The compiler leaves out one that it does not have.</summary>
        /// <param name="levelSettings">The settings of the level.</param>
        /// <param name="trigger">The trigger.</param>
        /// <returns><see langword="true"/> if the trigger is written.</returns>
        public static bool TriggerIsValid(LevelSettings levelSettings, TriggerInstance trigger)
            => FindInvalidPart(levelSettings, trigger) is null;

        /// <summary>Finds the part of a trigger that the engine of a level does not take: the first one, or the number of the action, the condition or the flip effect when the engine does not have it, since that one
        /// decides what the other values can be.</summary>
        /// <param name="levelSettings">The settings of the level.</param>
        /// <param name="trigger">The trigger.</param>
        /// <returns>The part, or <see langword="null"/> for a trigger that the engine has.</returns>
        public static TriggerPart? FindInvalidPart(LevelSettings levelSettings, TriggerInstance trigger)
        {
            if (!GetTriggerTypeRange(levelSettings, trigger).Contains(trigger.TriggerType))
                return TriggerPart.TriggerType;
            if (!GetTargetTypeRange(levelSettings, trigger.TriggerType, trigger).Contains(trigger.TargetType))
                return TriggerPart.TargetType;
            if (!GetTargetRange(levelSettings, trigger.TriggerType, trigger.TargetType, trigger.Timer, trigger.Plugin).ParameterMatches(trigger.Target, false))
                return FindUnknownNumber(levelSettings, trigger) ?? TriggerPart.Target;
            if (!GetTimerRange(levelSettings, trigger.TriggerType, trigger.TargetType, trigger.Target, trigger.Plugin).ParameterMatches(trigger.Timer, false))
                return FindUnknownNumber(levelSettings, trigger) ?? TriggerPart.Timer;
            if (!GetExtraRange(levelSettings, trigger.TriggerType, trigger.TargetType, trigger.Target, trigger.Timer, trigger.Plugin, out _).ParameterMatches(trigger.Extra, false))
                return FindUnknownNumber(levelSettings, trigger) ?? TriggerPart.Extra;

            return null;
        }

        // The timer holds the number of an action or a condition of TRNG, and the target that of a flip effect. The ranges take any number there, also one that is not in their list.
        private static TriggerPart? FindUnknownNumber(LevelSettings levelSettings, TriggerInstance trigger)
        {
            if (trigger.TriggerType is TriggerType.ConditionNg || trigger.TargetType is TriggerTargetType.ActionNg)
                return IsUnknown(GetTimerRange(levelSettings, trigger.TriggerType, trigger.TargetType, trigger.Target, trigger.Plugin), trigger.Timer) ? TriggerPart.Timer : null;

            if (trigger.TargetType is TriggerTargetType.FlipEffect)
                return IsUnknown(GetTargetRange(levelSettings, trigger.TriggerType, trigger.TargetType, trigger.Timer, trigger.Plugin), trigger.Target) ? TriggerPart.Target : null;

            return null;

            static bool IsUnknown(NgParameterRange range, ITriggerParameter parameter)
                => parameter is TriggerParameterUshort number && (range.IsEmpty || range.FixedEnumeration?.ContainsKey(number.Key) == false);
        }

        public delegate ushort BoundedValueCallback(ushort upperBound);

        public static ushort EncodeNGRealTimer(LevelSettings levelSettings,
            TriggerTargetType targetType, TriggerType triggerType, ITriggerParameter plugin,
            ushort target, ushort upperBound, BoundedValueCallback timer, BoundedValueCallback extra)
        {
            string trgFilePath = TryGetTRGFilePath(levelSettings, plugin);
            TRGFile trgFile = trgFilePath is not null ? new TRGFile(trgFilePath) : null;
            bool isTombNextGeneration = trgFile is null;

            ushort timerUpperBound = (ushort)(upperBound & 255);
            ushort extraUpperBound = (ushort)(upperBound >> 8);

            switch (triggerType)
            {
                case TriggerType.ConditionNg:
                    // Bit 8 is one shot in trigger setup so we must shift by 9
                    return (ushort)(timer(timerUpperBound) | (extra(extraUpperBound) << 9));

                default:
                    switch (targetType)
                    {
                        case TriggerTargetType.ActionNg:
                            return (ushort)(timer(timerUpperBound) | (extra(extraUpperBound) << 8));

                        case TriggerTargetType.TimerfieldNg:
                            return timer(upperBound);

                        case TriggerTargetType.FlipEffect:
                            bool isEmpty = isTombNextGeneration
                                ? NgCatalog.Instance.FlipEffectTrigger.MainList.TryGetOrDefault(target)?.Extra.IsEmpty == true
                                : trgFile.GetParameterRange(TriggerField.FlipEffect, target, ListPrefix.Extra).IsEmpty;

                            if (isEmpty)
                                return timer(upperBound);
                            else
                                return (ushort)(timer(timerUpperBound) | (extra(extraUpperBound) << 8));

                        default:
                            return timer(upperBound);
                    }
            }
        }

        // Note: Method doesn't support plugin triggers. Not sure if it's needed.
        public static void DecodeNGRealTimer(TriggerTargetType targetType, TriggerType triggerType,
            ushort target, ushort realTimer, short triggerFlags, out ushort? timer, out ushort? extra)
        {
            switch (triggerType)
            {
                case TriggerType.ConditionNg:
                    timer = (ushort)(realTimer & 255);
                    var conditionTrigger = NgCatalog.Instance.ConditionTrigger.MainList.TryGetOrDefault(timer.Value);
                    if (conditionTrigger != null && conditionTrigger.Extra.IsEmpty)
                        extra = null;
                    else
                        extra = (ushort)(~(triggerFlags >> 1) & 0x1f); //   (realTimer >> 8);
                    return;

                default:
                    switch (targetType)
                    {
                        case TriggerTargetType.ActionNg:
                            timer = (ushort)(realTimer & 255);
                            var actionTrigger = NgCatalog.Instance.ActionTrigger.MainList.TryGetOrDefault(timer.Value);
                            if (actionTrigger != null && actionTrigger.Extra.IsEmpty)
                                extra = null;
                            else
                                extra = (ushort)(realTimer >> 8);
                            return;

                        case TriggerTargetType.TimerfieldNg:
                            timer = realTimer;
                            extra = null;
                            return;

                        case TriggerTargetType.FlipEffect:
                            var flipEffectTrigger = NgCatalog.Instance.FlipEffectTrigger.MainList.TryGetOrDefault(target);
                            if (flipEffectTrigger != null && flipEffectTrigger.Extra.IsEmpty)
                            {
                                timer = realTimer;
                                extra = null;
                            }
                            else
                            {
                                timer = (ushort)(realTimer & 255);
                                extra = (ushort)(realTimer >> 8);
                            }
                            return;

                        default:
                            timer = realTimer;
                            extra = null;
                            return;
                    }
            }
        }

        public class ExceptionScriptIdMissing : Exception
        {
            public ExceptionScriptIdMissing()
                : base("ScriptID is missing")
            { }
        }

        public class ExceptionScriptNotSupported : NotSupportedException
        {
            public ExceptionScriptNotSupported()
                : base("Script not supported")
            { }
        }

        private static ushort GetValue(Level level, ITriggerParameter parameter)
        {
            if (parameter == null)
                return 0;
            else if (parameter is TriggerParameterUshort)
                return ((TriggerParameterUshort)parameter).Key;
            else if (parameter is IHasScriptID)
            {
                uint? Id = ((IHasScriptID)parameter).ScriptId;
                if (Id == null)
                    throw new ExceptionScriptIdMissing();
                return checked((ushort)Id);
            }
            else if (parameter is Room)
                return (ushort)level.GetRearrangedRooms().ReferenceIndexOf(parameter);
            else
                throw new Exception("Trigger parameter of invalid type!");
        }

        public static ITriggerParameter FixTriggerParameter(Level level, TriggerInstance instance, ITriggerParameter parameter, NgParameterRange range, Dictionary<uint, PositionBasedObjectInstance> objectLookup, IProgressReporter progressReporter = null)
        {
            List<FlybyCameraInstance> flyByLookup = null;

            if (!(parameter is TriggerParameterUshort))
                return parameter;
            ushort index = ((TriggerParameterUshort)parameter).Key;
            if (range.IsObject)
            {
                // Special lookup for flybys.
                // Triggers marked as flyby can point to a sequence directly instead an object ID
                if (instance.TargetType == TriggerTargetType.FlyByCamera)
                {
                    if (flyByLookup == null)
                        flyByLookup = objectLookup.Values
                            .OfType<FlybyCameraInstance>()
                            .GroupBy(flyBy => flyBy.Sequence)
                            .Select(flyByGroup => flyByGroup.OrderBy(flyBy => flyBy.Number).First())
                            .ToList();
                    FlybyCameraInstance foundFlyBy = flyByLookup.FirstOrDefault(flyBy => flyBy.Sequence == index);
                    if (foundFlyBy != null)
                        return foundFlyBy;
                }

                // Undo object indexing
                PositionBasedObjectInstance @object;
                if (!objectLookup.TryGetValue(index, out @object))
                {
                    progressReporter?.ReportWarn("Trigger '" + instance + "' in '" + instance.Room + "' refers to an object with ID " + index + " that is unavailable.");
                    return null;
                }
                return @object;
            }
            else if (range.IsRoom)
            {
                // Undo room indexing
                Room room3 = level.ExistingRooms.ElementAtOrDefault(index);
                if (room3 == null)
                {
                    progressReporter?.ReportWarn("Trigger '" + instance + "' in '" + instance.Room + "' refers to a room with ID " + index + " that is unavailable.");
                    return parameter;
                }
                return room3;
            }
            else
                return parameter;
        }

        public static TriggerInstance ImportFromScriptTrigger(Level level, string script)
        {
            // Build object lookup table
            var objectLookup = level.ExistingRooms
                .SelectMany(room => room.Objects)
                .Where(instance => instance is IHasScriptID && ((IHasScriptID)instance).ScriptId.HasValue)
                .ToDictionary(instance => ((IHasScriptID)instance).ScriptId.Value);

            // Make dummy trigger
            var result = new TriggerInstance(RectangleInt2.Zero) { TriggerType = TriggerType.Trigger };

            // Split script string into tokens and clear spaces
            var tokens = script.Split(',').Select(s => s.Trim(' ')).ToList();

            if (tokens.Count != 3)
                return null; // Incorrect amount of operands!

            // Check if plugin is specified
            if (tokens[0].TrimStart('$').Length == 6)
            {
                if (!ushort.TryParse(tokens[0].TrimStart('$')[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort pluginId))
                    return null; // Incorrect plugin ID!

                tokens[0] = "$" + tokens[0].TrimStart('$')[2..];
                result.Plugin = new TriggerParameterUshort(pluginId);
            }

            string trgFilePath = TryGetTRGFilePath(level.Settings, result.Plugin);
            TRGFile trgFile = trgFilePath is not null ? new TRGFile(trgFilePath) : null;
            bool isTombNextGeneration = trgFile is null;

            ushort[] operands = new ushort[tokens.Count];

            // Parse tokens
            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (token.StartsWith("$") && ushort.TryParse(token.Trim('$'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out operands[i]))
                    continue;
                if (ushort.TryParse(token, out operands[i]))
                    continue;
                return null;  // Incorrect operand!
            }

            // Should we splice timer into extra?
            bool decode = false;

            try
            {
                switch (operands[0])
                {
                    case 0x8000:
                    case 0x9000:
                        result.TriggerType = TriggerType.ConditionNg;
                        result.TargetType = TriggerTargetType.ParameterNg;
                        decode = isTombNextGeneration
                            ? !NgCatalog.Instance.ConditionTrigger.MainList[(ushort)(operands[2] & 0xFF)].Extra.IsEmpty
                            : !trgFile.GetParameterRange(TriggerField.ConditionNg, (ushort)(operands[2] & 0xFF), ListPrefix.Extra).IsEmpty;
                        break;

                    case 0x2000:
                        result.TargetType = TriggerTargetType.FlipEffect;
                        decode = isTombNextGeneration
                            ? !NgCatalog.Instance.FlipEffectTrigger.MainList[operands[1]].Extra.IsEmpty
                            : !trgFile.GetParameterRange(TriggerField.FlipEffect, operands[1], ListPrefix.Extra).IsEmpty;
                        break;

                    case 0x4000:
                    case 0x5000:
                        result.TargetType = TriggerTargetType.ActionNg;
                        decode = isTombNextGeneration
                            ? !NgCatalog.Instance.ActionTrigger.MainList[(ushort)(operands[2] & 0xFF)].Extra.IsEmpty
                            : !trgFile.GetParameterRange(TriggerField.ActionNG, (ushort)(operands[2] & 0xFF), ListPrefix.Extra).IsEmpty;
                        break;

                    default:
                        return null; // Incorrect first operand!
                }
            }
            catch
            {
                return null;
            }

            // Target is always raw
            result.Target = new TriggerParameterUshort(operands[1]);

            // Splice timer into extra if needed
            if (decode)
            {
                result.Timer = new TriggerParameterUshort((ushort)(operands[2] & 0xFF));
                result.Extra = new TriggerParameterUshort((ushort)(operands[2] >> 8));
            }
            else
                result.Timer = new TriggerParameterUshort(operands[2]);

            // Link actual objects
            result.Target = FixTriggerParameter(level, result, result.Target,
                GetTargetRange(level.Settings, result.TriggerType, result.TargetType, result.Timer, result.Plugin), objectLookup);
            result.Timer = FixTriggerParameter(level, result, result.Timer,
                GetTimerRange(level.Settings, result.TriggerType, result.TargetType, result.Target, result.Plugin), objectLookup);
            result.Extra = FixTriggerParameter(level, result, result.Extra,
                GetExtraRange(level.Settings, result.TriggerType, result.TargetType, result.Target, result.Timer, result.Plugin, out _), objectLookup);

            return result;
        }

        /// <summary>Tells whether the script has a line for triggers of this kind: conditions, flip effects and actions.</summary>
        /// <param name="trigger">The trigger; its fields may still be invalid.</param>
        /// <returns><see langword="false"/> when <see cref="ExportToScriptTrigger"/> throws <see cref="ExceptionScriptNotSupported"/>.</returns>
        public static bool IsScriptTrigger(TriggerInstance trigger)
            => trigger.TriggerType == TriggerType.ConditionNg || trigger.TargetType is TriggerTargetType.FlipEffect or TriggerTargetType.ActionNg;

        public static string ExportToScriptTrigger(Level level, TriggerInstance trigger, int? animCommandNumber, bool withComment = false)
        {
            string trgFilePath = TryGetTRGFilePath(level.Settings, trigger.Plugin);
            TRGFile trgFile = trgFilePath is not null ? new TRGFile(trgFilePath) : null;
            bool isTombNextGeneration = trgFile is null;

            checked
            {
                string result = null;
                ushort mask = 0;
                ushort firstValue = 0;
                ushort secondValue = 0;

                if (animCommandNumber.HasValue)
                {
                    mask |= 0x8000;

                    if (animCommandNumber.Value < 0)
                        mask |= 0xFF;
                    else
                        mask |= (byte)Math.Min(animCommandNumber.Value, byte.MaxValue - 1);
                }
                else
                    mask = 0;

                switch (trigger.TriggerType)
                {
                    case TriggerType.ConditionNg:
                        {
                            // Condition triggers can't be exported as anim command because they use same
                            // bit flag as animcommand exporter flag

                            if (!TriggerIsValid(level.Settings, trigger) || animCommandNumber.HasValue)
                                throw new Exception("Trigger is invalid.");

                            ushort conditionId = GetValue(level, trigger.Timer);

                            mask |= (ushort)(trigger.Target is MoveableInstance ? 0x9000 : 0x8000);
                            firstValue = GetValue(level, trigger.Target);
                            secondValue = conditionId;

                            bool isEmpty = isTombNextGeneration
                                ? NgCatalog.Instance.ConditionTrigger.MainList[conditionId].Extra.IsEmpty
                                : trgFile.GetParameterRange(TriggerField.ConditionNg, conditionId, ListPrefix.Extra).IsEmpty;

                            if (!isEmpty)
                                secondValue |= (ushort)(GetValue(level, trigger.Extra) << 8);

                            break;
                        }
                    default:
                        switch (trigger.TargetType)
                        {
                            case TriggerTargetType.FlipEffect:
                                {
                                    if (!TriggerIsValid(level.Settings, trigger))
                                        throw new Exception("Trigger is invalid.");

                                    ushort flipeffectId = GetValue(level, trigger.Target);

                                    mask |= 0x2000;
                                    firstValue = flipeffectId;
                                    secondValue = GetValue(level, trigger.Timer);

                                    bool isEmpty = isTombNextGeneration
                                        ? NgCatalog.Instance.FlipEffectTrigger.MainList[flipeffectId].Extra.IsEmpty
                                        : trgFile.GetParameterRange(TriggerField.FlipEffect, flipeffectId, ListPrefix.Extra).IsEmpty;

                                    if (!isEmpty)
                                        secondValue |= (ushort)(GetValue(level, trigger.Extra) << 8);

                                    break;
                                }

                            case TriggerTargetType.ActionNg:
                                {
                                    if (!TriggerIsValid(level.Settings, trigger))
                                        throw new Exception("Trigger is invalid.");

                                    ushort actionId = GetValue(level, trigger.Timer);

                                    mask |= (ushort)(trigger.Target is StaticInstance ? 0x4000 : 0x5000);
                                    firstValue = GetValue(level, trigger.Target);
                                    secondValue = actionId;

                                    bool isEmpty = isTombNextGeneration
                                        ? NgCatalog.Instance.ActionTrigger.MainList[actionId].Extra.IsEmpty
                                        : trgFile.GetParameterRange(TriggerField.ActionNG, actionId, ListPrefix.Extra).IsEmpty;

                                    if (!isEmpty)
                                        secondValue |= (ushort)(GetValue(level, trigger.Extra) << 8);

                                    break;
                                }
                        }
                        break;
                }

                if (mask != 0)
                {
                    result = animCommandNumber.HasValue
                        ? unchecked((short)mask) + " ," + firstValue + " ," + secondValue
                        : mask.ToString("X4") + "," + firstValue + ",$" + secondValue.ToString("X4");

                    result = trigger.Plugin is TriggerParameterUshort plugin && plugin.Key > 0
                        ? "$" + plugin.Key.ToString("X2") + result
                        : "$" + result;
                }

                if (!string.IsNullOrEmpty(result))
                    return (withComment ?
                            "; " + trigger.TriggerType + " for " + trigger.TargetType +
                            "\n; <#> " + trigger.Target +
                            "\n; <&> " + trigger.Timer +
                            (trigger.Extra == null ? "" : "\n; <E> " + trigger.Extra) +
                            "\n; Copy following values to your script:" +
                            "\n; "
                        : "")
                        + result;
            }
            throw new ExceptionScriptNotSupported();
        }
    }
}
