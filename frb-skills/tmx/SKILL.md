---
name: tmx
description: "Tiled .tmx levels in FlatRedBall2, made and edited with tmxcli. Triggers: creating or resizing a level, placing collision tiles, slopes, spawn markers, adding layers or tilesets, base.tmx, StandardTileset, GameplayLayer, tile classes."
---

# TMX Map Files in FlatRedBall2

Create and edit maps with `tmxcli`. Never write tile data by hand. This skill covers what FlatRedBall2 does with a map; loading one in a screen is in the `levels` skill, and reloading an edited one while the game runs is in `content-hot-reload`.

Scaffold a small valid map with one of each tile class and marker the code uses, then tell the user to open it in Tiled and design the level. Build a full level only when the user asks for one.

## Getting tmxcli

- **Windows:** unzip https://github.com/vchelaru/tmxcli/releases/latest/download/tmxcli-win-x64.zip and call `tmxcli.exe` by its full path.
- **macOS, Linux:** clone https://github.com/vchelaru/tmxcli, run `dotnet build src -c Release` (.NET 10 SDK), and call `src/bin/Release/net10.0/tmxcli`.

Read its guide before the first edit: `SKILL.md` in the zip, or `.claude/skills/tmxcli/SKILL.md` in its repo. `tmxcli <command> --help` has every option.

## Starting files

`base.tmx`, `StandardTileset.tsx` and `StandardTilesetIcons.png` belong together in the game's `Content/Tiled/`. Projects made with `dotnet new frb2-desktop` or `frb2-multiplatform` have them there already and copy `Content/` to the output. In the engine repo they are in `.claude/templates/Tiled/`. In any other project, copy them from [that folder on GitHub](https://github.com/vchelaru/FlatRedBall2/tree/main/.claude/templates/Tiled) and add this to the `.csproj`:

```xml
<ItemGroup>
  <Content Include="Content/Tiled/**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

`base.tmx` is 30×20 cells of 16×16 pixels with one layer, `GameplayLayer`: a room with solid walls and an empty inside.

**Match the casing of file names exactly** in `<tileset source>` and `<image source>`. A mismatch loads on Windows and macOS, then fails on Linux and most web hosts. tmxcli doesn't report it.

## Commands for common jobs

Cells are `x,y` from the top left, starting at 0. Edit commands take the input and output path, which may be the same file.

| Job | Command |
|---|---|
| New level | `tmxcli new-map Level1.tmx --like base.tmx --size 60,34 --keep-border` |
| Make a level bigger, walls included | `tmxcli insert Level1.tmx Level1.tmx --columns 10 --at 15` (or `--rows`) |
| Place tiles by class | `tmxcli set Level1.tmx Level1.tmx --layer GameplayLayer --box 10,20,6,1 --type JumpThroughCollision` |
| Place one exact tile, flipped | `tmxcli set Level1.tmx Level1.tmx --layer GameplayLayer --at 29,32 --tile StandardTileset:11 --flip H` |
| Add an art tileset | `tmxcli map-tileset Level1.tmx Level1.tmx --add Cave.tsx` |
| Add an art layer | `tmxcli layer Level1.tmx Level1.tmx --add Background --below GameplayLayer` |
| Add an object layer | `tmxcli layer Level1.tmx Level1.tmx --add Entities --objects` |
| Place a spawn marker | `tmxcli object Level1.tmx Level1.tmx --add tile --group Entities --cell 4,32 --tile StandardTileset:29` |
| Paint a hill like one at `10,14`, collision included | `tmxcli block Level1.tmx Level1.tmx --like 10,14,4,5 --box 3,14,4,5` |
| Draw terrain of any shape | `tmxcli terrain` on the art tileset once, then `tmxcli paint` |
| List tile ids and classes | `tmxcli tileset StandardTileset.tsx` |
| Check the result | `tmxcli render Level1.tmx look.png --collision --grid --type Ladder`, then look at the picture; `tmxcli objects Level1.tmx`; `tmxcli check Level1.tmx` |

- `resize` adds empty cells at the edge and leaves the old wall standing inside the room. Use `insert` for a walled level.
- `render --collision` and `check` cover classes that end in `Collision` or have a shape. Add others the game collides with, such as `--type Ladder`. Collision objects on object layers aren't drawn; `objects` lists them.
- While `GameplayLayer` is hidden and there is no art yet, `check` lists every wall as collision without terrain. That is expected.

## Tile classes

Refer to a tile by its **tile ID**, the number Tiled and tmxcli show, when talking about its shape or class.

- **Collision classes** (`SolidCollision`, `JumpThroughCollision`, `Ladder`) go on tile layers. `GenerateCollisionFromClass` turns them into shapes.
- **Entity classes** (`Coin`, `PlayerSpawn`, `Boss`, `BreakableCollision`) go on an object layer, or are painted on a tile layer for rows of them. `CreateEntities` spawns one entity from each and removes the source. The `levels` skill has the call order when one class feeds both.

Several tiles can share a class. For walls use `--tile StandardTileset:0`, the plain `SolidCollision` block; `--type SolidCollision` fails once the map uses a second tile of that class. `Coin` is on 28 and 97, so pass one with `--tile`; 97 is the one with a picture. **Tiles 28 (`Coin`) and 29 (`PlayerSpawn`) are fully transparent**, so neither Tiled nor `render` shows them. Tell the user where such a marker is.

## Layers

- **Keep the name `GameplayLayer`.** The engine puts that layer at Z = 0 and spaces the other tile layers 1 apart in file order, so entities at Z = 0 are drawn level with it.
- **All collision classes share `GameplayLayer`.** Don't add a layer per class; `GenerateCollisionFromClass("Ladder")` already filters by class.
- **Keep the border walls** from the template, so the player can't leave the level. Add tiles inside them.
- **Art goes on its own layers** with its own tileset. Once there is art, hide the collision with `tmxcli layer ... --hide GameplayLayer`; hidden layers still make collision.

`TileMapLayer.Color` and `Alpha` tint and fade one layer at runtime, starting from Tiled's `tintcolor` and `opacity`. Loop over `map.Layers` to fade the whole map.

Tile animations play for maps added with `Screen.Add(tileMap)`. They follow `TimeScale` and stop while paused.

## Slopes and partial tiles

A tile without a shape collides as a full cell. `tmxcli tile` gives it another shape, in every map that uses the tileset:

```
tmxcli tile Cave.tsx Cave.tsx --id 20 --type SolidCollision --polygon "0,12 16,8 16,16 0,16"
tmxcli tile Cave.tsx Cave.tsx --id 21 --type SolidCollision --shape bottom-half
```

- StandardTileset has slopes on tiles 11, 12 and 13, and half blocks on 76, 107, 109 and 140. Flips and rotations carry over to the collision, so one slope tile serves all directions.
- Points are pixels from the tile's top-left corner with Y down. The engine converts them to its Y-up world.
- **Fill the solid part below the slope**, down to y=16. A thin wedge such as `0,12 16,8 0,16` leaves a hole at the bottom right that things pass through.
- For platformer floors, set `SlopeMode = PlatformerFloor` on the player's **collision relationship** (see `collision-relationships` and `platformer-movement`).
- A tile can have several rectangles, but a second polygon throws at load. Ellipses and polylines are ignored, so a tile with only those collides as a full cell.
- Neighboring shapes whose sides line up act as one surface. Where a short shape meets a taller full block, the block's side stays solid.

## Collision from an object layer

`GenerateCollisionFromClass` and `GenerateCollisionFromProperty` also use **rectangles and polygons** drawn on object layers, for walls that don't follow the grid. They skip tile objects, and passing `layerName` skips object layers altogether.

```
tmxcli object Level1.tmx Level1.tmx --add rectangle --group Entities --cell 6,30 --size 32,16 --type SolidCollision
```

- They can be any size and span many cells.
- tmxcli can't rotate objects; rotate them in Tiled. Tiled rotates an object around its own `x,y` position, so a rotated shape isn't where rotating around its center would put it.

Generated shapes move with `TileMap.X`, `Y` and `CenterOn`. To list them, use `TileShapes.Rectangles` and `TileShapes.Polygons`, with `.ToList()` if the loop adds or removes shapes.

## Entities from objects

- A tile object takes its class from its tile. Any other shape, such as a point or rectangle, needs `--type` on the object itself. Tiled's `type` and `class` attributes both work.
- `--prop Worth:int=50` sets a custom property, which `CreateEntities` copies to the entity's `Worth` property. The type must match (see `levels`).
- `TileMap.GetObjectLayerData(layerName)` reads objects as plain data: place, size, class, points and properties. It ignores rotation.
