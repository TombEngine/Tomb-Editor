using System;
using System.Collections.Generic;
using System.Globalization;
using TombLib.LevelData;

namespace TestSupport;

/// <summary>
/// Questions of the same kind about several things, for an <see cref="EngineTable"/>.
/// </summary>
internal static class EngineTableExtensions
{
    /// <summary>Asks the same question about several things, a line for each.</summary>
    /// <typeparam name="TThing">The kind of the things.</typeparam>
    /// <param name="table">The table.</param>
    /// <param name="question">The question, with <c>{0}</c> in the place of the thing.</param>
    /// <param name="things">The things to ask about.</param>
    /// <param name="answer">Gives the answer of the code for an engine and a thing.</param>
    public static void AskEach<TThing>(this EngineTable table, string question, IEnumerable<TThing> things, Func<TRVersion.Game, TThing, object?> answer)
    {
        foreach (TThing thing in things)
            table.Ask(string.Format(CultureInfo.InvariantCulture, question, thing), engine => answer(engine, thing));
    }
}
