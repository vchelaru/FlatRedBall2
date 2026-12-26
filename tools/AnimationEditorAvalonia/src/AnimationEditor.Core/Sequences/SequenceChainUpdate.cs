using AnimationEditor.Core.IO;
using FlatRedBall2.AnimationEditorCommon;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AnimationEditor.Core.Sequences;

/// <summary>What the chains an animation file had are called after some renames, for the sequences that play them.</summary>
/// <remarks>Follows the chain and not its name, which another chain can take once it is free.</remarks>
/// <param name="chains">The chains in the file before the first edit. A block playing any other was broken already and is not followed.</param>
public sealed class ChainRenames(IEnumerable<AnimationChainSave> chains)
{
    private readonly List<(AnimationChainSave Chain, string Name)> _before = chains.Select(chain => (chain, chain.Name)).ToList();
    private readonly Dictionary<string, string> _changed = new();

    /// <summary>Old name to new name, of the chains whose name changed.</summary>
    public IReadOnlyDictionary<string, string> Changed => _changed.Where(pair => pair.Key != pair.Value).ToDictionary();

    /// <summary>The sequences that play <paramref name="chain"/> are to play it by the name it has now.</summary>
    public void Add(AnimationChainSave chain)
    {
        foreach (var (before, name) in _before)
            if (before == chain) _changed[name] = chain.Name;
    }
}

/// <summary>A block (<c>Sequence/Track/index</c>) and the chain name it changes from and to.</summary>
public sealed record RenamedBlock(string Address, string From, string To);

/// <summary>A <c>.seqj</c> with the names of renamed chains replaced. Nothing is written until <see cref="Write"/>.</summary>
public sealed class SequenceChainUpdate
{
    private readonly byte[] _content;

    private SequenceChainUpdate(string path, IReadOnlyList<RenamedBlock> blocks, byte[] content)
    {
        Path = path;
        Blocks = blocks;
        _content = content;
    }

    public string Path { get; }

    public IReadOnlyList<RenamedBlock> Blocks { get; }

    /// <summary>
    /// The update of the file at <paramref name="seqjPath"/> for <paramref name="names"/> (old to new) of the animation file at
    /// <paramref name="animationPath"/>, or null when it plays none of them. Only those names differ from the text on disk: saving
    /// the parsed file would also rewrite its layout, numbers and older fields.
    /// </summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    /// <exception cref="JsonException">The file is not a valid <c>.seqj</c>.</exception>
    public static SequenceChainUpdate? Find(string seqjPath, string animationPath, IReadOnlyDictionary<string, string> names)
    {
        var bytes = File.ReadAllBytes(seqjPath);
        var save = SequenceListSave.FromJsonString(Encoding.UTF8.GetString(bytes));
        var matches = SeqjChainUsageScanner.FindMatches(save, seqjPath, animationPath, names.Keys.ToHashSet());
        if (matches.Count == 0) return null;

        var tokens = ChainNameTokens(bytes);
        using var content = new MemoryStream();
        int copied = 0;
        foreach (var match in matches)
        {
            var (start, end) = tokens[NumberOf(save, match)];
            content.Write(bytes, copied, start - copied);
            content.Write(Encoding.UTF8.GetBytes($"\"{JsonEncodedText.Encode(names[match.Chain])}\""));
            copied = end;
        }
        content.Write(bytes, copied, bytes.Length - copied);
        return new SequenceChainUpdate(seqjPath,
            matches.Select(match => new RenamedBlock(match.Address, match.Chain, names[match.Chain])).ToList(), content.ToArray());
    }

    public void Write() => AtomicFile.Write(Path, stream => stream.Write(_content));

    // How many blocks of the file come before this one.
    private static int NumberOf(SequenceListSave save, SeqjChainMatch match) =>
        save.Sequences.SelectMany(sequence => sequence.Tracks).TakeWhile(track => track != match.Track).Sum(track => track.Chains.Count) + match.Block;

    // Where the text of each block's chain name starts and ends, by block number.
    private static Dictionary<int, (int Start, int End)> ChainNameTokens(byte[] bytes)
    {
        int bom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        var reader = new Utf8JsonReader(bytes.AsSpan(bom));
        var tokens = new Dictionary<int, (int, int)>();
        var within = new List<string>(); // the property of each open object and array, "" for an array's item
        string property = "";
        int block = -1;
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.PropertyName:
                    property = reader.GetString()!;
                    continue;
                case JsonTokenType.StartObject or JsonTokenType.StartArray:
                    within.Add(property);
                    if (reader.TokenType == JsonTokenType.StartObject && IsBlock(within)) block++;
                    break;
                case JsonTokenType.EndObject or JsonTokenType.EndArray:
                    within.RemoveAt(within.Count - 1);
                    break;
                case JsonTokenType.String when property == "chain" && IsBlock(within):
                    tokens[block] = (bom + (int)reader.TokenStartIndex, bom + (int)reader.BytesConsumed);
                    break;
            }
            property = "";
        }
        return tokens;
    }

    private static bool IsBlock(List<string> within) => within is ["", "sequences", "", "tracks", "", "chains", ""];
}
