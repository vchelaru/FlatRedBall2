# Command Line and AI Agents (aecli)

## Introduction

`aecli` is the AnimationEditor's command-line tool. It creates, reads, checks, edits, and renders animation files without opening the editor. Scripts and AI agents such as Claude Code can use it to build animations, and you can open the resulting files in the AnimationEditor to adjust them by eye.

`aecli` works with .achj, .achx, and Tiled .tsx files. It is a separate download, described in [Install](install.md#command-line-tool-aecli).

## Create an Animation from a Sprite Sheet

This example turns a sprite sheet into a walk animation. It assumes a file named `hero.png` which is 128 pixels wide and 32 pixels tall, holding four 32x32 frames in one row.

Run the commands from the folder that contains `hero.png`, with `aecli` on your PATH.

1.  Create an empty animation file:

    ```bash
    aecli new hero.achj
    ```
2.  Add an animation named Walk, then add one frame for each cell in the sheet:

    ```bash
    aecli edit hero.achj --op "add-chain Walk" --op "add-frames-grid Walk texture=hero.png cellWidth=32 cellHeight=32 columns=4 rows=1 frameLength=0.1"
    ```
3.  Check the file for problems such as missing textures:

    ```bash
    aecli check hero.achj
    ```
4.  List the animation's frames:

    ```bash
    aecli describe hero.achj
    ```

    ```
    hero.achj  coordinates=Pixel  unit=Second  chains=1
    Walk  (4 frames, length 0.4s, loop)
      0  hero.png  length 0.1  region 0,0,32,32
      1  hero.png  length 0.1  region 32,0,32,32
      2  hero.png  length 0.1  region 64,0,32,32
      3  hero.png  length 0.1  region 96,0,32,32
    ```
5.  Draw all four frames to a single image, `preview/Walk_sheet.png`:

    ```bash
    aecli render hero.achj --chain Walk --sheet --out preview
    ```

If the animation uses only part of a sheet, add `start` and `count` to `add-frames-grid`. Cells are numbered from 0, left to right and then top to bottom. For example, `start=4 count=4` adds the second row of a sheet with four columns.

To play the animation in a game, see [Animations in MonoGame](api/loading-and-drawing-achx-animations.md).

## Edit an Existing Animation

`aecli edit` changes one frame, or many at once. `Walk/0` is the first frame of Walk, and `Walk/*` is every frame.

| Command | Result |
| --- | --- |
| `aecli edit hero.achj --op "set-frame-region Walk/* y=+32"` | Every frame shows the next row of the sheet. |
| `aecli edit hero.achj --op "fit-region-to-pixels Walk/0 x=20 y=12"` | The frame's region fits the sprite at that texture pixel, as with the Magic Wand. |
| `aecli edit hero.achj --op "duplicate-chain WalkRight flip=horizontal"` | WalkLeft is added as a mirrored copy of WalkRight. |
| `aecli edit hero.achj --op "rename-shape */*/rect/Hurt to=Body"` | The rectangle Hurt is renamed to Body in every frame that has it. |
| `aecli edit hero.achj --op "replace-region 0,0,32,32 to=64,0,32,32"` | Every frame that shows the first box shows the second one instead. |
| `aecli edit hero.achj --op "sort-chains"` | The animations are sorted by name. |

An edit that fails leaves the file unchanged and says what to correct.

To keep the original and write the result to a new file, add `--out`. The new file can be in another folder, where it still finds its textures:

```bash
aecli edit hero.achj --op "set-frame-region */* y=+32" --out variants/hero2.achj
```

## Change Design Tokens

A design token is a named number that many frames and shapes can share. Tokens are stored in a `.tokens.json` file. To change one everywhere, edit the token file and give your project's folder:

```bash
aecli edit Boss.tokens.json --op "set-token Eye.Spread value=26" --project .
```

The new number is written to the token file and to every `.achx` and `.achj` file that uses it. If one of them can't be written, nothing changes.

To change a token by an amount, use `value=+2` or `value='- 1'`. To see the tokens in a file and the animation files that use them, run `aecli describe Boss.tokens.json`.

A game uses the numbers stored in the animation files. After changing a token file in another program, update the animation files in a folder:

```bash
aecli refresh-tokens .
```

`aecli check` warns about files that need this. To start a token file, use `aecli new Boss.tokens.json`, then add tokens with `add-token`.

## Edit Animations Used by Sequences

A `.seqj` file plays animations by name, so renaming or deleting an animation can leave a sequence with nothing to play. To find those sequences, give `edit` your project's folder with `--project`:

```bash
aecli edit hero.achj --op "rename-chain Walk to=Run" --project .
```

Each `.seqj` file that still plays the old name is listed as a warning. Without `--project`, only the folder that contains the animation file is searched.

To rename the animation in those sequences too, add `updateSequences=true`:

```bash
aecli edit hero.achj --op "rename-chain Walk to=Run updateSequences=true" --project .
```

The output lists each `.seqj` file and block that changed. If one of the files can't be read or written, nothing is renamed.

## Reuse and Move Sequence Files

To copy a sequence from another `.seqj` file, use `import-sequence`. The animation files it plays are added to the list of sources:

```bash
aecli edit level2.seqj --op "import-sequence Attack from=level1.seqj"
```

`import-track` and `import-block` copy smaller pieces the same way.

A `.seqj` file stores its sources as relative paths, so moving it with a file manager can leave it unable to find them. `aecli move` updates the paths, and `aecli copy` does the same for a copy:

```bash
aecli move level1.seqj --to levels
```

## Convert .achx Files to .achj

Give `convert` a file or a folder to convert, and your project's folder:

```bash
aecli convert art --to achj --project .
```

Every `.seqj` file in the project that plays a converted file now plays the new `.achj` file. The `.achx` files stay where they are. To move them to the Recycle Bin, add `--recycle`. Game code that loads an `.achx` file by name isn't changed, so update it before using `--recycle`.

Older animation files can store frame regions as fractions of the texture. `aecli` edits one of these files after converting its regions to pixels, which needs the file's textures:

```bash
aecli edit old.achx --op convert-uv-to-pixels
```

## Compare Two Versions

`aecli diff` lists the fields that changed between two animation files, and how many pixels of each frame look different:

```bash
aecli diff old.achj hero.achj
```

```
Walk/0: offset.x 0 -> 3; 150 pixels changed
1 frame(s) changed, 1 of them look different; 0 added, 0 removed.
```

An animation that was renamed counts as one removed and one added. To compare it with its old self, add `--renamed Walk=Run`. To compare every animation, sequence and design token file of two folders, give the folders:

```bash
aecli diff old/Animations Animations
```

To see the frames, draw them as before and after pairs in one image, `preview/hero_before_after.png`:

```bash
aecli render hero.achj --before old.achj --out preview
```

To see everything that changed in a folder in one image, with a heading for each file, give the folders:

```bash
aecli render Animations --before old/Animations --out review.png
```

To see several files side by side, name them all. The image, `preview/old_columns.png`, has a column for each file and a row for each frame:

```bash
aecli render old.achj hero.achj hero2.achj --out preview
```

With one file and `--columns`, each animation gets a column.

## Find Other Operations

`aecli schema` lists every edit operation with its fields and allowed values. To see only part of the list, name an operation, a word in its name or a file type, such as `aecli schema set-rect`, `aecli schema polygon` or `aecli schema seqj`. `aecli schema syntax` explains how to select several frames at once and write relative values. `aecli help` lists the commands, and `aecli render --help` explains one of them.

## Use aecli with an AI Agent

The [aecli skill](https://github.com/vchelaru/FlatRedBall2/tree/main/frb-skills/aecli) teaches an agent how to use the tool. To add it to your project:

1. Install `aecli`.
2. Copy the `frb-skills/aecli` folder into your project's `.claude/skills/` folder. For agents that don't load skills, point the agent at the folder's `SKILL.md`.
3. Tell the agent where the `aecli` executable is.

The AnimationEditor has no MCP server. Agents use `aecli` to work with animation files. The MCP server on this documentation site only searches the documentation.
