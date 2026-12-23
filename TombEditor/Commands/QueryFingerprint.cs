#nullable enable

using System;
using System.Security.Cryptography;
using System.Text.Json;

namespace TombEditor.Commands;

/// <summary>
/// The fingerprint of what a query read: a hash of the data of its answer, so two reads of unchanged data give the same fingerprint and any change of a value that the answer holds gives another.
/// </summary>
/// <remarks>
/// The fingerprint covers the values of the answer and nothing that the answer leaves out: a change of a part of the level that the query did not read keeps it. It is no address; the commands that
/// name an object by its index take the fingerprint of the object list of its room (see <c>objects.list</c>), which follows the identity of the objects instead of their values.
/// </remarks>
internal static class QueryFingerprint
{
    // The fields are included so that a tuple of several parts of an answer hashes its parts.
    private static readonly JsonSerializerOptions s_options = new() { IncludeFields = true };

    /// <summary>Computes the fingerprint of the data of an answer.</summary>
    /// <typeparam name="T">The type of the data, which serializes to JSON: a record of the answer, a list of them, or a tuple of several parts.</typeparam>
    /// <param name="value">The data of the answer, without its fingerprint (or with an empty one).</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Of<T>(T value)
    {
        byte[] hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, s_options));

        return Convert.ToHexString(hash.AsSpan(0, 8)).ToLowerInvariant();
    }
}
