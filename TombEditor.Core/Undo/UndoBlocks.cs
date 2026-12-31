using System;
using System.Collections.Generic;

namespace TombEditor.Undo;

/// <summary>
/// The blocks of undo and redo that are held now. A modeless editor that keeps a copy of the state it edits, or a change of the level that ends in the background, holds a block
/// until it ends; while one is held, undo and redo do nothing but tell the user the reason of the newest block.
/// </summary>
/// <remarks>The blocks belong to the UI thread, as the history that they block does.</remarks>
public sealed class UndoBlocks
{
    private readonly List<string> _reasons = [];

    /// <summary>Occurs after a block was taken or released.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets a value that tells whether a block is held.</summary>
    public bool IsBlocked => _reasons.Count > 0;

    /// <summary>Gets the reason of the newest block that is held, or <see langword="null"/> when none is.</summary>
    public string? CurrentReason => _reasons.Count == 0 ? null : _reasons[^1];

    /// <summary>
    /// Takes a block until the returned token is disposed. Disposing the token again does nothing.
    /// </summary>
    /// <param name="reason">What the user is told while the block is the newest one; an empty text lets the history give its own words.</param>
    /// <returns>The token, which releases the block when it is disposed.</returns>
    public IDisposable Block(string reason)
    {
        _reasons.Add(reason);
        Changed?.Invoke(this, EventArgs.Empty);

        return new Token(this, reason);
    }

    private void Release(string reason)
    {
        _reasons.Remove(reason);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Token(UndoBlocks owner, string reason) : IDisposable
    {
        private bool _isDisposed;

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            owner.Release(reason);
        }
    }
}
