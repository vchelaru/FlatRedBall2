# FlatRedBall.AnimationChain.Common

The `.achx` animation file-format data model (`AnimationChainListSave`, `AnimationChainSave`,
`AnimationFrameSave`, `ColorOperation`, `ShapesSave`) plus a generic, renderer-agnostic playback
runtime (`AnimationChain<TFrame>`, `AnimationChainList<TFrame>`, `AnimationPlayer<TFrame>`) used by
[FlatRedBall2](https://github.com/vchelaru/FlatRedBall2) and the
[FlatRedBall AnimationEditor](https://docs.flatredball.com/flatredball2/animationeditor/animationeditor). The editor's
command-line tool, [aecli](https://docs.flatredball.com/flatredball2/animationeditor/command-line-and-ai-agents),
creates and edits the same files from a script or an AI agent.

Pure C#, no MonoGame dependency — a renderer only has to close the generic runtime types over
its own texture handle type.

Most users should install `FlatRedBall2.MonoGame` instead; it references
this package automatically and provides the runtime bridge that turns these types into playable
animations backed by real textures. For the minimal DIY path -- raw MonoGame, no engine, no
`FlatRedBall.AnimationChain.MonoGame` -- see `samples/AnimationChainCommonSample`.

## License

MIT — see [LICENSE](https://github.com/vchelaru/FlatRedBall2/blob/main/LICENSE).
