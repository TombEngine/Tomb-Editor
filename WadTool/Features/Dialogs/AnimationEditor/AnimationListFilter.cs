#nullable enable

using System;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>
/// Parses the animation list filter text (plain number, plain name or "token:value") and tests animations against it.
/// </summary>
public sealed class AnimationListFilter
{
    /// <summary>The number of states that are looked up by their names. The largest state of TR5 is 137.</summary>
    public const int MaxStateId = 256;

    private enum FilterKind
    {
        None,
        StateId,
        AnimNumber,
        Name,
        StateName
    }

    private readonly FilterKind _kind;
    private readonly int _number;
    private readonly string _text;

    private AnimationListFilter(FilterKind kind, int number, string text)
    {
        _kind = kind;
        _number = number;
        _text = text;
    }

    /// <summary>
    /// Builds a filter from the user's text. A (partial) state name stands for the first state of the object with such a name.
    /// </summary>
    public static AnimationListFilter Parse(string? input, TRVersion.Game game, uint moveableTypeId)
    {
        var search = (input ?? string.Empty).Trim().ToLowerInvariant();
        var kind = FilterKind.None;
        var number = -1;
        var text = string.Empty;

        if (search.Length > 0)
        {
            var tokenEnd = search.IndexOf(':');

            if (tokenEnd >= 0)
            {
                var token = search[..tokenEnd];
                var value = search[(tokenEnd + 1)..];
                kind = GetTokenKind(token);

                // Force name search type if there is no number after a numerical token.
                var hasNumber = int.TryParse(value, out number);

                if (token.Length > 0 && (!hasNumber || kind == FilterKind.Name))
                {
                    text = value;
                    kind = kind == FilterKind.StateId ? FilterKind.StateName : FilterKind.Name;
                }
            }
            else if (!int.TryParse(search, out number))
            {
                kind = FilterKind.Name;
                text = search;
            }
            else
            {
                kind = FilterKind.StateId;
            }
        }

        // Known state names are resolved to state IDs, otherwise the filter does nothing.
        if (kind == FilterKind.StateName)
        {
            var stateId = FindStateByName(text, game, moveableTypeId);

            if (stateId >= 0)
            {
                number = stateId;
                kind = FilterKind.StateId;
            }
        }

        return new AnimationListFilter(kind, number, text);
    }

    /// <summary>Returns whether the animation at the given list position passes the filter.</summary>
    public bool IsMatch(int animationIndex, WadAnimation animation) => _kind switch
    {
        FilterKind.StateId => _number < 0 || animation.StateId == _number,
        FilterKind.AnimNumber => _number < 0 || animationIndex == _number,
        FilterKind.Name => animation.Name.Contains(_text, StringComparison.OrdinalIgnoreCase),
        _ => true
    };

    private static int FindStateByName(string name, TRVersion.Game game, uint moveableTypeId)
    {
        for (uint i = 0; i < MaxStateId; i++)
        {
            string stateName = TrCatalog.GetStateName(game, moveableTypeId, i);

            if (!stateName.Contains("Unknown") && stateName.Contains(name, StringComparison.OrdinalIgnoreCase))
                return (int)i;
        }

        return -1;
    }

    private static FilterKind GetTokenKind(string token) => token switch
    {
        "num" or "n" or "number" or "anim" or "animation" or "a" => FilterKind.AnimNumber,
        "state" or "s" or "stateid" => FilterKind.StateId,
        "name" => FilterKind.Name,
        _ => FilterKind.None
    };
}
