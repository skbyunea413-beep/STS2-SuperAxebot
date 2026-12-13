# Workshop screen preview

Shows the "Modify" (개조) screen without starting the game, plays a short scripted visit and saves pictures of
it to `art/render/workshop/`. It compiles the same files the mod ships (`SuperAxebotCode/Workshop/View`).

Needs these copied from an unpacked copy of the game, keeping their paths (they are not committed):

- `addons/spine` — the Spine runtime the game uses
- `animations/monsters/{axebot,stabbot,zapbot,guardbot,noisebot}` — the Axebot and the bots it borrows pieces from,
  and the same for every other donor named in `WorkshopGrafts` (`mecha_knight`, `flail_knight`, `turret_operator`,
  `punch_construct`, `fabricator`, `torch_head_amalgam`, `crossbow_ruby_raider`, `magi_knight`, `hunter_killer`,
  `globe_head`, `sewer_clam`): the `.atlas`, `.png` and `.skel` of each
- for the weapon demos and Final Output, `animations/monsters/battleworn_dummy/battleworn_dummy.{atlas,png,skel}`
- `images/ui/reward_screen/*.png`, `images/ui/hover_tip.png` — the game's panel art (plain boxes are drawn without it)
- for the tabs and the paint page, the settings screen's art: `images/packed/common_ui/settings_tab_selected.png`,
  `settings_tab_stroke.png`, `images/ui/combat/health_bar_bg.png`, `images/ui/tiny_nine_patch.png`,
  `images/atlases/ui_atlas_0.png`, `ui_atlas_1.png` and
  `images/atlases/ui_atlas.sprites/{scrollbar_train_large,checkbox_ticked,checkbox_unticked}.tres`.
  After copying new pictures in, import them once:
  `<godot> --headless --path tools/workshop_preview --import`

Run from the repository root:

```
pwsh tools/workshop_preview/run.ps1
```

Modes (`pwsh tools/workshop_preview/run.ps1 play`):

- no argument: plays a scripted visit and saves snapshots to `art/render/workshop/`
- `play`: opens the screen in a window to click around in
- `perf`: plays the scripted visit with the screen's refresh lock off and prints the average and worst frame
  time of every half second, plus how often the garbage collector ran
- `arms`: saves each arm alone on a see-through background to `art/render/arms/` (source for the icons).
  It prints leak messages and a crash trace as it exits; the pictures are already saved by then.
- `head`: saves the whole Axebot and its head alone to `art/render/head/`, the reference shown to an image
  model when asking for new heads (`art/tools/runware_heads.py`). Exits the same noisy way as `arms`.
- `skins` renders full-body costume thumbnails to `SuperAxebot/images/skins` and takes workshop
  snapshots while switching costumes and restoring the underlying equipment. For a combat clip add
  `--skin=singer` or `--skin=encore` after Godot's `-- --move=final_output`.
- `move faceoff` films the two Axebots' opening exchange at normal speed.
- `move final_output` films the head turn, axe sweep and hammer rush against the training dummy at X=3.
- `move great_eruption`, `move rocket_punch`, `move barrier`, `move drill_break`, `move buddy_barrage`, `move truck_rush` or `move buddy_gulp`: films one of the Axebot's moves (`SuperAxebotCode/Moves/View`)
  on a bare stage to `art/render/moves/<move>.mp4`: three takes, the last one repainted. Uses the engine's
  film-writing mode and ffmpeg. The screen shake in the film stands in for the game's. Exits the same noisy
  way as `arms`.
