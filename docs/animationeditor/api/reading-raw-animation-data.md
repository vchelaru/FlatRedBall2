# Reading Raw Animation Data

The FlatRedBall.AnimationChain.Common package can be used to load animation data from AnimationEditor files. This can be used to draw or process the animation data in any C# environment.

## Install the Package

To install the package:

```
dotnet add package FlatRedBall.AnimationChain.Common
```

## Load the Data

The following code loads a file from disk and prints each animation's frames:

```csharp
using FlatRedBall2.AnimationEditorCommon;

var animations = AnimationChainListSave.FromFile("Content/MyFile.achj");

foreach (var chain in animations.AnimationChains)
{
    Console.WriteLine($"{chain.Name}: {chain.Frames.Count} frames");

    foreach (var frame in chain.Frames)
    {
        Console.WriteLine($"  {frame.TextureName}, {frame.FrameLength}");
    }
}
```

`FromFile` reads both .achj and .achx files. To load from a stream instead, call `AnimationChainListSave.FromStream`.
