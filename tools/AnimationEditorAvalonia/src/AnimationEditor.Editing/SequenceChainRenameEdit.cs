using System.Text.Json;
using AnimationEditor.Core.Conversions;
using AnimationEditor.Core.Sequences;

namespace AnimationEditor.Editing;

/// <summary>Updates the sequences that play renamed chains (rename-chain updateSequences).</summary>
internal static class SequenceChainRenameEdit
{
    /// <summary>
    /// Writes every one of <paramref name="files"/> that plays a chain of <paramref name="names"/> (old to new) from
    /// <paramref name="animationPath"/>. Writes none when one cannot be read or is write-protected. After any other failure
    /// <paramref name="rollback"/> holds what was written, for the caller to put back.
    /// </summary>
    /// <returns>The updated files as the changed items, and each one's blocks as a note.</returns>
    public static EditResult Run(SequenceFiles files, string animationPath, IReadOnlyDictionary<string, string> names, FileRollback rollback)
    {
        var updates = new List<SequenceChainUpdate>();
        var errors = new List<string>();
        foreach (var path in files.Paths)
        {
            try
            {
                if (SequenceChainUpdate.Find(path, animationPath, names) is not { } update) continue;
                updates.Add(update);
                if (AchxConversionPlan.WriteProtection(path) is { } reason)
                    errors.Add($"{files.NameOf(path)} plays a renamed chain and cannot be updated: {reason} Make it writable, or leave out updateSequences. Nothing was written.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                errors.Add($"{files.NameOf(path)} cannot be read, so what it plays is not known: {ex.Message.TrimEnd('.')}. Fix it, or leave out updateSequences. Nothing was written.");
            }
        }
        if (errors.Count > 0) return new EditResult([], errors, [], errors.Select(_ => EditErrorCode.IoFailed).ToList());

        foreach (var update in updates)
        {
            try
            {
                rollback.Remember(update.Path);
                update.Write();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new EditResult([], [$"Could not update {files.NameOf(update.Path)}: {ex.Message}"], [], [EditErrorCode.IoFailed]);
            }
        }
        return new EditResult(updates.Select(update => files.NameOf(update.Path)).ToList(), [], [])
        {
            Notes = updates.Select(update =>
                $"Updated {files.NameOf(update.Path)}: {string.Join(", ", update.Blocks.Select(block => $"{block.Address} '{block.From}' to '{block.To}'"))}.").ToList(),
        };
    }
}
