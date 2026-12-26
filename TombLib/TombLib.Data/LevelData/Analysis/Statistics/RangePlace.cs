#nullable enable

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>Where a number lies beside a range.</summary>
public enum RangePlace
{
    /// <summary>There is no number, or no range to hold it against.</summary>
    Unknown,

    /// <summary>It is smaller than the lowest of the range.</summary>
    Below,

    /// <summary>It lies in the range.</summary>
    Within,

    /// <summary>It is larger than the highest of the range.</summary>
    Above
}
