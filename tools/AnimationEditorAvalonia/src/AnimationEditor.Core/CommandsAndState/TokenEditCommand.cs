using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AnimationEditor.Core.CommandsAndState.Commands
{
    /// <summary>
    /// Do/undo/redo record for a design-token edit (#2255): binding, unbinding, or re-baking bound fields. Snapshots the
    /// document's token file list and each owner's references and bindable values before and after the mutation, so
    /// undo and redo replay whole snapshots. <see cref="Do"/> returns <c>false</c> when nothing changed.
    /// </summary>
    internal sealed class TokenEditCommand : IUndoableCommand
    {
        private readonly AnimationChainListSave _save;
        private readonly IReadOnlyList<object> _owners;
        private readonly Action _mutate;
        private readonly IAppCommands _commands;
        private readonly IApplicationEvents _events;
        private readonly IObjectFinder _objectFinder;
        private Snapshot? _before;
        private Snapshot? _after;

        public string Description { get; }

        public bool WritesBoundValues => true;

        public TokenEditCommand(AnimationChainListSave save, IReadOnlyList<object> owners, Action mutate, string description,
            IAppCommands commands, IApplicationEvents events, IObjectFinder objectFinder)
        {
            _save = save;
            _owners = owners;
            _mutate = mutate;
            Description = description;
            _commands = commands;
            _events = events;
            _objectFinder = objectFinder;
        }

        public bool Do()
        {
            _before = Snapshot.Take(_save, _owners);
            _mutate();
            _after = Snapshot.Take(_save, _owners);
            if (_before.SameAs(_after)) return false;
            RaiseSideEffects();
            return true;
        }

        public void Undo() { _before!.Restore(_save); RaiseSideEffects(); }

        public void Redo() { _after!.Restore(_save); RaiseSideEffects(); }

        private void RaiseSideEffects()
        {
            foreach (var owner in _owners)
            {
                var frame = owner as AnimationFrameSave ?? (owner is ShapeSave shape ? _objectFinder.GetAnimationFrameContaining(shape) : null);
                if (frame != null) _commands.RefreshTreeNode(frame);
            }
            _events.RaiseAnimationChainsChanged();
            _commands.RefreshWireframe();
        }

        private sealed record OwnerState(object Owner, List<string> References, (string Property, double? Value)[] Values);

        private sealed record Snapshot(List<(string Alias, string Path)> Files, OwnerState[] Owners)
        {
            public static Snapshot Take(AnimationChainListSave save, IReadOnlyList<object> owners) => new(
                save.TokenFiles.Select(f => (f.Alias, f.Path)).ToList(),
                owners.Select(o => new OwnerState(o,
                    new List<string>(TokenBindings.ReferencesOf(o) ?? []),
                    TokenProperties.Of(o).Select(p => (p, TokenProperties.Get(o, p))).ToArray())).ToArray());

            public bool SameAs(Snapshot other) =>
                Files.SequenceEqual(other.Files)
                && Owners.Zip(other.Owners).All(pair =>
                    pair.First.References.SequenceEqual(pair.Second.References) && pair.First.Values.SequenceEqual(pair.Second.Values));

            public void Restore(AnimationChainListSave save)
            {
                save.TokenFiles.Clear();
                save.TokenFiles.AddRange(Files.Select(f => new TokenFileSave { Alias = f.Alias, Path = f.Path }));
                foreach (var owner in Owners)
                {
                    var references = TokenBindings.ReferencesOf(owner.Owner)!;
                    references.Clear();
                    references.AddRange(owner.References);
                    foreach (var (property, value) in owner.Values) TokenProperties.Set(owner.Owner, property, value);
                }
            }
        }
    }
}
