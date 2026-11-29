using FlatRedBall2.AnimationEditorCommon;
using System.Collections.Generic;

namespace AnimationEditor.Core.CommandsAndState.Commands
{
    /// <summary>
    /// Adds the token files a paste brought along (#2255), as part of the paste's own undo entry. Always runs after the
    /// paste command in the same <see cref="CompositeCommand"/>, which raises the change events.
    /// </summary>
    internal sealed class AddTokenFilesCommand(AnimationChainListSave save, IReadOnlyList<TokenFileSave> files) : IUndoableCommand
    {
        public string Description => "Add Token Files";

        public bool Do()
        {
            save.TokenFiles.AddRange(files);
            return files.Count > 0;
        }

        public void Undo()
        {
            foreach (var file in files) save.TokenFiles.Remove(file);
        }
    }
}
