using AnimationEditor.Core.CommandsAndState.Commands;
using AnimationEditor.Core.Tokens;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AnimationEditor.Core.CommandsAndState
{
    // Design tokens (#2255): finding, watching, binding and re-baking. UI-free; the Inspector and picker call these.
    public partial class AppCommands
    {
        private IReadOnlyList<string> _tokenFilePaths = [];

        /// <inheritdoc cref="IAppCommands.Tokens"/>
        public TokenLibrary Tokens { get; private set; } = TokenLibrary.Empty;

        /// <inheritdoc cref="IAppCommands.TokensRebaked"/>
        public event Action<TokenRebakeResult>? TokensRebaked;

        /// <inheritdoc cref="IAppCommands.RefreshTokens"/>
        public TokenRebakeResult RefreshTokens()
        {
            var save = _pm.AnimationChainListSave;
            if (save is null || _pm.IsNativeTsxProject)
            {
                _tokenFilePaths = [];
                Tokens = TokenLibrary.Empty;
                HotReloadWatcher.UpdateSourceList(_tokenFilePaths);
                return new TokenRebakeResult([], []);
            }

            var document = new TokenDocument(save, _pm.FileName);
            _tokenFilePaths = SearchesProjectFolder ? TokenFileFinder.Find(_pm.ProjectFolderPath, document) : TokenFileFinder.FindListed(document);
            Tokens = TokenLibrary.Load(_tokenFilePaths);
            HotReloadWatcher.UpdateSourceList(_tokenFilePaths);

            var plan = TokenRebaker.Plan(document, Tokens);
            if (plan.Changes.Count == 0) return plan;
            _undoManager.Execute(new TokenEditCommand(save, plan.Changes.Select(c => c.Owner).Distinct().ToList(),
                () => { foreach (var change in plan.Changes) change.Apply(); },
                "Update Token Values", this, _events, _objectFinder));
            TokensRebaked?.Invoke(plan);
            return plan;
        }

        /// <inheritdoc cref="IAppCommands.BindToken"/>
        public void BindToken(IReadOnlyList<object> owners, string property, string tokenFilePath, string tokenPath)
        {
            if (IsAchxOnlyEditBlocked() || _pm.AnimationChainListSave is not { } save) return;
            var document = new TokenDocument(save, _pm.FileName);
            var targets = UnlockedTokenOwners(owners).Where(o => TokenProperties.Has(o, property)).ToList();
            if (targets.Count == 0) return;
            _undoManager.Execute(new TokenEditCommand(save, targets, () =>
            {
                foreach (var owner in targets)
                {
                    TokenBindings.Bind(document, owner, property, tokenFilePath, tokenPath);
                    var bound = TokenResolver.ResolveOwner(document, Tokens, owner).FirstOrDefault(r => r.Reference?.Property == property);
                    if (bound?.Value is { } value) TokenProperties.Set(owner, property, value);
                }
            }, "Bind Token", this, _events, _objectFinder));
        }

        /// <inheritdoc cref="IAppCommands.UnbindToken"/>
        public void UnbindToken(IReadOnlyList<object> owners, string property)
        {
            if (IsAchxOnlyEditBlocked() || _pm.AnimationChainListSave is not { } save) return;
            var targets = UnlockedTokenOwners(owners).Where(o => TokenBindings.Find(o, property) is not null).ToList();
            if (targets.Count == 0) return;
            _undoManager.Execute(new TokenEditCommand(save, targets,
                () => { foreach (var owner in targets) TokenBindings.Unbind(save, owner, property); },
                "Unbind Token", this, _events, _objectFinder));
        }

        private IEnumerable<object> UnlockedTokenOwners(IReadOnlyList<object> owners) => owners.Where(owner => owner switch
        {
            AnimationFrameSave frame => !IsFrameLocked(frame),
            ShapeSave shape => !IsShapeLocked(null, shape),
            _ => false,
        });

        private void OnTokenFileChangedOnDisk(string _)
        {
            // Like OnAchxChangedOnDisk: a report queued before a switch to a .seqj, .png or Untitled tab waits for the
            // document's own tab, which refreshes its tokens when it is activated.
            if (IsDocumentTabInFront?.Invoke() == false) return;
            RefreshTokens();
        }
    }
}
