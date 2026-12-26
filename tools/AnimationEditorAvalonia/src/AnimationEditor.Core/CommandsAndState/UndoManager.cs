using System;
using System.Collections.Generic;
using System.Linq;
using AnimationEditor.Core.Logging;
using AnimationEditor.Core.Tokens;

namespace AnimationEditor.Core.CommandsAndState.Commands
{
    /// <summary>
    /// Manages unlimited undo/redo history for the animation editor.
    /// Mutate project state by passing a command to <see cref="Execute"/>.
    /// </summary>
    /// <param name="projectManager">
    /// Whose native-tsx state every animation edit's undo and redo bring back: which tile each animation is on is
    /// decided at every save, so undoing only the edit would not give a tile back. Null when only sequences are edited.
    /// </param>
    public class UndoManager(IProjectManager? projectManager = null) : IUndoManager
    {
        private readonly Stack<UndoEntry> _undoStack = new();
        private readonly Stack<UndoEntry> _redoStack = new();
        private SaveState _saveState = SaveState.Unsaved;
        private string? _openCoalesceGroup;

        public bool CanUndo => _undoStack.Count > 0;
        public bool CanRedo => _redoStack.Count > 0;
        public SaveState SaveState => _saveState;

        /// <inheritdoc cref="IUndoManager.UndoHistory"/>
        public IReadOnlyList<IUndoableCommand> UndoHistory => _undoStack.Reverse().Select(e => e.Command).ToList();

        /// <inheritdoc cref="IUndoManager.RedoHistory"/>
        public IReadOnlyList<IUndoableCommand> RedoHistory => _redoStack.Select(e => e.Command).ToList();

        /// <summary>Raised after <see cref="Execute"/>, <see cref="Record"/>, <see cref="Undo"/>, <see cref="Redo"/>, <see cref="Clear"/>, <see cref="MarkSaved"/>, or <see cref="MarkSaveFailed"/>.</summary>
        public event Action? StackChanged;

        /// <inheritdoc cref="IUndoManager.CommandRan"/>
        public event Action? CommandRan;

        /// <inheritdoc cref="IUndoManager.Execute"/>
        public void Execute(IUndoableCommand cmd)
        {
            var tsxBefore = CaptureTsx(cmd);
            var locks = CaptureLocks(cmd, withDocument: true);
            if (!cmd.Do()) return;
            if (KeepBoundValues(locks) && locks!.DocumentUnchanged)
            {
                AppLog.Event("command", $"Blocked '{cmd.Description}': it changes only token-bound values");
                return;
            }
            if (!(HasOpenCoalescedEdit && cmd.CoalesceGroup == _openCoalesceGroup))
                AppLog.Event("command", $"Do '{cmd.Description}'");

            if (HasOpenCoalescedEdit && cmd.CoalesceGroup == _openCoalesceGroup)
            {
                var previous = _undoStack.Pop();
                if (cmd.CoalesceWith(previous.Command) is not { } merged)
                {
                    if (previous.TsxBefore is not null)
                    {
                        // The values are back, but a save in between may have given a tile away.
                        RestoreTsx(previous.TsxBefore);
                        previous.Command.Undo();
                    }
                    _openCoalesceGroup = null;
                    CommandRan?.Invoke();
                    StackChanged?.Invoke();
                    return;
                }
                (cmd, tsxBefore) = (merged, previous.TsxBefore);
            }
            _openCoalesceGroup = cmd.CoalesceGroup;
            CommandRan?.Invoke();
            Push(cmd, tsxBefore);
        }

        /// <inheritdoc cref="IUndoManager.Record"/>
        public void Record(IUndoableCommand cmd)
        {
            AppLog.Event("command", $"Record '{cmd.Description}'");
            Push(cmd, CaptureTsx(cmd));
        }

        private void Push(IUndoableCommand cmd, object? tsxBefore)
        {
            _undoStack.Push(new UndoEntry(cmd, tsxBefore));
            _redoStack.Clear();
            StackChanged?.Invoke();
        }

        private object? CaptureTsx(IUndoableCommand cmd) => cmd.EditsAnimations ? projectManager?.CaptureTsxState() : null;

        /// <inheritdoc cref="IUndoManager.BoundValuesKept"/>
        public event Action<IReadOnlyList<KeptBoundValue>>? BoundValuesKept;

        private TokenLockGuard? CaptureLocks(IUndoableCommand cmd, bool withDocument) =>
            cmd.EditsAnimations && !cmd.WritesBoundValues && projectManager?.AnimationChainListSave is { } save
                ? TokenLockGuard.Capture(save, withDocument)
                : null;

        // True when a bound value had changed and was written back.
        private bool KeepBoundValues(TokenLockGuard? locks)
        {
            if (locks?.Restore() is not { Count: > 0 } kept) return false;
            BoundValuesKept?.Invoke(kept);
            return true;
        }

        private void RestoreTsx(object? state)
        {
            if (state is not null) projectManager!.RestoreTsxState(state);
        }

        /// <inheritdoc cref="IUndoManager.HasOpenCoalescedEdit"/>
        public bool HasOpenCoalescedEdit =>
            _openCoalesceGroup is not null && CanUndo && _undoStack.Peek().Command.CoalesceGroup == _openCoalesceGroup;

        /// <inheritdoc cref="IUndoManager.SealCoalescing"/>
        public void SealCoalescing() => _openCoalesceGroup = null;

        /// <summary>No-op when <see cref="CanUndo"/> is false.</summary>
        public void Undo()
        {
            if (!CanUndo) return;
            var entry = _undoStack.Pop();
            AppLog.Event("command", $"Undo '{entry.Command.Description}'");
            var tsxAfter = CaptureTsx(entry.Command);
            // First, because the command saves the document.
            RestoreTsx(entry.TsxBefore);
            var locks = CaptureLocks(entry.Command, withDocument: false);
            entry.Command.Undo();
            KeepBoundValues(locks);
            _redoStack.Push(entry with { TsxAfter = tsxAfter });
            _openCoalesceGroup = null;
            CommandRan?.Invoke();
            StackChanged?.Invoke();
        }

        /// <summary>No-op when <see cref="CanRedo"/> is false.</summary>
        public void Redo()
        {
            if (!CanRedo) return;
            var entry = _redoStack.Pop();
            AppLog.Event("command", $"Redo '{entry.Command.Description}'");
            RestoreTsx(entry.TsxAfter);
            var locks = CaptureLocks(entry.Command, withDocument: false);
            entry.Command.Redo();
            KeepBoundValues(locks);
            _undoStack.Push(entry);
            _openCoalesceGroup = null;
            CommandRan?.Invoke();
            StackChanged?.Invoke();
        }

        public void Clear()
        {
            _undoStack.Clear();
            _redoStack.Clear();
            _saveState = SaveState.Unsaved;
            _openCoalesceGroup = null;
            StackChanged?.Invoke();
        }

        /// <inheritdoc cref="IUndoManager.TakeSnapshot"/>
        public UndoSnapshot TakeSnapshot() =>
            new(_undoStack.Reverse().ToList(), _redoStack.ToList());

        /// <inheritdoc cref="IUndoManager.RestoreSnapshot"/>
        public void RestoreSnapshot(UndoSnapshot snapshot)
        {
            _undoStack.Clear();
            // UndoStack is oldest-first; pushing in that order leaves newest on top.
            foreach (var entry in snapshot.UndoStack)
                _undoStack.Push(entry);
            _redoStack.Clear();
            // RedoStack is stored LIFO (next-to-redo first); push in reverse to restore that order.
            for (int i = snapshot.RedoStack.Count - 1; i >= 0; i--)
                _redoStack.Push(snapshot.RedoStack[i]);
            _openCoalesceGroup = null;
            StackChanged?.Invoke();
        }

        /// <summary>Marks the last auto-save as successful, setting <see cref="SaveState"/> to <see cref="SaveState.AutoSaveOn"/>.</summary>
        public void MarkSaved()
        {
            _saveState = SaveState.AutoSaveOn;
            StackChanged?.Invoke();
        }

        /// <summary>Marks the last auto-save as failed, setting <see cref="SaveState"/> to <see cref="SaveState.Failed"/>.</summary>
        public void MarkSaveFailed()
        {
            _saveState = SaveState.Failed;
            StackChanged?.Invoke();
        }
    }
}
