# Super Axebot (잘라봇 플레이어블)

A Slay the Spire 2 character mod: the Axebot (잘라봇, an Act 3 monster) as a playable character.
Built on BaseLib, from the `alchyrsts2charmod` template. Supports Stable `0.111.0+`, `0.114.0`, and Public Beta `0.115.0+`.

- **Steam Workshop (Character Mod)**: https://steamcommunity.com/sharedfiles/filedetails/?id=3851812626
- **AXEBOT AI (SpireAdvisor Add-on)**: [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854232465) · [GitHub](https://github.com/skbyunea413-beep/STS2-SuperAxebot-Advisor)

## AI A10 Tier Lists (`v0.1.31` · Model `v34697` · 200 Games)

Measured empirically via 200 full Ascension 10 greedy EMA runs (`36.0%` win rate, `38.3` mean floor) with the **1.14B-sample** Super Axebot SpireNet AI (`v34697`).

### 01. Collectible Cards (85)
![Super Axebot Cards Tier List](docs/tierlist_v0131/tierlist_01_cards.png)

### 02. Arm Parts (22)
![Super Axebot Arm Parts Tier List](docs/tierlist_v0131/tierlist_02_arm_parts.png)

### 03. Relics (11)
![Super Axebot Relics Tier List](docs/tierlist_v0131/tierlist_03_relics.png)

### 04. Boss Discs (9)
![Super Axebot Boss Discs Tier List](docs/tierlist_v0131/tierlist_04_boss_discs.png)

## Direction (nagis, 2026-12-03)

- Tone: deliberately absurd, over-the-top parody of super-robot shows (Super Robot Wars, Gurren Lagann,
  GaoGaiGar, Evangelion). Homage only: original names, drawings and sounds, nothing copied from those works.
- Strike and Defend are Eternal (cannot be removed). Arms strengthen them, and arms are swapped at rest sites:
  parts are installed for good, there is no per-combat swapping.
- Every boss kill should play a "weapon get!" staging followed by a staging of using the weapon (built for all
  nine boss discs, see Weapon get).
- Companion summons: like the Necrobinder's Osty in spirit, but with a completely separate resource.
- Bond cards: combination moves with a companion (for example a synchronized kick).
- Staging is meant to be needlessly high quality; a separate staging engine that exports to Godot is under
  consideration.

## State

The character is selectable, uses the vanilla Axebot rig mirrored to face right, and starts with 4 Strike,
4 Defend (both Eternal), The One-Two, Boot Up and the Toolbox relic. Everything not overridden in
`AxebotCharacter` is borrowed from the Ironclad as a placeholder.

**Arms** (`SuperAxebotCode/Parts`). The Axebot has two shoulders. The axe arm powers every Strike, the hammer
arm every Defend; each shoulder always carries one arm, the basic one giving nothing. An arm is a vanilla
enchantment put on all four cards of its kind, so which arm is docked is read back from the cards, and the
arms owned are saved on the Toolbox. Every arm wears another monster's piece on the real Spine rig (a
`WorkshopGrafts` entry: the donor rig, the pictures to show, the bone that lands on the arm's end, and a size,
turn and shift found by eye with `run.ps1 arms`).

Arms have a rarity (`AxebotPart.Rarity`), which determines how often an arm appears in a draw. Each part is
drawn by weight, Common 6, Uncommon 3, Rare 1, never the same arm twice. The four arms the mod began with are
the strong ones and Rare (the user: "지금 있는것들을 레어로"); the second and third batches are plainer. The
effects and numbers of the second and third batches are a first proposal, not yet played.

| Arm | Shoulder | Rarity | Piece | Effect |
| --- | --- | --- | --- | --- |
| Spike 가시 | axe | Rare | Stabbot | 1 Vulnerable to the target |
| Prong 전극 | axe | Rare | Zapbot | damage +4 |
| Shield 방패 | hammer | Rare | Guardbot | Block +4 |
| Speaker 스피커 | hammer | Rare | Noisebot | 1 Weak to all enemies |
| Blade 칼날 | axe | Common | Mecha Knight's sword | damage +2 |
| Flail 철퇴 | axe | Common | Flail Knight's flail | 3 damage to a random enemy |
| Gun 기관포 | axe | Uncommon | Turret Operator's gun | 2 damage to all enemies |
| Fist 주먹 | hammer | Common | Punch Construct's fist | Block +2 |
| Gripper 집게 | hammer | Common | Fabricator's gripper | 3 Block next turn |
| Lantern 등불 | hammer | Uncommon | Torch Head Amalgam's lantern | 대분화 damage +2 this combat |
| Crossbow 석궁 | axe | Common | Crossbow Raider's crossbow | 4 damage to the enemy with the lowest HP |
| Lance 기창 | axe | Common | Magi Knight's jousting pole | 2 Block |
| Stinger 독침 | axe | Uncommon | Hunter Killer's tail | 2 Poison to the target |
| Bomb 폭탄 | hammer | Uncommon | Magi Knight's bomb | Flame Barrier 3 (hurts back whoever attacks this turn) |
| Globe 전구 | hammer | Uncommon | Globe Head's globe | 2 Vigor |
| Clam 조개 | hammer | Common | Sewer Clam's shell | 1 Plating |
| Tusk 엄니 | axe | Uncommon | Tracker Raider's boar head | If companion is alive, companion also deals 2 damage to the target |
| Ghost Blade 유령검 | axe | Rare | Spectral Knight's sword | Ignores Block (`ValueProp.Unblockable`) |
| Raider Axe 습격자 도끼 | axe | Common | Axe Raider's axe | +8 damage the first time this card is played each combat |
| Living Shield 산 방패 | hammer | Uncommon | Living Shield's shield | Stock 2 |
| Cube 큐브 | hammer | Uncommon | Cubex Construct | Barrier 2 (or raise Barrier by 2 if already active) |
| Crusher 압축 | hammer | Uncommon | Kaiser Crab's crushing claw | First time this card is played each combat, add 1 Scrap to Hand |

The flail's, the gun's and the crossbow's damage is dealt apart from the Strike (unpowered, no card as its
source), so nothing adds to it; the lance's Block is unpowered in the same way. The third batch's other four
arms hand out the game's own powers. A piece the donor only draws during a move (the Magi Knight's pole and
bomb) is named in the graft as "slot=drawing". A borrowed piece hangs under a helper node (the runtime's
SpineSlotNode) on the picture it replaces, so it is drawn where the axe or the hammer was: the far (hammer)
arm's piece behind the body and the near arm. (It used to be a plain child of the sprite, drawn over the
whole body, the far arm's piece over the near arm's whenever it was put on last.)
Two helper nodes on one picture take turns, frame by frame, at saying what the picture is drawn with (the
runtime re-sorts them every frame and asks the first). The painter has a helper on every painted picture, so
any other helper on one (the head mount's, the arms' seats, the furnace hatch's) must carry the same paint
material, or the piece shows painted on one frame and in factory colours on the next: the head did, in the
workshop, until 2026-12-06. A still picture does not show it. To look for it:
`<godot> --path tools/workshop_preview --resolution 1920x1080 --write-movie <folder>.png --fixed-fps 60 -- --paintlook=0.55,0.2`
saves the paint page frame by frame, and `python tools/workshop_preview/flicker_measure.py <out> 60 170 <folder>...`
scores how much each pixel jumps between frames and saves a map of where (compare with `--paintlook=0,0`).
A new arm needs: its class in `Parts`, a `PartCard<T>` in `Cards/Parts`, its texts in
`enchantments.json` and `cards.json` (the card's first line is its rarity, written into the text), an icon
and a card picture, and for the preview its donor's files copied into
`tools/workshop_preview/animations/monsters`. `python art/tools/make_icons.py arms2` (or `arms3`) makes a
batch's icons and its card pictures, which are stand-ins (the real arm on red) until painted like the first
four. All three batches' cards are painted now (third batch: 2026-12-05), so do not run `arms2`/`arms3` again
without need: it writes the stand-ins over the paintings. All four batches (22 arms total; fourth batch of six
documented in `docs/arms_batch4.md` with painted cards from `parts5`/`parts6`) are now implemented in the game.
`run.ps1 arms` also saves the whole Axebot wearing each
pair (`art/render/arms/worn_*.png`). `DualBurst` names the
first four arms by type and knows nothing of the others.

**Modify** (개조, `SuperAxebotCode/RestSite`, `SuperAxebotCode/Workshop`). The furnace adds a free rest site
option beside Rest and Smith. The workshop always opens on the Parts tab, including while wearing a skin.
Click a stored arm to swap it with the equipped one. Scroll to see more than five stored arms.

**Co-op.** Axebot events and Modify are available in solo play and when everyone plays Axebot.
All-Axebot parties start with basic arms. At the first eligible Act 1 question mark, each player
independently draws one part for free or spends 8 HP for one Strike part and one Defend part at
Dead Stock. If either slot is exhausted, the draw uses the remaining unowned parts.
Each draw uses that player's reward RNG and goes into storage. Mixed parties keep the auto-equipped starting pair and skip these
events and Modify.
The game synchronizes both equipped arms for each owner. Each player keeps their own cosmetic unlocks.
The party receives the equipped skin, head and paint at launch, on changes and when someone rejoins.
Combat sprites, reserves, rest site seats and merchant figures use their owner's appearance.
The Honeycomb Furnace uses separate option indices for the head and wax payouts in co-op.

The workshop screen (`Workshop/View`) uses the Godot engine only, never the game's classes, so the same files
run in the game and in `tools/workshop_preview`, which shows the screen without starting the game. Loose arms
are whole Axebot rigs showing one limb; all of them are built when the screen opens and then only moved
(building, hiding or re-parenting a Spine sprite mid-swap is a visible hitch), and the names of Spine calls
are made once (`AxebotRig.Method`) because a name made per call piles up garbage.

**Paint** (도색, `Workshop/View/AxebotPaint.cs`, `PaintPage.cs`, `Workshop/PaintStore.cs`). The Paint tab has
one colour bar for the armour, one for the glow from inside, and a switch that gives the head, arms and legs a
bar each. It costs nothing, is saved in `user://superaxebot_paint.cfg` (this machine, every run) and is put on
the solo character in combat by `AxebotCharacter.CreateCustomVisuals`. Each picture of the rig gets a Spine slot
node carrying a material for its group; inside a picture the glow is told from the armour by its colour.
Turning a colour cannot make white, black or grey, and stone pieces (axe, hammer, toes) stay as they are. The
game's one-second potion splash recolours the whole sprite and will not show on painted pieces.

**Skins** (스킨). In solo play, Abandoned Doll Shop appears while an uncollected costume remains.
All-Axebot parties share the same event pool regardless of their personal collections. Players who own
every skin can only leave. The box unlocks and equips a random missing suit (Stage Bear, Midnight Bear,
Zaku II or Char's Zaku II). The workshop's Skins tab switches suits or restores the original appearance. A suit covers
the head, paint and graft visuals without changing the player's equipment. The other tabs preview
the underlying setup. Unlocks and the current choice persist in `user://superaxebot_skins.cfg`.
The head dealer and disc machine use ordinary event selection. Only Dead Stock retains its forced
first encounter. Costume parts use the original Spine slots in `Workshop/View/DollSkin.cs`.

**Heads** (머리, `Workshop/View/HeadMount.cs`, `HeadsPage.cs`, `Workshop/HeadStore.cs`). The workshop's head
tab lists every head as a tile; clicking one drops it onto the collar. A head is a flat picture on a card, not
a Spine piece: `HeadMount` hides the rig's own head and hangs the card under a Spine slot node on the `head`
slot, so it rides the head bone and keeps the head's place in the drawing order, and gives it the head's paint.
Where a card sits is three numbers in `HeadMount` (`SeatAt`, `Lean`, `Size`). Heads change looks only. Like paint, the choice is saved per machine
(`user://superaxebot_head.cfg`) and worn in combat (`AxebotCharacter.CreateCustomVisuals`).

The pictures are drawn by an image model. The pipeline, each step one script in `art/tools`:

1. `pwsh tools/workshop_preview/run.ps1 head` renders the real robot and its head; `runware_heads.py` puts them
   on one reference picture and asks Runware for a sheet of heads. The look nagis chose (2026-12-04) is
   `--model recraft` (Recraft v4, style taken from the reference): its colour and roughness sit closest to the
   game's own painting, and a picture that is drawn *too well* is wrong here. Six heads a sheet
   (`--grid 3x2 --part N`), not twelve, or shapes come out wrong.
2. `runware_upscale.py --model esrgan` doubles the sheet: same look, crisp rim. (SwinIR stayed soft, P-Image
   repainted the texture.)
3. `cut_heads.py` takes the green backdrop out, repaints the pale rim that enlarging leaves with the colour
   just inside it, and lays each head on a same-sized card with the middle of its collar's underside at one
   spot and its collar one width: `art/gen/heads/cut/`. A head drawn on a thin neck comes out too big that
   way; its name goes in `SMALLER` with how much smaller to make it (duck, hero, tv, toaster, kettle, shark).
   `TOUCH` holds what is done to one head after cutting: the TV's grey screen is repainted in the grates'
   orange with white eyes and mouth and its light spilt onto the casing (`lit_screen`, `SPILL`), so the
   paint shader takes the screen for glow.
4. `pack_heads.py` copies the cards the mod ships into `SuperAxebot/images/heads` and makes the small pictures
   for the tiles. Its list, `HeadStore.Ids` and the names in `rest_site_ui.json` (`head_<id>`) go together.
5. `pwsh tools/workshop_preview/run.ps1 heads`, then `python art/tools/heads_on_body_sheet.py`, shows the robot
   wearing every card in `art/gen/heads/cut`: `art/render/head/heads_on_body.png`. `compare_heads.py` lines
   sheets up at game size.

Fifteen joke heads ship (duck, hero, tv, toaster, kettle, shark, cat, rooster, bucket, traffic_light, skull,
pot, can, cone, flowerpot), and one the Scrap Head Dealer never sells: `hive` (벌집), given only by the Honeycomb Furnace event
(`HeadStore.EventOnly`). A drill was drawn too but has no collar and needs redrawing. The tiles show factory
colours whatever the paint. The set `pairs` of `runware_heads.py` (2026-12-07, one 3x2 recraft sheet, $0.04)
holds heads that pair with things in the mod: the hive two ways (a dome of wax rings, which ships, and the
anvil under poured wax), the merchant's hood, a boar (the tusk arm), the Cubex block and a black hole. All six
are cut (`art/gen/heads/cut`) and shown on the body in `art/render/head/new_heads_on_body.png`; the last
four wait for the user's choice.

The set `found` (2026-12-07) is in the taste of the bucket, the head players wear most: one plain thing worn
as it is, no designed face, crude holes for eyes (pot, can, flowerpot, cone, funnel, mailbox). Recraft drew
these on a dish wider than the thing (two sheets, not used), and with the note in `NOTES` on a thin stub
instead (`found_small_...`). `cut_heads.py --stand` cuts the stub off and stands each on the bucket's collar
ring (`art/tools/head_collar.png`) at the bucket's size. Cut and shown on the body in
`art/render/head/found_heads_on_body.png`. Four ship (2026-12-08: pot 냄비, can 깡통, cone 라바콘, flowerpot
화분), sold by the Scrap Head Dealer like the rest; the funnel and the mailbox do not.

**A worn head or grafted arm in a move.** A head card (`HeadMount`) and a grafted arm (`ArmGraftMount`) are
nodes hung on the sprite, not pictures of the rig, so a move that copies the sprite part by part or hides a
hand's picture has to carry them itself. Fixed 2026-12-07: the part copies of `SpineParts` (동료 흡입, 동료
희생포) and of `BuddyBarrage` count the see-through head pictures as a part when a card is worn, and that
copy wears the card (`HeadMount.CopyTo`); `TruckRush`'s copies of the two hands wear the grafts
(`ArmGraftMount.CopyTo`) while the Axebot's own grafts step aside. `DrillBreak` and
`GoldenHammerBlow` put the graft away (`SetAway`) while the drill or big hammer has the hand's place. The big
hammers are still the rig's own hammer, whatever is grafted. `run.ps1 move <move> -Worn` films a move with a
head card and two grafts put on the way a fight does it.

**Moves** (`SuperAxebotCode/Moves`). Moves of the Axebot's own, beyond the clips its rig came with (attack,
special, sharpen). A move is only the show: a card calls it, it returns when the blow should land, and the card
then does its own damage or effect. Nothing is added to the Spine files. A move is played on the game's
untouched rig from code: bone offsets on top of the idle loop (`View/BonePuppet.cs`, keyed in the move's own
file with `View/MoveCurve.cs`), and effects built from plain engine nodes with every picture made in code
(`View/MoveArt.cs`). `Moves/View` uses the engine only, like `Workshop/View`, so the preview can film a move:
`pwsh tools/workshop_preview/run.ps1 move rocket_punch` writes `art/render/moves/rocket_punch.mp4`
(`great_eruption`, `rocket_punch`, `barrier`, `drill_break`, `buddy_barrage`, `truck_rush`, `buddy_gulp`,
`alloy_awakening`, `black_hole`, `black_hole_strike`, `supernova_defend`, `supernova_reflect`, `gamma_ray`,
`sacrifice_cannon`, `megaton_strike`, `golden_hammer_strike`, `scrap_pouch` or `flourish`).

An effect that reads the screen (the shockwave of `Select/View/SelectImpact.cs`, the hot air of 대분화) needs a
`BackBufferCopy` of its own right before it. The engine copies the screen for such a shader only if nothing
copied it earlier in the frame, and the game's screens do; without its own copy the shockwave's ring showed an
old picture of the screen, which the user saw in the game as a flash of inverted colours (Synchro Kick and the
select screen, 2026-12-05). The preview's films now start with such an earlier copy, of a loud green, so an
effect that forgets its copy shows green there. The fix is seen in the preview films only, not in the game.

- 대분화 / Great Eruption (`View/GreatEruption.cs`, called with `AxebotMoveCmd.GreatEruption(owner, target)`):
  the Axebot curls up while the furnace builds, throws both arms wide, the belly grate bangs open and the
  furnace empties itself at the target in one gush of molten metal, then the grate slams shut. 1.75 s, the
  gush arrives at 0.56 s. Its colour is the paint page's inner glow. The card it belongs to is not written:
  what it does is for whoever designs the cards.

- 로켓 펀치 / Rocket Punch (`View/RocketPunch.cs`, called with `AxebotMoveCmd.RocketPunch(owner, target)`,
  then `AxebotMoveCmd.RocketPunchSmash()` and, if the card wants a third moment, `RocketPunchLanding()`): the
  hammer arm is fired off its shoulder and lands on the enemy (0.44 s); lightning like the workshop's jumps
  from the bare shoulder to the arm and reels it in with the enemy on the end of it; the axe arm, wound up
  into a windmill meanwhile, knocks the enemy up off the top of the screen (1.165 s), and it comes down on
  its own spot with a thud (1.89 s): squashed flat for a moment, a small bounce, dust. About 2.6 s. The
  lightning is drawn behind the body: a child of the sprite is always drawn over the rig's pictures, so it
  hangs under a helper node on the rearmost slot (`shadow`). The arm that flies is the rig's own: its root bone is
  carried across the screen (`BonePuppet.Carry`, which asks the runtime to work the skeleton out a second
  time that frame so the arm lands exactly where it is told). The enemy is moved by hand, picture only (in
  the game its `Visuals` node: health bar and intent stay put), and is put back exactly where it was. The
  clock stands still for a moment at each blow. Which arm does what, and one blow or two, are my choices.

- 드릴 돌파 / Drill Break (`View/DrillBreak.cs`, called with `AxebotMoveCmd.DrillBreak(owner, target)` and
  then `AxebotMoveCmd.DrillBreakBlast()`): the big finish. Drills burst out all over the Axebot (0.34 s); it
  holds its axe arm low behind it a moment, drives it up and stops it dead, held high ahead (0.7, the
  "raise" beat; 34 degrees above level, which is as high as the grown drill can point and stay on the
  screen); the axe is gone and a thin drill shoots out of the hand (0.82) and swells at once until it is
  bigger than the Axebot (1.04); the light goes down and it is held there, turning, for a fifth of a second;
  then it is brought down level in one stroke (1.33 to 1.39) and the whole Axebot goes with it; the point
  meets the enemy (1.63) and grinds there, sparks flying, working its way in, and then is through all at once
  (1.97). The enemy turns dark with a spiral at the point of impact. The Axebot lands with its feet
  apart as the drill narrows, lifts the shaft and snaps it back over its shoulder. The explosion at
  2.76 s lights the silhouette from behind. The pose holds for 0.44 s including the impact stop,
  then the drill retracts and the Axebot hops home. The move lasts 4.05 s. At the edge of the screen
  the landing and target shift together to keep the pose in view. The drill shader (`View/DrillProp.cs`)
  turns the thread along the shaft. The arm tracks its angle during both the charge and the finish.
  The screen effects (darkness, streaks and flashes) use
  `View/MoveBackdrop.cs`, which the game side puts on the fight's own layer for effects behind the
  creatures (`NCombatRoom.BackCombatVfxContainer`) and the preview puts on its stage. The name is a working
  one.

- 동료 난타 / Buddy Barrage (`View/BuddyBarrage.cs`, called with
  `AxebotMoveCmd.BuddyBarrage(owner, companion, enemies, plan, onHit)`): for when a companion stands with
  the Axebot (companions themselves are not built yet; the companion is another Axebot, same size and
  design). The Axebot hops in on it, crouches and sends it up in pieces with one uppercut (0.44 s); the
  pieces are thrown and fall under their own weight, each so that it is at a fist when its turn comes, and
  the Axebot steps in under them and boxes them out of the air, hammer and axe in turn, each punch straight
  from the shoulder and sending one piece flat and fast at one of the enemies (first punch about 0.8 s in,
  then one every 0.1 s quickening to 0.06 s); a piece that hits bounces off its enemy like scrap, drops and
  bounces once on the floor; the body comes down last and goes with one wound-up blow; the Axebot hops
  home. About 2.5 s for the usual ten punches (it was 3.3 s: cut down 2026-12-05 at the user's wish, "다
  치기까지의 시간이 좀 걸리고"). While it plays the Axebot is drawn one layer in front
  (`ZIndex` + 1), so the pieces pass behind its arms. The call returns at the uppercut and `onHit(enemy, last)` is called as each piece
  reaches its enemy. A card deals each blow's damage at that moment by waiting for it with
  `await AxebotMoveCmd.BuddyBarrageHit(owner, i, blows)` before blow `i`, and gives its attacks
  `WithNoAttackerAnim()`: left to its own pace, with the game's attack swing for every blow, the card was still
  hitting long after the move was over. That was still not enough: the game rests 0.2 s (0.1 s in fast
  mode) after every hit it deals, so ten hits took two seconds however fast the pieces landed, and the
  damage trailed the show. While the barrage plays, that one rest is skipped (a Harmony prefix on
  `Cmd.CustomScaledWait`, only for the 0.1/0.2 pair, in `AxebotMoveCmd`), and each hit's damage comes as its
  piece lands (the last about 1.8 s in). That pairing has not been seen in the game.
  A companion played on while it is still dropping in (its `respawn` clip takes two seconds), or in the
  middle of its own attack, was taken apart where the clip had it, in mid-air (seen by the user,
  2026-12-05). Before this move and Buddy Gulp, `AxebotMoveCmd.Settle` runs such a clip on to its end in
  0.16 s (`SpineParts.Hurry`): it slams down, and is hit on the ground. The barrage film's second scene
  shows it. Which enemy each piece goes to is `plan` (its length is the number of punches, at most
  16); without one the move deals ten out evenly at random. The companion really comes apart: for each part
  a copy of its sprite is made that shows only that part's pictures, in the companion's paint and pose; the
  original is hidden at the uppercut and stays hidden (`BuddyBarrage.Rebuild()` shows it again). An
  Axebot's ten parts are listed by name; another Spine rig is split by where its bones are (or by a list
  given to `Start`), and anything else, or punches beyond the number of parts, throws plain lumps of scrap.
  The flying pieces are drawn on the fight's layer for effects in front of the creatures
  (`NCombatRoom.CombatVfxContainer`). The name is a working one.

- 변신 돌진 / Truck Rush (`View/TruckRush.cs`, called with `AxebotMoveCmd.TruckRush(owner, target)` and then
  `AxebotMoveCmd.TruckRushHome()`): a joke on combining robots. The Axebot leaps and bursts apart (0.32 s), every joint that has come apart
  spitting short forks of lightning, with an arc now and then jumping the gap, shoulder to arm to hand and
  hip to leg (the only effect: nothing is done to the whole screen, by the user's wish, since a move seen
  every fight would tire). Nothing hangs in the air (also the user's wish): the parts are flung out and
  drop straight back in (from 0.57), one after another, as a badly built truck: the legs lying flat for a
  chassis, the belly grate four times over for wheels, the body sitting on top, the hammer stuck out in
  front as a ram and the axe under it; the head, tossed up at the start, comes down on it last (1.15), and
  each joint's lightning stops as its part lands. It sputters, charges, and at the blow (1.81, where the
  call returns) it is the truck that breaks: the parts fly, bounce and lie about; then they dash home one
  after another and snap on, legs first and the head last (whole at 3.01; about 3.2 s in all: it was about 5 s, and was cut down at the user's wish, most of it from after the blow). The truck's layout came from a sheet of ideas
  drawn by an image model (`art/tools/runware_car.py`, sheets in `art/gen/car/`; the fourth idea of the GPT
  sheet), rebuilt from the Axebot's own pictures. The Axebot's sprite keeps only its body and head, carried
  about by their bones, and never leaves its spot, so the head worn and the paint come along; every other
  part is a copy of the sprite showing only that part, posed as the idle loop's first frame. The name is a
  working one.
- 동료 흡입 / Buddy Gulp (`View/BuddyGulp.cs`, called with `AxebotMoveCmd.BuddyGulp(owner, companion)` and
  then `AxebotMoveCmd.BuddyGulpDone()`): the Axebot throws its arms wide, the belly grate bangs open (0.22 s)
  and the furnace draws breath. The companion in front of it is dragged backward across the floor, leaning
  away with its heels dug in, legs running and arms reaching, yanked and clawing a little back once; it
  is hauled off its feet (0.85) and hangs at the furnace mouth feet first, where it comes apart (from
  1.05): part after part tears off, goes red hot, is drawn out thin and is gone down the hole, the body
  last but one and the head last (all gone at 1.7, where the call returns). The grate slams, the Axebot
  swallows, a puff of smoke comes out of its head, and its axe hand goes round on its belly
  (2.2 to 2.75; about 3 s in all: it was 4.9 s, the companion gone at 2.79, and was cut down 2026-12-05 at
  the user's wish, "동료 빨아들이는것도 상당히 길어"). The draught is drawn as streaks of dusty air between the two of them,
  nothing on the whole screen. The companion is moved as a whole and, if it is an Axebot, by its bones too;
  a Spine sprite is taken apart with `View/SpineParts.cs` (copies of it that each show one part, in the
  same pose; an Axebot's parts are listed by name from the feet up, another rig is split by where its bones
  are or by a list given to `Start`), and anything else goes down in one piece. It is left hidden
  (`BuddyGulp.Rebuild()` shows it again). The name is a working one.
- 배리어 / Barrier (`View/Barrier.cs`, called with `AxebotMoveCmd.BarrierUp(owner)`, then `BarrierHit`,
  `BarrierBreak` or `BarrierDown`): a wall of light thrown up in front of the Axebot, eight-sided rings
  running outward from its middle, all straight edges and sharp corners (no wobble: asked for). It opens at
  0.2 s and stays, while other moves play behind it, until it is told what became of it: a blow it stops
  sends one more ring across it from where the blow landed; a blow that breaks it cracks it like a pane
  (the pieces are cut along spokes and cross-cracks from that point, and carry their bit of the rings as
  they fly); lowered, it fades. It is one shader on a flat sheet, squeezed because the wall is seen from the
  side; its brace, flinch and stagger are on a second layer of the puppet (`BonePuppet.Lean`) so they add
  to whatever other move is playing. When it is hit, breaks or comes down is for the card's designer.
- 초합금 장갑 / Super Alloy (`View/AlloyAwakening.cs`, called with `AxebotMoveCmd.AlloyAwakening(owner)` and
  then `AxebotMoveCmd.AlloyAwakeningDone(owner)`; asked for 2026-12-06: seven gems of seven colours circle
  it, a rainbow flash like a prism, a burst of power, a pose, gold for a moment). Seven cut gems come up
  round the Axebot one after another and circle it, the far half of the ring passing behind it, faster and
  faster while it crouches and shakes; the ring closes in (1.28 s) and goes off (1.6, where the call returns
  and the card's power lands). A short prism flash breaks into a low shock wave. Gold streaks sweep up
  from the feet, with lightning at the shoulders, dust kicked out to either side and stones lifting off the floor.
  It throws its arms out, body and head back, and is gold all over, with one glint running across it; the
  gold leaves from 2.5, the pose is let go at 2.85, all over at 3.6. The gold is in the paint shader
  (`gild` in `Workshop/View/AxebotPaint.cs`: the picture's light and dark turned into shades of gold), so it
  takes the head worn, the arms mounted and the paint job with it. The aura uses overlapping curved
  strokes animated at 15 fps. `ShapeBatch` draws them, the gems, trails, shock wave and sparks without textures.
  The card (`Cards/Rare/SuperAlloy.cs`) is not changed:
  `Moves/AlloyAwakeningLink.cs` puts the move round the card's own code with a Harmony prefix and can be
  deleted once the card calls the two lines itself. The pose is a first guess. Seen only in the preview
  film, not in the game; the sounds are borrowed and unheard.
- 블랙홀 형상 / Black Hole Form, the look (`View/BlackHoleLook.cs`; asked for 2026-12-06: "the hatch opens,
  the black hole sucks it in, it comes out turned inside out, the standing pose itself changes"). The
  change and the standing look (`run.ps1 move black_hole`; `AxebotMoves.BlackHoleLook.Enter()` / `Leave()`;
  it is a state that stays through other moves, like the barrier, not a move). The card
  (`Cards/Rare/BlackHoleForm.cs`) is not touched: `Moves/BlackHoleFormLink.cs` plays the change round it
  (`AxebotMoveCmd.BlackHoleForm` returns as the hole comes up, where the card applies its power;
  `BlackHoleFormDone` waits for the arms), to be deleted once the card calls the two lines itself. The form
  stays on until the fight's body is thrown away. During the entrance (`View/BlackHoleCast.cs`), the Axebot
  bows to inspect its furnace, then recoils as the grate opens (0.18 s). It braces with both feet planted
  and gradually yields to the pull. Its head disappears at 1.0 s and its arms follow at 1.24 and 1.34 s,
  each drawn out thin and turning as it goes (the bones are carried to the furnace mouth and scaled down:
  `BonePuppet` has scale channels for this now); the belly hole closes (1.36) and a black hole swells up
  out of the empty collar (1.5), its ring spinning out; a knot of dust and fire churns at either end of the
  ring, an arm shoots out of each (1.95) and a hand opens at the head of it like a bud; settled at 2.95.
  The star field stays fixed. Short horizontal distortions mark the tearing of the body,
  then two pairs of dark violet and rust-coloured jets spread behind it. These effects
  end by 2.62 s. `Enter(change: false)` skips the struggle and jets and starts at the hole coming up. Standing: the Axebot's head and arms are hidden; a black hole floats over the collar
  with a flat ring of burning streaks turning round it (the far half behind the body, the near half in
  front); two arms come out of the middle of the hole (it is drawn over where they start: the user's
  correction, they first left the ends of the ring), up and over and down round the body. An arm is a
  chain of three lengths hung from the hole, each a soft spring after the one before, so what the body does
  runs down the arm and reaches the hand late ("not stuck on like a sticker"), and the whole arm bends
  slowly in and straightens again. It is drawn as a drift of pieces: a thin body of dust, big pieces of dust
  and fire carried slowly down it, each swelling and turning on its own time, heat running in the fire,
  shards, flecks torn off and a few stars. Each ends in a hand with a thumb and four fingers of two joints
  and a hooked claw, posed from code; the wrist does not work, the fingers do (a wave across them, and now
  and then the hand half closes). The
  hand is drawn as the arm's own stuff, at the user's wish ("more like shimmering particles"): palm and
  fingers are streams with running edges, tongues of fire off their backs, shards carried through to the
  claw tips, flecks coming off. The belly grate hangs open on black. All flat shapes drawn each frame, no pictures. It follows the fourth
  idea of the second concept sheet (`art/tools/runware_blackhole.py --set head`, sheets in
  `art/gen/blackhole/`), which the user picked. A card worn for a head is dragged down with the head and
  then put away (`HeadMount.Away`). Still to do: the warping of the air round it, sounds of its own (the
  borrowed ones are unheard), and what the hands do for 감마선 분출 (감마선 대분화 has its show: see below).
  Seen only in the preview film, not in the game.
- 블랙홀 타격 / Black Hole Strike (`BlackHoleLook.Strike`, `run.ps1 move black_hole_strike`; asked for
  2026-12-06: "both hands clench; a black hole pops out at the middle of the enemy, grows and grows, then
  softly bursts into black particles and is gone"; then "give it impact: the hole's coming should itself
  work as the hit effect; faster; a moment of inverted colour, bang, as it is driven in"). The form's own
  hands play it: the fists shut at once (0.1 s) and are drawn up beside the body, closer in and trembling
  harder as they squeeze, and the ring round the head hole runs faster. At 0.1 s a hole is driven into
  every enemy (a black disc with a burning rim, a small whirl and streaks falling in): it is there at once,
  bigger than it will be, and slammed down to size within a few frames; for 0.07 s everything in a jagged
  star round it is shown in its opposite colours (a shader over a copy of the screen: `BackBufferCopy`
  first, as the game's screens leave an older copy lying about), the hole itself staying black on top;
  long points of fire and of black are thrown straight out; the enemy is knocked back along the floor and
  shaken hard. Then the hole swells, the enemy still shaking, and at 0.56 s (`StrikeBurstTime`) falls apart
  into sixty black and dark violet pieces that drift out, slow, turn and dwindle (gone within 0.85 s; no
  flash), and the hands spring open. The holes are drawn on the fight's effect layer, in front of the enemies. The show does not
  hold the card up (the user, 2026-12-06: "it is a strike, it must not be got in the way of"): the card
  waits only for the holes to land (`StrikeHoleTime`, 0.1 s) and deals its damage
  there; the growing and bursting run on by themselves, each hole on its own clock, so a second strike
  played straight away adds its holes to those still growing and the fists stay shut till the last has
  burst. Nothing cuts it short (`Stop` does nothing). The card (`Cards/Token/BlackHoleStrike.cs`) is not
  touched: `Moves/BlackHoleStrikeLink.cs` plays `AxebotMoveCmd.BlackHoleStrike` before it, to be deleted
  once the card calls it itself; the card's own slash effect still shows on the hit. If the look is not on
  when the card is played (a fight picked up half way), it is put on first without the change. Seen only
  in the preview film, not in the game.
- 초신성 수비 / Supernova Defend (`BlackHoleLook.Guard`, `run.ps1 move supernova_defend`; asked for
  2026-12-06: "the whole body shines white for a moment and it spreads out over the surface with a white
  film at its head"). A soft light spreads out from the middle of the body over everything the Axebot has
  (the body, the legs, the ring, the arms out to the hands) in about half a second, a slightly brighter film
  at its head; what it has passed glows gently, and the glow dies away (1.15 s in all). The black of the
  holes stays black. Nothing is drawn in the air: the first take (a hard flash of red, green and blue all
  over, bands of those colours and a ring of them going out through the air) hurt the user's eyes ("no
  shock wave; just the body glowing gently, as if spreading over its surface"). The arms are drawn in a
  little before the body meanwhile. The light is added by the paint shader (`AxebotPainter.NovaCode`:
  `nova_at`, `nova_reach`, `nova_wide`, `nova_power`, `nova_film`), and by the same code in a small shader
  on what the form draws itself, so one front runs over both. The card (`Cards/Token/SupernovaDefend.cs`)
  is not touched: `Moves/SupernovaDefendLink.cs` starts the light as the card is played and does not hold
  it up. Seen only in the preview film, not in the game; the sound is borrowed and unheard.
- 초신성 수비's reflection burst (`BlackHoleLook.Reflect`, `run.ps1 move supernova_reflect`; asked for
  2026-12-06 with a picture of four RPG-style elemental bursts: "one like the fourth, in our colours, out
  of the middle of the Axebot's body round a core, with a ribbon-like shock wave wound round it and
  smoke"). A black core with a burning rim and a four-pointed star pops out at the middle of the body
  (a ball of fire with eight fat tongues burst round it at first; the user had it out: "take out that
  sunflower, petal thing; cleanly, only the lines of the burst"); three ribbons sweep round it on tilted
  rings, passing behind and before it; some seventy thin threads of light whirl round it on flattened
  rings of their own, the inner ones fastest, and thin away; two thin rings and a long thin flare as it
  goes off; splinters. While it lasts the red, green and blue of everything round the body are pulled
  apart sideways (a second screen copy and `SplitShader` over the burst, fading to nothing toward its rim),
  which is where the rainbow comes from. This replaced round puffs of violet smoke, which the user found
  "too casual" and pointed to a film of a glass orb going off instead ("the rainbow burst here is what I
  wanted"): only how it is built was taken from the film (threads whirling, colours split), nothing of its
  pictures. 1.05 s; drawn by the form from code (`Blast`, `Ribbons`, `Threads`), only with the form's look
  on.
  It plays each time the reflection actually throws a blocked hit back, not when the card is played (the
  card keeps its soft light): `Moves/SupernovaReflectLink.cs` repeats the conditions of
  `Powers/SupernovaReflectPower.cs` and starts it without holding the damage up; the power is not touched.
  A hit that lands before the last burst is over starts it afresh. As it goes off, for about four frames,
  everything in a jagged star round the body is shown in its opposite colours, as for 블랙홀 타격 (asked for
  the same day): a screen copy and a flip shader under the burst, which has its own item for that
  (`_burstCopy`, `_burstFlip`, `_burstOn`). Seen only in the preview film, not in the game; the sound is
  borrowed and unheard.
- 감마선 대분화 (Gamma-Ray Eruption), the form's 대분화 (asked for 2026-12-06: "it puts its hands over the
  hatch and gathers a tremendous black cosmic energy between them, then lets it go and fires a laser; smoke
  as if everything round it were being pushed away, the universe showing just as it is inside the black
  laser, tremendous impact and speed, and at the end it bursts and is gone"; with two pictures, used only
  for how such things are built, nothing of them copied). `Moves/View/GammaRay.cs` draws the ball, the beam,
  the smoke and the pieces on the fight's effect layer; `BlackHoleLook.Gamma` starts it and moves the hands
  by what it reads from there (`Cup`, `Gap`, `Back`, `Curl`, `Shake`). 0.85 s of gathering (hands before the
  hatch, one above the ball and one below, wrists behind it; a black ball with stars in it grows, threads of
  light whirl round it, everything near falls in, the air round it darkens; inside the ball the sky winds
  in toward the middle as a whirlpool); then the beam, across the screen in 0.05 s with four frames of
  inverted colour and the colours pulled apart, and there everything stops dead for 0.07 s (the blow
  landing); 0.9 s long, struck three times. The first take's beam had a toothed edge and a sky that stood
  still behind it, and the user: "the impact is a little lacking; the teeth show too much, not this, give
  it the feel of a huge fluid; the universe is static, it looks like a door to another dimension being
  opened; distort it properly, make it pour out, let the flow of the energy be seen; make it look like a
  real laser". So now: its two edges swell and sink in long smooth waves that run down it, each in its own
  time, the whole of it swaying a little; each blow sends a swell down it, and where the swell reaches an
  enemy it breaks over them (a star of light, spray to both sides, a ring), knocking their picture further
  along; drops of it are thrown off the edges and fall behind; two strands of light wind round it. What is
  inside is painted by where each pixel is along and across the stream (`CosmosShader`: `origin`, `way`,
  `girth`, `flow`), not by where it is on the screen: across is bent as on the side of something round,
  so everything crowds toward the edges; stars in three layers run down it as streaks, the near ones
  fastest; thin strands of light and a little cloud run with them and waver; the edge burns violet; black
  everywhere else. Everything else on the screen is dimmed while it fires. Pale rings of pushed air run
  down it, half behind and half before; grey banks of smoke and lines of dust are driven off along the
  floor both ways for as long as it lasts; the hands are thrown wide and the body knocked back hard at
  each firing and jolted at each blow. At the end it swells and breaks into jagged pieces with lit edges,
  each still showing what ran in it, that fly apart and dwindle. Fired again while the beam is out (the card doubled), the
  beam is kept out longer; fired again after, it starts with the ball half gathered. Two things learnt:
  the noise for the clouds must hash its corners in whole numbers (`fract(sin(...))` gave each square its
  own answer for a shared corner, and the squares showed), and smoke that stands still reads as rocks, so
  every bank is on the move for as long as it can be seen. The card is not changed: `Moves/GammaRayLink.cs`
  marks the card's owner while it is played, and `AxebotMoveCmd.GreatEruptionAll`, which the card calls
  before each of its blows, plays `AxebotMoveCmd.GammaRay` for a marked owner. Cost (`run.ps1 bench`): the
  form with the ray going round and round is 1.1 ms a frame against 0.8 ms at rest. Film:
  `run.ps1 move gamma_ray`. Seen only in the preview film, not in the game; the sounds are borrowed and
  unheard.
- 동료 희생포 / Sacrifice Cannon (`Moves/View/SacrificeCannon.cs`, `run.ps1 move sacrifice_cannon`; the
  first of the rare cards' own shows, 2026-12-06: "응, 희생포부터"). The grate bangs open and the companion
  is whipped off its feet and in at the furnace mouth, feet first (0.3 s: the user found 동료 흡입 long);
  the grate slams, the belly swells and rattles with rings closing on it; at 0.98 s the grate is blown
  open and the companion comes out as the shell: its own picture, red hot, flat out, head first, with a
  torn tail of fire on it (a tail on the shell, not a line from the mouth: the line read as a beam), two
  blades of split air before it, smoke and cinders left along the way. It goes through every enemy in the
  line (a burst out of each one's back, a moment's standstill and the colours turned on the first) and
  goes up at the farthest (standstill, colours turned, a burst wider than an enemy with black behind the
  fire, a ring along the floor); the ones it went through go up after it, back toward the Axebot; cogs,
  bolts, plate and the companion's anvil head rain down and bounce. The Axebot, thrown back by the shot,
  skids home, shuts the grate and raises its axe to the fallen. The card is not changed:
  `Moves/SacrificeCannonLink.cs` plays `AxebotMoveCmd.SacrificeCannon` before the card's own code (which
  destroys the companion and deals the damage), to be deleted once the card calls it itself. Cost
  (`run.ps1 bench`): 0.42 ms a frame against 0.41 ms with a companion standing by. Seen only in the
  preview film, not in the game; the sounds are borrowed and unheard.
- 잘라봇 vs 잘라봇 (`Moves/View/AxebotFaceoff.cs`, `run.ps1 move faceoff`). On `CombatBegan` a stock
  Axebot beckons twice with its hammer. The player's Axebot plants its feet, holds a low stance with
  rising embers and relaxes. This checks the enemy model because the standard encounter is
  `AxebotsNormal`. It never delays the turn, repeats on respawn or plays in Instant mode.
- 최종 출력 / Final Output (`Moves/View/FinalOutputRush.cs`, `run.ps1 move final_output`). The Axebot
  looks away and combs its head with the axe while the hammer rattles off at least eight strokes.
  The card still makes one all-enemy attack with X damage beats, ending on the heavy stroke.
  The preview uses the same training dummy as the disc demonstrations.
- 고철 주머니 / Scrap Pocket (`Moves/View/ScrapPouch.cs`, `run.ps1 move scrap_pouch`; the card is
  `Cards/Uncommon/ScrapDredge.cs`, 부품 인양 / Scrap Dredge until 2026-12-08: renamed in the four languages
  only, its class and id are kept for the sake of saves). Asked for by the user when the card became the
  Scrap finisher: "도라에몽마냥 용광로 속에서 고철을 마구 꺼내는듯한 동작 ... 팔을 마구 휘두르며 마구마구
  고철을 던지는 것". The belly grate bangs open (0.1 s) and both arms go round like windmills, the hammer arm
  half a turn behind the axe arm, each turn passing the furnace mouth (where the idle stance has the tools
  anyway: the Axebot has no hands, the tools do the scooping) and letting a piece go 70 degrees on, ahead
  and up. The first piece leaves at 0.3 s and lands 0.2 s later; the gaps run from 0.12 s down to 0.07 s.
  One piece for each of the card's hits flies at the enemy, clangs off it and drops; with each, one or two
  more fly anywhere at all, and all of them lie on the floor a moment before they go. Eight kinds, drawn in
  code (gear, nut, bolt, torn plate, pipe elbow, spring, can, wrench), out of the furnace glowing in the
  paint's inner colour and cold by the time they land. The body leans back and hops with every throw, the
  feet stamp, the head goes every which way; after the last piece the arms run on to the end of their turn
  and the grate slams. About 1.5 s for eight hits, 2 s for sixteen.
  The card is still one attack of that many hits (`WithHitCount`), so the game's hooks before and after an
  attack run once as before; each hit's damage waits for its piece through the game's `BeforeDamage` hook
  (`AxebotMoveCmd.ScrapPouchHit`), and the game's rest after each hit is left out while they do, as for
  동료 난타. The card looks for that hook before using it, in case a game version lacks it: then the hits
  come at the game's pace and the pieces at their own. `AxebotMoveCmd.ScrapPouchEnough` after the attack
  stops the throwing if the enemy went down early. Seen in the preview film only (three, eight and sixteen
  pieces, eight in slow motion, and an enemy that goes down after the second), not in the game.
  The card's picture is take 2 (the user's pick: seen from the side, the axe hooking a cogwheel out, the
  hammer arm throwing a kettle over its shoulder) of the second `python art/tools/runware_cards.py sheet pouch` ($0.084; four
  takes of the one picture, `art/gen/cards/pouch_gpt_20261208_231026_<n>.png`), put in with `place`. The
  first sheet (`..._230632`, $0.083: red, the whole robot, drawn deadpan like the other jokes) was not it;
  the user asked for "파란 배경에 클로즈업 느낌으로 땀을 뻘뻘흘리며 진짜 마구 꺼내는 느낌", so the set is
  blue, close, sweating and crowded with junk, and is not one of `JOKES` (its `NOTES` say how). The fishing
  picture it replaces is `new13`'s fourth.

- 메가톤 타격 / Megaton Strike (`Moves/View/MegatonStrike.cs`, `run.ps1 move megaton_strike`).
  The Axebot turns away with one knee high, plants its foot and pivots back into a horizontal strike.
  `Moves/MegatonStrikeLink.cs` lets the card resolve at contact (0.68 s). After a brief crouch,
  energy erupts from the planted foot (1.045 s) and sweeps forward. The wave is cosmetic.
  The arm stays on the rig throughout. The preview shows two distances and a repainted group shot.
- 황금 망치 타격 / Golden Hammer Strike (`Moves/View/GoldenHammerBlow.cs`, so named because the card's own
  class is `GoldenHammerStrike` and `StockCmd` imports both namespaces; `run.ps1 move golden_hammer_strike`;
  the user, 2026-12-06: a nod to the golden hammers of super robot shows, "a cool mechanical golden hammer
  picture, rockets blasting out of its back as it is brought down, and it explodes"). The hammer arm goes
  up and the hammer in it turns, in a burst of gold, into a golden machine with three rocket bells on the
  back of its head; the rockets light (fire in three coats with bright knots running out along it, smoke
  left where it ended) and shove while the Axebot leans back against it; let go, it comes over on its
  rockets, growing as it comes, takes the Axebot off its feet and along by the handle, and lands on its
  striking foot on the middle of the whole row: a standstill with the colours turned, everything under the
  foot squashed and everybody else thrown up, fire out both ways from under the foot, cracks of gold, slabs
  of floor, lumps of gold, and the furnace's blast (`FurnaceBlast`) four times in gold behind the hammer;
  the rockets drive it in once more and go out, the hammer is gone in a blink of gold, and the Axebot hops
  back to its place. The hammer is a painting, `SuperAxebot/images/moves/golden_hammer.png` (1536 x 688):
  `art/tools/runware_hammer.py` asks GPT Image on Runware for four designs of our own on one sheet
  (described in words only; no show's picture or name goes to the model), and `runware_hammer.py cut
  <sheet> 3` cuts one out, doubles it with Real-ESRGAN and saves it. Sheets and what they cost are in
  `art/gen/hammer/`: the GPT sheet $0.051 (design 3, the anvil-headed one, is in the game), a Recraft
  sheet $0.04 that came out rust red instead of gold and is not used, the doubling $0.0006. Where the grip,
  the foot and the bells are in the picture is written at the top of the move (in parts of its width and
  height): another design needs those measured again. It is shown from a fifth of its size up, so the move
  gives it smaller copies of itself the first time it is wanted. How big it is: held up, as long as there
  is room for above the hand; down, as long as the gap to the enemies, but no taller than leaves the
  rockets in sight, and what it then falls short by the Axebot is taken along (or shoved back, if the
  enemies are too near). The move is gold whatever the Axebot's fire is painted. The card is not changed:
  `Moves/GoldenHammerStrikeLink.cs` plays `AxebotMoveCmd.GoldenHammerStrike` before the card's own code.
  Cost (`run.ps1 bench`): 0.42 ms a frame, the same as standing with a companion. Seen only in the preview
  film, not in the game; the sounds are borrowed and unheard.
- The rest of the rare cards (the user, 2026-12-06: "let's do the rest simply; it is a bit much if
  everything has a show", and then, of a small fire/steel-plate flourish made for them: "not that either;
  apart from 동료 폭파 just use the regular buff motion, the two weapons struck together; only 리미터 해제
  gets steam shooting up and the body burning red"). So: `AxebotMoveCmd.Buff` plays the rig's own `sharpen`
  (the game's "Cast" trigger) and the game's own Axebot buff sound for 이중 분화, 초열 노심, 폭주 엔진,
  비상 출력, 용광로 폭주, 양산 라인, 무한 공장, 역장 변환기, 철벽 요새, 합체 프로토콜, 양팔 공명 and
  예비기 총출동. Two small things are left in `Moves/View/QuickFlourish.cs` (`run.ps1 move flourish`):
  리미터 해제 (1.1 s: the body goes red hot through the paint's `heat`, the air round it wavers, and steam
  shoots out of the head and both shoulders; the steam is the blast's own lumps thrown out as jets, after
  flat strips of it were turned down as "like a sheet, not smoke blowing out") and 동료 폭파 (the furnace's
  blast where the companion stands). Nothing waits for any of it, and none of it is played while a real
  move is running. Which card gets what is the table in `Moves/FlourishLink.cs` (one Harmony prefix on all
  of them; the cards are not changed). Left with nothing on purpose: 철벽 돌격 (the companion's own blow),
  타격=수비 (the game's own blow), 긴급 회수 and 연쇄 점화 (they open a card choice first),
  위상 도약 (the barrier's own coming up). Seen only in the preview film; the hiss is a borrowed
  flamethrower sound nobody has listened to.
- What the black hole form costs to draw (the user, 2026-12-06: "there are a great many particles, low-end
  machines may lag"). Measured with `run.ps1 bench` (real frame times, the screen's refresh lock off, on
  the user's machine): the Axebot alone 0.35 ms a frame and 34 draw calls; the form standing still was
  10.8 ms and 1500 draw calls, 21.5 ms with the reflection's burst, because every piece was a
  `DrawColoredPolygon` / `DrawCircle` / `DrawLine` of its own, and each of those is a buffer made for the
  graphics card and a draw call. Now everything an item draws is gathered by `Moves/View/ShapeBatch.cs` and
  handed over as one triangle array (`RenderingServer.CanvasItemAddTriangleArray`): the form is 0.8 ms and
  38 draw calls, 1.0 ms with the burst, 0.9 ms with three holes. The picture is the same. Rule from now on:
  an effect of many small flat pieces goes through a `ShapeBatch`; it has `Triangle`, `Quad`, `Fan`,
  `Circle`, `Arc`, `Line`, `Place` (for `DrawSetTransform`) and `Flush(item)` at the end of the draw
  handler. Not yet moved over, and not measured: the short moves that still draw piece by piece
  (`AlloyAwakening`, `RocketPunch`, `TruckRush`, `PartDrawShow`); they last a second or two, the form lasts
  the fight.
- A slight hitch when a companion is summoned (the user, same day: "I think it lagged a little"). Not
  reproduced; the game was not run. On this mod's side a new painted Axebot costs under 1 ms to make and
  about 7 ms over its first two frames (`run.ps1 bench`, "companion"), once a fight. The game's own log
  (`%APPDATA%/SlayTheSpire2/logs/godot.log`) shows two things that are not this mod's: every summon loads
  `images/powers/die_for_you_power.png` on the spot ("Asset not cached"), and another installed mod
  (Booba-Necrobinder-Mod, `PatchNecrobinderDeathIdleOnCompleted.Postfix`) throws an exception every time
  any creature's animation ends: 3443 times in one session, each with two stack traces written to the log.
  The companion's `respawn` clip ending is one of those. Nothing was changed for this.
- Synchro Kick's finish (the long version, with the enemy run through and blown up) plays when the blow
  kills the last enemy that counts: minions (`Creature.IsSecondaryEnemy`, which die with their master) are
  not counted, and a minion is never the one finished (2026-12-06; the user met the last boss blow without
  the finish because its minions were still standing). Not seen in the game.

The grate has no bone in the rig, so `View/FurnaceHatch.cs` hides the rig's picture while a move runs and
draws a copy that turns about its hinges, over a furnace mouth painted by a shader. The copy is
`SuperAxebot/images/moves/hatch_door.png`, drawn from the rig with the spine-agent tool:
`render axe_bot.skel --anim idle_loop --time 0 --scale 0.6 --view " -540,940,80,1640" --bg transparent --only "tummy grate"`
(the numbers in `FurnaceHatch` go with that view; the tool writes a label in the picture's bottom left
corner, which has to be rubbed out). The sounds and the screen shake are the game's own for
now (`AxebotMoveCmd`). Seen only in the preview film, not in the game.

**Weapon get** (무기 획득, `SuperAxebotCode/WeaponGet`). When the furnace takes a boss's disc, a show plays over
the game (`WeaponGet/View/WeaponGetShow.cs`, engine only; `WeaponGetFlow.cs` hangs it on
`SuperheatedFurnace.AddDisc` with a patch, so the relic knows nothing of it): a dark room under the game's own
rewards ribbon, the Axebot dropped in big against the forge, the disc with the boss portrait spinning to it and taken through the belly grate
(`Moves/View/DiscIntake.cs`), a burst as its glow turns the weapon's colour, the weapon's name and what it does
written beside it on the reward panel. The camera pulls back to a single Battleworn Dummy. Both the game and
the preview load its Spine rig directly and play its idle and hurt clips. If the rig cannot load, the reward
description still appears and the demo ends there. A click skips to the end.

| Disc | Weapon | Brew | Demonstration |
| --- | --- | --- | --- |
| Vantom | 잉크 대분화 | Ink | Slippery 1 before the shot, then Weak 2 on the dummy |
| WaterfallGiant | 폭포 대분화 | Torrent | The torrent passes through the Axebot's own shield and sweeps the dummy away |
| TheKin | 혈족 대분화 | Flock | One companion stomp for 6 damage |
| CeremonialBeast | 의식 대분화 | Rite | The dummy flies up and the Axebot gains 1 Strength |
| LagavulinMatriarch | 수면 대분화 | Slumber | The dummy sags and loses 2 Strength |
| SoulFysh | 영혼 대분화 | Soul | The beam pierces the dummy's shield and knocks it over |
| EmperorCrab | 갑각 대분화 | Volley | One stronger hit and a braced recovery for 6 Block |
| KnowledgeDemon | 지식 대분화 | Lore | Two cards fly from the draw pile into the hand and the Axebot gains 1 Energy |
| TheInsatiable | 탐식 대분화 | Hunger | Defeating the dummy heals the Axebot for 4 HP |

대분화 itself (`Moves/View/GreatEruption.cs`, looks in `EruptionBrews.cs`): with discs in the furnace their brews
come out instead of molten metal, **all of them together** (the user's direction, since every disc adds its effect):
the stream is strands of each brew wound round one another, the drops and the spray are some of one and some of
another, the newest disc has the largest share (`AxebotMoveCmd.GreatEruption` passes every owned disc). Where it
lands it splashes and the splash is gone at once (`Moves/View/InkBlots.cs`): the user asked for a clean hit that
vanishes, nothing left clinging. Spray round the furnace mouth hides the stream's end there (also asked for). The
gush can be swept along a row of enemies, and a second eruption straight after a first starts part way into its
build-up (`again`), which the card's repeats use.

`pwsh tools/workshop_preview/run.ps1 weapon -Disc SoulFysh` films a show to `art/render/weapon_get/<Disc>.mp4`
(`-Owned Vantom,TheKin` puts those discs in the furnace first); `run.ps1 move ink_eruption` and
`run.ps1 move mix_eruption -Brews Ink,Torrent,Lore` film the move alone. Now and then the preview dies part way
through a film (about one take in ten, cause not found): check the film's length. In the game's console
`axebot_weaponget <Disc> [owned discs...]` plays a show without a boss. Seen only in the preview films, not in the
game. The descriptions in `rest_site_ui.json` and the animated numbers in `WeaponGetShow.cs` should be
updated alongside any changes to the disc effects.

**Part draw** (부품 획득, `SuperAxebotCode/PartDraw`). Arms are given at random now
(`SalvagedArm.GrantRandomPart`, called by the Dead Stock and Assembly Graveyard events and the Toolbox). When
one is, a show plays over the game (`PartDraw/View/PartDrawShow.cs`, engine only): the room goes dark, three
cards marked "?" are dealt face down, the player picks one, the other two drop away, and the picked one comes
to the middle, shaking, with light leaking round its edges. The light climbs a step at a time, plain, blue,
gold, and stops at the arm's rarity; the card holds still a moment, turns over, and the arm is shown with as
much noise as it is rare (a plain puff; a blue ring and standing rays; gold rays over the whole screen, a shake
and "희귀 부품!"). A click then puts it away; a click while the light climbs hurries it. The arm is rolled and
stored before the show starts, as before: all three cards hold the same arm, so the pick changes nothing,
nothing depends on the show, and it is the same on every machine. `PartDrawFlow.cs` puts the show in place of
the short card preview (a Harmony prefix on `SalvagedArm.PreviewPartCard`; the giver's code is untouched) and
plays arms given one after another one after another. Words: `rest_site_ui.json`, `SUPERAXEBOT_PART_DRAW.*`.
`tools/workshop_preview/run.ps1 draw -Arm common|uncommon|rare` (or an arm's name) films it to
`art/render/part_draw`; in the game's console `axebot_partdraw [common|uncommon|rare|name]` plays it and gives
nothing. Seen only in the preview films, not in the game; the sounds are borrowed and unheard.

**대 분 화!** (the Ancient 대분화, asked for 2026-12-04: "a big beautiful laser that blows every enemy away"; the
discs' effects apply, their looks need not). Orobas's Archaic Tooth turns 대분화 into it, as it turns Bash into
Break: `Cards/Ancient/GrandEruptionLinks.cs` adds the pair to the relic's own list with a patch, which is also what
makes Orobas offer the relic to the Axebot. The card (`Cards/Ancient/GrandEruptionCard.cs`) hits ALL enemies: 2
energy, 20 damage, 3 취약 (26 and 4 upgraded), numbers that are placeholders. Its picture is 대분화's until it has
one (`card_portraits/grand_eruption_card.png` and `big/` of the same name are used if they exist). The discs and
the powers that work on 대분화 work on it: the disc part is 대분화's code over again (`GreatEruptionCard` is sealed),
so **a change to one has to be made to the other**; `FurnaceChargePower`, `OverloadEruptionPower` and
`EmergencyVent` ask "is this a `GreatEruptionCard`?", and three small patches in `GrandEruptionLinks.cs` answer for
대 분 화! from outside. Those three are stand-ins: once the checks themselves know the card, delete them.

The move (`Moves/View/GrandEruption.cs`, `AxebotMoveCmd.GrandEruption(owner, enemies)`): the Axebot folds over its
belly while light streams into the grate. A molten core rolls out and opens into a broad stream that runs
through every enemy for about a second. As in Gamma-Ray Eruption, waves travel along the two edges
independently. Slower currents turn inside the stream. A shock wave opens at first contact and the enemies
recoil after a short pause. At cutoff the stream contracts along its full length into a bright line
and fades. The enemies are raised over the beam and
darkened so that they show in it as dark shapes, blown back along it and shaken, with the beam breaking round them;
they are put back when it stops. Always in the Axebot's own glow colour. A second one straight after a first
(`again`) leaves the enemies out where they were. `run.ps1 move grand_eruption` films it (three training dummies,
repainted with two, twice running, close up). Seen only in that film; in the game nothing of it has been seen (whether the
enemies really draw over the beam there depends on how the fight's layers are stacked), the relic patch is untried,
and the sounds are borrowed and unheard. The beam is this card's alone (the user, 2026-12-05: "대 분 화 전용으로
하자. 그 외에는 그냥 모션을 쓰자"): an ordinary 대분화 that something has made hit every enemy plays the
ordinary move through `AxebotMoveCmd.GreatEruptionAll`, the gush thrown at the nearest enemy and carried along
to the farthest.

**Card pictures** (`SuperAxebot/images/card_portraits/<card>.png` at 250x190 and `big/<card>.png` at 1000x760).
Drawn four to a sheet by GPT Image on Runware with `art/tools/runware_cards.py` (its head says how: the
reference built from the game's own pictures, the sets, `install <sheet> <set>`). Every card has one. The
second round (2026-12-05: sets `new1` to `new7` and `parts2`, 32 pictures, $0.67 in all, no fix pass) covers
the cards added after the first and the second batch of arms; the user asked for varied compositions, so each
picture of a sheet names a different place to be seen from. `art/gen/cards/compare_new_cards.png` shows all 32
with their names. One picture can be redrawn with a single change (`fix --what change --single --note ...`;
과부하 주입 was, to have the axe and the hammer drive the syringes in).

The third round (2026-12-06: sets `cosmos` and `new8` to `new13`, 28 pictures, plus 절대영역 below; $0.67 in
all, no fix pass) covers the cards added since; `art/gen/cards/compare_new_cards2.png` shows the 28. The four
cards of the black hole form (`cosmos`: 블랙홀 형상, 블랙홀 타격, 감마선 대분화, 초신성 수비) show the changed
robot, so that set takes a third reference, `art/gen/cards/form.png` (a frame of `black_hole.mp4` beside the
concept the form was built from; the `robot` command builds it), is told the form in words (`FORM_DESIGN`) and
is not drawn as a joke; `fix --form` puts a sheet right against that reference in place of the ordinary robot.

An Ancient card's picture is another shape and another way of drawing (the user: "고대 카드는 전용 규격이 있고
그림체도 좀 달라"): it covers the whole card, 606x852 (250x350 small), at the same path as any card's, and the
game's own are dark graphic posters, flat jagged shapes in two or three hues, big silhouettes, the subject in
the upper two thirds because the card's text lies over the rest. `runware_cards.py ancient grand_eruption`
draws four upright takes against four of the game's Ancient pictures (`reference_ancient.png`, not
committed), `cut --ancient` cuts them and `place` puts an upright picture in at those sizes. 대 분 화! has the
fourth take of `ancient_grand_eruption_20261205_015438.png`; 절대영역 (`ancient absolute_domain`) has the first
take of `ancient_absolute_domain_20261206_154729.png`. Not yet seen under the game's Ancient frame.

**Power icons** (`SuperAxebot/images/powers/<power>.png` at 64x64 and `big/<power>.png` at 256x256, one pair for
each of the twenty-four powers). Generated: `art/tools/runware_powers.py` asks an image model for a sheet of twelve
at a time, shown twenty of the game's own power icons for the way they are drawn (those are only read from the
unpacked game folder; the reference and the comparison boards built from them are git-ignored). Two ideas were
drawn for each power (sets `a` and `b`); the ones in the mod are from the GPT Image sheets, set `a` except 용광로
방벽, 초열 노심 and 초합금 장갑 (set `b`). `show` builds a board of whole sheets to choose from, `place` puts one
icon in. A power without a picture of its own still falls back to `power.png`. Not seen in the game yet.
The second twelve (절대영역, 블랙홀 형상, 합체 프로토콜, 양팔 공명, 역장 변환기, 근성 회로, 중량 장갑, 무한 공장,
철벽 요새, 폭주 엔진, 강철 연대, 초신성 반사; the list `MORE`, set `c`) were drawn on 2026-12-06 in one GPT
Image sheet (`c_gpt_20261206_222522.png`, $0.069), all twelve taken as they came: `place <sheet.png>` cuts a
sheet and puts all twelve in by its set. The board is kept as `art/render/powers_second_twelve.png`.

**Relic and potion pictures.** A relic wants `SuperAxebot/images/relics/<id>.png` (94x94), `<id>_outline.png`
(the same shape about three pixels fatter, filled white, as the game's own outlines are) and `big/<id>.png`
(256x256); a potion wants `SuperAxebot/images/potions/<id>.png` and `<id>_outline.png` at 80x80 like the game's
own (without them it borrows one of the game's bottles). Generated the same way as the power icons:
`art/tools/runware_relics.py` asks for a sheet of the nine relics and three potions, shown twelve of the game's
relics over twelve of its potions (only read from the unpacked game folder; reference and boards git-ignored).
Two ideas for each (sets `a` and `b`); in the mod are set `a` except 자동 재조립기 and 조립 키트 (set `b`): my
picks, accepted by the user from the board on 2026-12-05. The Toolbox's old shape-drawn picture was replaced by a generated one (kept in
`art/gen/relics/before/`; `python art/tools/make_icons.py toolbox` draws it again). Not seen in the game yet.

**Event pictures** (`SuperAxebot/images/events/<event>.png`, 3440x1616 like the game's own; without one the
event borrows a game picture). Size is the whole point: the game shows an event picture about 2660 pixels wide
on a 1080p screen, so anything drawn smaller looks soft. (An event picture in another mod looked "oddly low
quality" because it was a 164 KB WebP imported with lossy compression and `process/size_limit=2048`; here the
pictures are PNG and the import is lossless with no size limit: check the `.import` if that ever changes.)
`art/tools/runware_events.py draw <event> [--model gpt|flux]` draws one at 3440x1616 itself, shown four of the
game's event pictures for the look (only read from the unpacked game folder; the reference is git-ignored);
`screen` shows what a 16:9 screen keeps of it (the middle 72% of the width; the text starts at the middle).
All three events were drawn by both GPT Image (about $0.07 each) and FLUX 3.1 Image (`bfl:flux@3.1-image`,
$0.03 each). In the mod are the GPT Image ones: the user found their drawing closer to the game's ("그림체
자체는 A가 나은데", 2026-12-05; FLUX's backgrounds are busier). GPT Image put its subjects too far left for a
16:9 screen, so each was refitted with `shift`: the disc machine and the graveyard 240 pixels to the right, the
dealer made smaller too (`shift 340 --scale 0.75 --down 170`), its stall being too wide to stand left of the
text. The board of both is `art/gen/events/compare_events_20261205.png`, the three as a 16:9 screen shows them
`screens_a_20261205.png`. Not seen in the game yet. They add about 10 MB to the PCK.
The fourth, 악성재고 (`dead_stock`, "the Axebot's grave", the run's first event; asked for 2026-12-06), is a
graveyard at night, not the heap of 양산형 폐기장 again: a grave mound of half-buried Axebots under a crooked
blank signboard, their own axes and hammers stuck in the ground as headstones, and one good arm reaching up
out of the mound with its socket glowing (the 쓸만한 팔 the event gives); cold blue-grey with a dim moon. GPT
Image, one drawing, $0.078, refitted with `shift 350 --scale 0.75 --down 100` (`--down` is kept under the 6%
a screen cuts at the top: what it fills in there is the top strip mirrored, and mirrored branches looked like
a lattice). `shift` with a scale now also fades the smaller scene's end to black at the right and the bottom:
the night sky was not quite black there and the cut showed. Installed; not seen in the game, nor by the user.
The fifth, 벌집이 된 용광로 (`honeycomb_furnace`, the Hive's own event, act 2 only; asked for 2026-12-07): a
mass-produced Axebot slumped against a rock under smooth wax, its belly grate glowing amber, honey running out
of it. The user asked for no insects and nothing that sets off a fear of clustered holes, so the prompt asks
for wax like poured candle wax and no more than three or four big sealed six-sided plates, set apart; one
drawing, $0.079, and it kept to that. Refitted with `shift 440 --scale 0.7 --down 200 --stretch`: `--stretch`
fills the room at the left and top with the scene's outermost pixels drawn out instead of a mirrored strip
(the mirror showed a second wax heap at the left and drips pointing upward at the top); only an ultrawide
screen sees the left strip, as dark horizontal bars. The event (`Events/HoneycombFurnace.cs`): drink the
honey (heal a quarter of Max HP), haul the unit away (lose 10 HP, the relic 꿀단지 `Honeypot`: heal 2 whenever
your companion is destroyed, no cap), or take only the head (50 Gold and the `hive` head; 75 Gold once that
head is owned). It is not offered again to a run that holds the relic. Builds; not installed, not seen in the
game.

**Relic and power pictures added 2026-12-07.** 쓸만한 팔 (`salvaged_arm`) had no picture and showed the mod's
plain `relic.png`; it and 꿀단지 (`honeypot`) come from set `c` of `runware_relics.py` ($0.074), which draws
the arm three ways and the pot two (in the mod: the first of each) and seven relics nothing uses yet (scrap
cube, pressure gauge, cooling fan, welder's mask, barrier projector, spare head, pouch of bolts). The 배리어
power icon was a teal hexagon while the barrier the game shows is a tall eight-sided pane of orange rings
(`Moves/View/Barrier.cs`, the furnace's glow colour): set `d` of `runware_powers.py` ($0.070) draws the
barrier three ways in orange (in the mod: the first, concentric rings), 역장 반사, 절대영역 and 역장 변환기
again in orange (not placed: the user asked about the barrier only) and six spare icons (scrap, stock, heat,
oil, companions, exhaust). The old teal icon is kept as `art/gen/powers/before_barrier_power_teal.png`. The
boards: `art/gen/relics/compare_20261207_153720.png`, `art/gen/powers/compare_20261207_153721.png`.

**Rest site.** At a rest site the Axebot sits on the ground by the log with its legs out towards the fire and
its weapons in its lap, nods off and jerks awake, and wiggles its toes (asked for by the user 2026-12-05,
with shading that follows the firelight). It is the game's own combat rig posed from code
(`RestSite/View/SittingAxebot.cs`), in the workshop's paint, head and arms. The game makes the figure from
`scenes/rest_site_axebot.tscn` (`CustomRestSiteAnimPath`), which holds only the hover box and the thought
bubble spots; `RestSite/RestSiteSeat.cs` puts the sitting Axebot in when the figure is ready, mirrors it when
the game mirrors the figures right of the fire, and fades its light when the fire is put out. The sprite is
kept out of the figure's direct children, where the game would ask it for an "overgrowth_loop" clip it does
not have.

The firelight is in the paint shader (`AxebotPaint.cs`, off unless `lamp_power` is set, so nowhere else
changes): each pixel walks across its own piece towards the flame and away from it, and the piece is cut
into a bright rim and a lit side facing the flame, shade on the rest and a deeper rim on the far side. The
steps come from the screen-space change of the picture's coordinates and of the canvas position, so turned
atlas regions, mirrored pieces, borrowed arms and head cards need nothing of their own. The flame is the
room's `%RestSiteLighting/SteppedFire`, followed where it is; its colour goes by the site's scene (lime in
the Overgrowth, yellow in the Hive, cyan in the Glory and the Underdocks, else the `FireLight`'s tint), and
the cuts flicker by the same ramp as the room's own light. The light is cut per piece, not per silhouette:
a piece half hidden behind another is lit as if it stood alone.

`tools/workshop_preview/run.ps1 rest -Act overgrowth|hive|glory` films both seats by a stand-in fire to
`art/render/rest/<act>.mp4` (the Overgrowth's pictures from the local copy of the game; the one on the right
wears borrowed arms and a head card; then the fire goes out). `-Act probe` is a magenta fire in near-black
dark, for seeing which side the light falls on without mistaking the gold trim for it: that is how the
mirrored seat was found lit on its far side (a mirrored node's `Transform2D.Scale.Y` is negative, which
turned the walk round; the length of its y axis is used now). Installed but not seen in the game: the size
(`SeatSize`), the seat (`SeatAt`), the hover box and the bubble spots are estimates from the game's scene
files, and whether BaseLib turns the plain scene into the game's figure has not been tried.

**Merchant.** At the merchant's the Axebot stands where the Ironclad's borrowed figure stood (asked for by the
user 2026-12-06): it leans in over the wares and looks along them, then straightens up at a loss and
scratches the top of its anvil head with its axe, hard enough to throw sparks, and bends to look again; one
round is 15.5 s and each figure starts somewhere in the first five. It is the combat rig posed from code on
top of its idle loop (`Shop/View/BrowsingAxebot.cs`), in the workshop's paint, head and arms; the axe arm's
two turns are worked out from where the head's top is (two-bone reach, elbow out behind), so the axe stays
on the head while the head is shoved about. The game makes each figure from a scene and plays
"relaxed_loop" on its first child as a Spine sprite; the Axebot's scene (`scenes/merchant_axebot.tscn`,
`CustomMerchantAnimPath`) holds only a mark, and `Shop/ShopStand.cs` stops the game's `PlayAnimation` for a
figure with that mark ("die", from the game-over screen, becomes the rig's own fall) and puts the browsing
Axebot in after `NMerchantRoom.AfterRoomIsLoaded`, where the room's figures and its private `_players` are in
the same order. `tools/workshop_preview/run.ps1 shop [-Close]` films it on the room's painting (from the
local copy of the game) to `art/render/shop/`; `--shopprobe` prints where the rig's bones are, which is where
the measures in `BrowsingAxebot` come from. Installed but not seen in the game: the size (`StandSize`) is an
estimate, the room is lit differently there, and no sound goes with the scratching.

**The Axebot's own merchant** (asked for by the user 2026-12-07; single-player only, by the user's wish: with
anyone else in the run the shop is the game's own). When an Axebot plays alone, the merchant is another
Axebot, sat in the merchant's place in the merchant's robe and hood as if nobody would notice, and it sells
a **weapon card pack** in place of one of the two colourless cards.

- *The pack* (`Shop/WeaponPackStock.cs`, `Cards/Token/WeaponPack.cs`). Of the two colourless cards the
  first gives its place to a `WeaponPack` card at a fixed 100 gold and the second stays (the game's own
  slots, price tags and discounts through `Hook.ModifyMerchantPrice`; a postfix on the private
  `MerchantInventory.PopulateColorlessCardEntries`, which leaves the game's stock alone if anything throws).
  The card says only "Unplayable" and "What could be inside?". A pack is bought like any card: the game puts
  it in the deck, and the furnace relic (`Relics/SuperheatedFurnace.cs`, `AfterCardChangedPiles`) takes it out
  again at once and gives a random arm not yet owned (`SalvagedArm.GrantRandomPart`, the same show as any
  new arm). It is done this way because stopping the card from entering the deck makes the game call the
  purchase failed. The pack is stocked only while there is an arm left to find; with none left both
  colourless cards are sold. The picture is a fan of the arms' own card pictures
  (`art/tools/make_weapon_pack.py`).
- *The figure* (`Shop/View/RobedAxebot.cs`, `Shop/AxebotShopkeeper.cs`). Nothing is drawn for it. The game's
  merchant sprite stays, with its arms, legs and hood hidden every frame (the game resets the slots when the
  pointer changes its skin) and its robe widened (`RobeSize`). The Axebot is the combat rig sat down from
  code in two copies: one whole behind the robe, one in front showing only the legs, the axe arm and the
  head. It wears the merchant's hood with its head out of it, and the merchant's mask lies on the rug beside
  it with its cords (asked for by the user 2026-12-08: "머리를 내놓고 후드를 제대로 쓴 모습으로 ... 가면은
  바닥에 두고"; before that the mask hung over the face, then stood on top of the head). The merchant's hood
  and mask are one picture in its atlas, so `python art/tools/make_keeper_hood.py` cuts four out of it into
  `images/shop` (no image model): `keeper_hood_back` (the hood with the mask painted out: its dark inside),
  `keeper_hood_front` (the cloth alone, with a hole for the opening), `keeper_hood_outline` (the hood's shape
  in the yellow of the pointer's outline) and `keeper_mask` (the mask laid flat). The back goes behind the
  front copy and the cloth before it, so the head is in the hood and sticks out of the hole; both are plain
  sprites put on the head's bone every frame (`WearHood`; `HoodSize`, `HoodAt`, `HoodTurn` say where on the
  rig's rest pose), so the hood nods and rattles with the head. The outline picture goes behind the robe and
  shows while the merchant is in its "outline" skin. It rattles (a quick shake of body and robe, the hood
  with the head) every few seconds and whenever it "speaks".
- *Game 0.114* (beta, 2026-12-07) broke the figure: the game's own merchant sat there untouched (seen by the
  user, 2026-12-08). Two things had changed. The merchant's rig was exported again with spaces for the
  underscores in its slots' names ("l_leg" is now "l leg"), so nothing of it was found to hide: each name is
  now looked for both ways (`RobedAxebot.Slot`), and a name not found either way is warned of in the log.
  And a Spine sprite out of a scene may still be building its skeleton when its room is ready (the game's
  own code waits with `RunWhenSpineReady`), where the mod gave up without a word: `AxebotShopkeeper.Sit` now
  asks again each frame (up to 600) and the log says "The Axebot keeps this shop" when it has sat down, or
  why it has not.
- *The rattle* (`localization/*/merchant_room.json`, keys `SUPERAXEBOT_KEEPER.talk.<kind>.<n>`). The room's
  private `_dialogue` is replaced after `NMerchantRoom.Create`, so every line is "*덜그럭*" and its like. The
  merchant's voice (`event:/sfx/npcs/merchant/...`) is swapped for the Axebot's buff sound while this
  merchant is in the room.
- `tools/workshop_preview/run.ps1 keeper` takes stills to `art/render/shop/keeper/` (the merchant's rig files
  must be copied into the preview first; see the script's header). The preview's copy
  (`animations/backgrounds/merchant_room/top`, not kept in git) is now the 0.114 rig; `top_0111` and
  `top_0114` beside it hold both, and the figure was looked at with each (copy one over `top` and delete
  `top/shop_merchant_top.png.import`). Not yet seen in the game itself.
- **Not seen in the game.** Checked only in the preview (figure) and by building (packs, lines, sound). To
  check in the game: that the packs appear and open, that a pack bought with no arm left cannot happen, how
  the swapped sound sounds, the outline under the pointer (it goes round the robe only), and the size and
  place of the figure against the rug.

**Relic contest hands.** When players of a multiplayer run want the same relic, the game shows each one's
arm pointing at it and then throwing rock, paper or scissors (`CustomArmPointing/Rock/Paper/ScissorsTexturePath`,
422x1200 pictures, the arm coming up from the bottom). The Axebot has ONE picture for all four,
`images/charui/hand_axebot.png`: its hammer arm, straight up. Whatever it throws, it is the hammer, and nobody
can tell which it was; that is the joke (the user's, 2026-12-06), so do not "fix" it with three pictures.
`art/tools/make_hand.py` puts it together from three pieces of the Axebot's atlas (rod, cone, hammer), turned
upright and enlarged three times with the flat paint kept flat, and lays the four out with their names in
`art/render/hand_axebot.jpg`. It does not follow the workshop's paint or a borrowed arm. Installed
(2026-12-06) but not seen in the game: the contest only happens in multiplayer.

Not built yet: companions, bond cards, a real card pool. Arms are not shown on
the body in combat. Nothing here has been tried in a multiplayer run or with a controller, and the workshop screen
(arms, heads and paint) has only been seen in the preview so far, not in the game; a head worn in combat
has not been seen at all.

## The mod's picture

`python art/tools/make_thumbnail.py` makes `art/render/thumbnail/thumbnail.png` and `.jpg` (1024 x 1024, the
JPG well under Steam's megabyte): the Axebot standing before the golden hammer, and the word AXEBOT lettered
after the game's title (the game's Kreon Bold from a local copy of its files, barbs grown on the corners, gold
paint, a grey shadow). Nothing is generated: the Axebot is `art/render/idle.png`, the hammer is the move's own
picture. `SuperAxebot/mod_image.png` is that picture at 420 x 420 (the one before it is kept as
`art/render/thumbnail/mod_image_before.png`). Chosen by the user on 2026-12-06 out of three drafts
(`make_thumbnail.py drafts`); a take with the hammer on its way down (`make_thumbnail.py swing`, from stills of
`run.ps1 thumb`) was turned down: "just standing may be best". Not uploaded to Steam yet.

Asked for on 2026-12-08 instead: 초합금 장갑, the seven gems and then the gold ("지금 스팀 스크린샷은 그냥
그래"). `pwsh tools/workshop_preview/run.ps1 thumb -Move alloy_awakening` saves big stills of that move
(`art/render/thumbnail/shots/alloy_<frame>.png`, see-through, the chest in the middle) and
`make_thumbnail.py alloy` lays three drafts out of them: `alloy_gems` (the gold Axebot in its blaze before the
prism's rays, the seven gems in an arch over it; the gems are drawn again here, as the move draws them),
`alloy_ring` (the burst as the game shows it, the rainbow's ring whole) and `alloy_split` (before and after,
side by side). The user chose `alloy_gems` (2026-12-08): `make_thumbnail.py` with nothing after it now makes
that one the picture and writes `SuperAxebot/mod_image.png` from it too (a draft's name, or `hammer`, makes
another). The hammer picture is kept as `art/render/thumbnail/thumbnail_hammer.png`, `.jpg` and
`mod_image_hammer.png`. Uploaded to Steam Workshop with `v0.1.12`.

## Clips for the Steam page

`python art/tools/make_gifs.py` cuts short loops out of films into `art/render/steam/`: for each entry of its
`CLIPS` table a GIF (640 wide, 20 to 25 frames a second, 2.6 to 8.5 MB) and the same stretch as an MP4 at full
size (for a trailer). The films of the moves are made again for this before the mod's own forge picture
instead of the bare stage, `pwsh tools/workshop_preview/run.ps1 move <name> -Backdrop forge`, and land in
`art/render/steam/raw/`; the workshop screen is the preview's scripted visit filmed
(`<godot> --path tools/workshop_preview --resolution 1280x720 --write-movie <file>.avi --fixed-fps 60`); 무기
획득 and the new-arm show are the films already in `art/render/weapon_get` and `art/render/part_draw`.
`make_gifs.py sheet <film> <from> <seconds>` saves twenty time-stamped stills, to find where a clip starts
and ends. Eighteen clips so far (2026-12-06, synchro_finish, 싱크로 킥's finishing blow with its close-ups,
the last asked for and the largest at 9.4 MB): arm_swap, head_and_paint, new_arm, weapon_get, super_gems,
black_hole_form, black_hole_strike, laser, beam, golden_hammer, megaton, drill, rocket_punch, truck_rush,
sacrifice_cannon, and the two with the companion asked for after ("the recycling one was funny"):
buddy_recycle (부품 재활용, the companion sucked into the furnace) and buddy_dismantle (동료 분해, the
companion taken apart and thrown at the row). The words on screen are Korean. Nothing is uploaded; Steam's limit on the size of a GIF
on a Workshop page was not found in its documents, so check it on the upload page.

The funnier card pictures are gathered for the page too (asked 2026-12-06: "the washing one and such"):
`python art/tools/make_card_sheets.py [eng]` makes two sheets of twelve, each picture with its card's name
under it in the game's font (`art/render/steam/cards_1.png`, `cards_2.png`, 1920 wide), and copies the
twenty-four pictures at full size to `art/render/steam/cards/`. Which cards is the `SHEETS` list in the tool
(the washing one is 고철 정화, `scrap_cleanse`); the pick is mine out of all 111, not yet gone over by the user.

And a joke poster (asked 2026-12-06, after an overdone AI meme picture the user showed): the Axebot crowned in
the middle of a gaudy award advertisement that shouts "이건 제대로 된 암컷이다..!" about what is plainly a
robot, every badge some nonsense about the Spire, one figure in the crowd holding "저거 로봇인데요".
`python art/tools/runware_meme.py` asks GPT Image for it (2048x1536, medium, $0.076; the words are the
`WORDS` list; the meme picture itself is only described, never sent, and nobody in it is drawn). It spelt five
of some thirty Korean phrases wrong; `python art/tools/patch_meme.py` paints those syllables out and letters
the right ones in (free), into `art/render/steam/proper_female.png`.

## Build and install

```powershell
pwsh tools/build_install.ps1
```

Builds the DLL, exports `dist/SuperAxebot.pck` with Godot 4.5.1 and copies DLL, manifest and PCK into
`<game>/mods/SuperAxebot`. `-NoInstall` skips the copy.

If the build suddenly cannot write its DLL ("Access is denied", CS2012) or `tools/build_install.ps1` is gone
and cannot be made again, look in Avast's quarantine: on 2026-12-06 at about 22:03 it put away both the
script and `.godot/mono/temp/obj/Release/SuperAxebot.dll` and refused anything at those two paths (even an
empty file; other names in the same folders were fine) until the user released them. It is the user's to
release, not something to get round. The pack does not need the DLL and can still be made meanwhile:
`<godot> --headless --path . --import`, `<godot> --headless --path . --export-pack BasicExport dist/SuperAxebot.pck`,
then copy `dist/SuperAxebot.pck` into `<game>/mods/SuperAxebot`. BaseLib is referenced from the subscribed Workshop
item (3737335127), not from NuGet.

## Layout

- `SuperAxebotCode/` C# (namespace root `SuperAxebot`, so model IDs are prefixed `SUPERAXEBOT-`)
- `SuperAxebot/` resources packed into the PCK (`localization/kor`, `localization/eng`, `images/`)
- `art/` sources and tools, not packed (`art/tools/make_ui_images.py` builds the character icons and
  placeholder card art from a render of the vanilla rig; `art/tools/make_icons.py` cuts the arm icons and the
  Modify picture from `art/render/arms`, which `tools/workshop_preview/run.ps1 arms` renders)
- `tools/workshop_preview/` the workshop screen as a stand-alone Godot project (see its README); also films moves
