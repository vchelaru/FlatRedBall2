using System.Linq;
using AnimationEditor.Core.IO;
using AnimationEditor.Core.Tokens;
using AnimationEditor.Core.Utilities;
using FlatRedBall2.Animation;
using FlatRedBall2.AnimationEditorCommon;
using Shouldly;
using Xunit;

namespace AnimationEditor.Core.Tests.Tokens;

public class ClipboardPayloadTokenTests
{
    private static readonly FrameLengthUnit Seconds = new(TimeMeasurementUnit.Second);

    [Theory]
    [InlineData(CopySelectionKind.Chain)]
    [InlineData(CopySelectionKind.Frame)]
    [InlineData(CopySelectionKind.Shape)]
    public void SerializeFromPayload_ReferencedToken_TravelsWithItsFullPath(CopySelectionKind kind)
    {
        var shape = new CircleSave { Name = "Eye", Radius = 3, TokenReferences = { "Radius = {Boss:Eye.Size}" } };
        var frame = new AnimationFrameSave { FrameLength = 0.1f, ShapesSave = new ShapesSave() };
        frame.ShapesSave.Add(shape);
        var chain = new AnimationChainSave { Name = "Walk" };
        chain.Frames.Add(frame);
        var save = new AnimationChainListSave();
        save.AnimationChains.Add(chain);
        save.TokenFiles.Add(new TokenFileSave { Alias = "Boss", Path = "Boss.tokens.json" });
        var payload = kind switch
        {
            CopySelectionKind.Chain => new CopySelectionPayload { Kind = kind, Chains = [chain] },
            CopySelectionKind.Frame => new CopySelectionPayload { Kind = kind, Frames = [frame] },
            _ => new CopySelectionPayload { Kind = kind, Shapes = [shape] },
        };

        var text = ClipboardPayload.SerializeFromPayload(payload, Seconds, "C:/proj/", new TokenDocument(save, @"C:\proj\a.achx"));
        ClipboardPayload.TryDeserialize(text, Seconds, _ => null, out _, out _, out _, out var tokenFiles).ShouldBeTrue();

        tokenFiles.Select(f => (f.Alias, f.Path)).ShouldBe([("Boss", "C:/proj/Boss.tokens.json")]);
    }
}
