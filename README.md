# Inkventors

**Write a word and watch it come to life.** A 2.5D puzzle game in Unity, inspired by
*Scribblenauts*: the player types a noun and the object appears in the world, in 3D, with its own
physics and behavior, ready to solve the level's challenge.

![Free lab: dinosaur, ladder, bird, bear and monkey, all created from words](Docs/images/laboratorio.png)

> **A test project.** Inkventors was built to test how far the **[Meshy AI](https://www.meshy.ai/)
> API** (3D model generation) and **[Claude Code](https://claude.com/claude-code)** (Anthropic's
> coding agent) can go together: can you make a 3D game, with its own art, code and playable levels,
> at a speed that would not be possible otherwise?

> 🇧🇷 **The game is in Portuguese.** Words are typed in Portuguese (*dinossauro*, *árvore*,
> *cachorro*), and the interface, level titles, hints and NPC lines are in Portuguese too. The
> table under [Words to try](#words-to-try) has a few to start with.

<!-- VIDEO 1: trailer / overview (30–60 s) -->
> 🎬 **Video: the game in action** — *coming soon*

---

## The idea

Claude Code wrote the game and, through Meshy's MCP server, also generated the art: concept
images, textured 3D models and rigs. Through the Unity command line it opened the editor, played
the levels, took screenshots to check the result and ran the tests. I decided what the game would
be, the art direction and the mechanics, tested everything by playing it, and did by hand the part
the API does not cover yet (rigging animals on the Meshy website).

Most of what is here was built **in four days** of work:

| | |
|---|---|
| Generated, playable 3D objects | **38** (animals, food, tools, furniture, terrain...) |
| Animated characters | **2** (hero and farmer, with walk, run, jump, ladder climb and carry) |
| Levels | **7** (6 with goals + a free sandbox lab) |
| C# code | **~6,000 lines** (game, editor tools and tests) |
| Average art cost per object | **~21 Meshy credits** (image + 3D model) |

## What you can do

- **Write to create.** Any word in the catalog, including synonyms and variants (*dino*,
  *tiranossauro*, *t-rex*), creates the object, which follows the mouse until a click places it.
  Spots where it does not fit turn red.
- **Properties instead of special cases.** Behavior comes from catalog properties (`carregavel`
  carryable, `comida` food, `inflamavel` flammable, `apaga_fogo` puts out fire, `elastico` bouncy,
  `explosivo` explosive, `voa` flies...). A new property works for every object that has it: the
  torch burns the crate, the bucket puts out the campfire, the bomb breaks the cracked wall, the
  trampoline launches whoever jumps on it.
- **Click to interact.** Like in Scribblenauts, a click opens the object's menu with its picture,
  name and what you can do with it: carry it, feed an animal, hand it to an NPC, board the balloon.
  The character walks there on its own. Press and drag moves created objects.
- **Animals with a mind of their own.** They wander, smell the food they like, walk to it and eat
  it holding it in their mouth. The angry dog blocking the path moves away if it gets some meat.
- **Levels with more than one solution.** The gate opens with a key or with something heavy on
  the pressure plate, or the wall next to it falls to a bomb.

![Object menu: the player holds a cake and can feed the bear ("Alimentar")](Docs/images/menu.png)

<!-- VIDEO 2: solving one level in different ways -->
> 🎬 **Video: one level, many solutions** — *coming soon*

## How Claude Code and Meshy work together

```
 new word
     │
     ▼
 1. Concept image ────── Meshy image-to-image (nano-banana-2) with 3 reference images,
     │                     so every object shares the same low-poly style
     ▼
 2. 3D model ─────────── Meshy image-to-3d (Smart Topology, ~3,000 polygons, textured)
     │
     ▼
 3. Unity prefab ─────── editor tool written by Claude Code: normalizes the height, applies the
     │                     shared shader, builds the physics and, if the model has a skeleton,
     ▼                     the animation
 4. Catalog ──────────── one entry in ObjectCatalog.json: words, size, weight, properties
     │
     ▼
 playable
```

Everything is reproducible: the Meshy task IDs are stored, and the **Inkventors → Rebuild
Objects** menu rebuilds every prefab from the models.

![Concepts generated for the first batch: characters and objects in one style](ArtSource/Concepts/_folha_aprovacao.png)

## Technical highlights

- **Code-driven animation for skeletons without clips.** Meshy's *Smart Rig* only provides bones.
  The game works out from their positions which ones are legs, arms, tail and neck, and animates
  them procedurally: alternating steps with flat feet on the ground, body lean, a waving tail,
  flapping wings. On the T-Rex it adds new tail and jaw bones and uses the texture color to keep
  the upper teeth attached to the head.
- **Meshy animations fixed frame by frame.** The walk cycles generated on the website left the
  animals floating, shrinking or with a foot sunk into the ground. A corrected copy of each clip
  keeps the body over its rest pose and the feet on the ground in every frame.
- **One shader for everything.** `FlatLit` computes each triangle's normal from screen-space
  derivatives, so any model (from Meshy or generated in code) gets the same low-poly facets.
- **Procedural backgrounds.** Gradient sky, hills, snowy mountains, trees and clouds are generated
  in code for each level, with four themes and fog for depth. They cost no credits.
- **Live object picture.** The menu renders the clicked object alone, on its own layer, in the
  pose it is in at that moment.

![Background themes: sunset and mountains](Docs/images/temas.png)

<!-- VIDEO 4: animals walking and eating (T-Rex, bear, monkey, rat) -->
> 🎬 **Video: animated animals** — *coming soon*

## Running the project

1. **Unity 6000.3.27f1** (URP) and **Git LFS**, since models and textures are stored in LFS:
   ```bash
   git lfs install
   git clone https://github.com/leonardogabreu/Inkventors.git
   ```
2. Open the folder in Unity Hub, then the scene `Assets/Scenes/Levels/Laboratorio.unity` (or
   `Fase01_PrimeirosTracos.unity` to start from the first level).
3. Press Play. Controls: **A/D** walk, **Space** jump, **W/S** climb ladders, **Enter** write a
   word, **click** for the object menu, **press and drag** to move objects.

Editor tools live in the **Inkventors** menu: *Rebuild Objects* (prefabs + catalog),
*Build Characters* and *Build All Levels* (levels are assembled in code).

### Words to try

| Type | Get | | Type | Get |
|---|---|---|---|---|
| `dinossauro` | dinosaur (T-Rex) | | `escada` | ladder |
| `cachorro` | dog | | `balão` | hot-air balloon |
| `urso` | bear | | `trampolim` | trampoline |
| `macaco` | monkey | | `tocha` | torch |
| `bolo` | cake | | `balde` | bucket |
| `carne` | meat | | `bomba` | bomb |
| `árvore` | tree | | `chave` | key |

Accents are optional (`arvore` works) and plurals are understood (`árvores`).

### Levels

| # | Title | Goal |
|---|---|---|
| 1 | *Primeiros traços* (First strokes) | Reach the star on the high platform |
| 2 | *A fazendeira faminta* (The hungry farmer) | Bring the farmer something to eat |
| 3 | *Fogo no túnel* (Fire in the tunnel) | Put out the campfire blocking the tunnel |
| 4 | *O vão* (The gap) | Cross the hole to reach the star |
| 5 | *O portão* (The gate) | Get past the gate and the wall, more than one way |
| 6 | *O guardião* (The guardian) | Get the angry dog out of the way |
| 7 | *Laboratório livre* (Free lab) | Write anything and experiment |

## Structure

```
Assets/Scripts/Runtime   game: player, objects, properties, animals, menu, backgrounds, HUD
Assets/Scripts/Editor    tools: prefabs from models, characters, levels
Assets/Art               Meshy models, shaders, materials
ArtSource                word catalog, style guide, concepts and Meshy IDs
Docs/GAME_DESIGN.md      controls, properties, levels and word batches (in Portuguese)
```

## Next steps

- Spelling help: "did you mean *cachorro*?" when a word is almost right.
- NPC requests told by description instead of by name ("something yellow to eat"), with voiced
  lines.
- A word album that collects every object the player has discovered.
- Adjectives ("a **small** bear", "a **heavy** rock"), with a slot already in the object menu.
- More words: farm animals (a horse to ride and feed), scenery and buildings.

---

An independent project with no affiliation to *Scribblenauts* or its owners; it is only the
inspiration. 3D models generated with [Meshy AI](https://www.meshy.ai/). Code written with
[Claude Code](https://claude.com/claude-code).

Made by [@leonardogabreu](https://github.com/leonardogabreu).
