# Builds the preview, imports its files and runs it.
#   pwsh tools/workshop_preview/run.ps1         scripted visit, pictures go to art/render/workshop
#   pwsh tools/workshop_preview/run.ps1 play    a window to click around in
#   pwsh tools/workshop_preview/run.ps1 perf    scripted visit, prints frame times
#   pwsh tools/workshop_preview/run.ps1 bench   what the black hole form costs to draw: prints the real time of a
#                                               frame (and draw calls) for the Axebot alone, the form, its burst, its holes
#   pwsh tools/workshop_preview/run.ps1 arms    each arm alone, pictures go to art/render/arms
#   pwsh tools/workshop_preview/run.ps1 head    the whole Axebot and its head alone, pictures go to art/render/head
#   pwsh tools/workshop_preview/run.ps1 heads   the Axebot wearing each head card of art/gen/heads/cut, pictures go to art/render/head/on_body
#   pwsh tools/workshop_preview/run.ps1 move great_eruption   films one of the Axebot's moves to art/render/moves/<move>.mp4
#                                                             (great_eruption, rocket_punch, barrier, drill_break, buddy_barrage, truck_rush, buddy_gulp, synchro_kick or synchro_finish; needs ffmpeg)
#   pwsh tools/workshop_preview/run.ps1 move mix_eruption -Brews Ink,Torrent,Lore   대분화 with several discs' brews in the furnace at once
#   pwsh tools/workshop_preview/run.ps1 move grand_eruption   대 분 화!, the Ancient 대분화: one beam through a row of enemies
#   pwsh tools/workshop_preview/run.ps1 move black_hole       블랙홀 형상: how it stands while the form is on
#   pwsh tools/workshop_preview/run.ps1 move black_hole_strike  블랙홀 타격: the form's fists clench, holes on the enemies
#   pwsh tools/workshop_preview/run.ps1 move golden_hammer_strike  황금 망치 타격: a golden rocket hammer brought down on the whole row
#   pwsh tools/workshop_preview/run.ps1 move flourish           the buff motion, 리미터 해제's steam and 동료 폭파's blast
#   pwsh tools/workshop_preview/run.ps1 move scrap_pouch        고철 주머니: scrap dug out of the furnace with both arms going round, a piece thrown for every hit
#   pwsh tools/workshop_preview/run.ps1 move megaton_strike     메가톤 타격: the hammer grown to several times the Axebot and brought down on one enemy
#   pwsh tools/workshop_preview/run.ps1 move sacrifice_cannon   동료 희생포: the companion loaded into the furnace and fired through the enemies
#   pwsh tools/workshop_preview/run.ps1 move gamma_ray          감마선 대분화: a black ball between the form's hands, a beam with space in it
#   pwsh tools/workshop_preview/run.ps1 move supernova_defend   초신성 수비: a soft light spreading over the form
#   pwsh tools/workshop_preview/run.ps1 move supernova_reflect  초신성 수비 throwing back a blow: a burst round a core
#   pwsh tools/workshop_preview/run.ps1 move alloy_awakening  초합금 장갑: seven gems, a prism burst, a blaze, and gold all over
#   pwsh tools/workshop_preview/run.ps1 select  films the character-select background, with its sound, to art/render/select/select.mp4
#   pwsh tools/workshop_preview/run.ps1 select -Bare   the same without the stand-ins for the screen's panel and buttons
#   pwsh tools/workshop_preview/run.ps1 rest -Act hive   films the Axebot sat at a rest site, lit by its fire, to art/render/rest/<act>.mp4
#                                               (overgrowth, hive or glory: the colour of the fire; the room's pictures come from $GameFiles)
#   pwsh tools/workshop_preview/run.ps1 weapon -Disc WaterfallGiant   films the "weapon get" show for a boss's disc to
#                                               art/render/weapon_get/<Disc>.mp4 (with the game's own ribbon and font if a copy
#                                               of its files is at $GameFiles). -Owned Vantom,TheKin puts those discs in the
#                                               furnace already, so that their brews are mixed in.
#   pwsh tools/workshop_preview/run.ps1 draw -Arm rare   films the show a new arm is come by with to art/render/part_draw/<arm>.mp4
#                                               (common, uncommon or rare, or an arm: crossbow, lance, clam, globe, stinger, bomb, spike, shield)
#   pwsh tools/workshop_preview/run.ps1 move truck_rush -Worn   the same film with a head card and two grafted arms worn
#                                               the way a fight puts them on, companions too: to see that they go along
#   pwsh tools/workshop_preview/run.ps1 move drill_break -Backdrop forge   the same film before the mod's forge picture
#                                               (or any picture's path) instead of the bare stage: for films shown to people
#   pwsh tools/workshop_preview/run.ps1 shop    films the Axebot at the merchant's, looking the wares over and scratching its
#                                               head, to art/render/shop/shop.mp4 (-Close: seen from near, shop_close.mp4;
#                                               the room's painting comes from $GameFiles)
#   pwsh tools/workshop_preview/run.ps1 keeper  stills of the Axebot that keeps shop, in the merchant's robe, to art/render/shop/keeper
#                                               (the merchant's rig must be copied to animations/backgrounds/merchant_room/top:
#                                               shop_merchant_top.atlas, .png and .skel from $GameFiles)
#   pwsh tools/workshop_preview/run.ps1 thumb   big stills of the golden hammer coming down, for the Workshop picture, to
#                                               art/render/thumbnail/shots (-Backdrop <png> puts a picture behind; see-through without)
#   pwsh tools/workshop_preview/run.ps1 thumb -Move alloy_awakening   the same for 초합금 장갑: the gems, the burst, the gold (alloy_<frame>.png)
param(
    [ValidateSet('', 'play', 'perf', 'bench', 'arms', 'head', 'heads', 'skins', 'move', 'select', 'weapon', 'rest', 'draw', 'thumb', 'shop', 'keeper')][string]$Mode = '',
    [ValidateSet('great_eruption', 'rocket_punch', 'barrier', 'drill_break', 'buddy_barrage', 'truck_rush', 'buddy_gulp', 'synchro_kick', 'synchro_finish', 'ink_eruption', 'mix_eruption', 'grand_eruption', 'alloy_awakening', 'black_hole', 'black_hole_strike', 'gamma_ray', 'supernova_defend', 'supernova_reflect', 'sacrifice_cannon', 'megaton_strike', 'golden_hammer_strike', 'roller_finish', 'scrap_pouch', 'final_output', 'faceoff', 'flourish')][string]$Move = 'great_eruption',
    [ValidateSet('overgrowth', 'hive', 'glory', 'probe')][string]$Act = 'overgrowth',
    [switch]$Bare,
    [switch]$Close,
    [switch]$Worn,
    [string]$Brews = '',
    [ValidateSet('Vantom', 'WaterfallGiant', 'TheKin', 'CeremonialBeast', 'LagavulinMatriarch', 'SoulFysh', 'EmperorCrab', 'KnowledgeDemon', 'TheInsatiable')][string]$Disc = 'Vantom',
    [string]$Owned = '',
    [string]$Arm = 'rare',
    [string]$Backdrop = '',
    [string]$GameFiles = (Join-Path $env:USERPROFILE 'Documents\STS2BetaPck_0.111.0_Recovered_20260825'))
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$godot = 'C:\megadot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
dotnet build "$here\WorkshopPreview.csproj" -c Debug -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'build failed' }
if (-not (Test-Path "$here\.godot\imported")) { & $godot --headless --path $here --import | Out-Null }
if ($Mode -eq 'move') {
    # The engine's film-writing mode: every frame is drawn and saved, however long it takes, at 60 a second.
    # Films before a backdrop are for showing to people: they are kept apart from the plain ones.
    $out = Join-Path (Resolve-Path "$here\..\..") $(if ($Backdrop) { 'art/render/steam/raw' } else { 'art/render/moves' })
    New-Item -ItemType Directory -Force $out | Out-Null
    & $godot --path $here --resolution 1280x720 --write-movie "$out\$Move.avi" --fixed-fps 60 '--' "--move=$Move" "--brews=$Brews" "--backdrop=$Backdrop" $(if ($Worn) { '--worn' })
    ffmpeg -y -loglevel error -i "$out\$Move.avi" -an -c:v libx264 -pix_fmt yuv420p -crf 16 "$out\$Move.mp4"
    Remove-Item "$out\$Move.avi"
}
elseif ($Mode -eq 'select') {
    $out = Join-Path (Resolve-Path "$here\..\..") 'art/render/select'
    New-Item -ItemType Directory -Force $out | Out-Null
    $name = if ($Bare) { 'select_bare' } else { 'select' }
    $what = if ($Bare) { '--select=bare' } else { '--select' }
    & $godot --path $here --resolution 1280x720 --write-movie "$out\$name.avi" --fixed-fps 60 '--' $what
    ffmpeg -y -loglevel error -i "$out\$name.avi" -c:v libx264 -pix_fmt yuv420p -crf 17 -c:a aac -b:a 192k "$out\$name.mp4"
    Remove-Item "$out\$name.avi"
}
elseif ($Mode -eq 'weapon') {
    $out = Join-Path (Resolve-Path "$here\..\..") 'art/render/weapon_get'
    New-Item -ItemType Directory -Force $out | Out-Null
    $files = if (Test-Path $GameFiles) { "--game-files=$GameFiles" } else { '--game-files=' }
    $name = if ($Owned) { "${Disc}_with_$($Owned -replace ',', '_')" } else { $Disc }
    & $godot --path $here --resolution 1280x720 --write-movie "$out\$name.avi" --fixed-fps 60 '--' "--weapon=$Disc" "--owned=$Owned" $files
    ffmpeg -y -loglevel error -i "$out\$name.avi" -an -c:v libx264 -pix_fmt yuv420p -crf 16 "$out\$name.mp4"
    Remove-Item "$out\$name.avi"
}
elseif ($Mode -eq 'rest') {
    $out = Join-Path (Resolve-Path "$here\..\..") 'art/render/rest'
    New-Item -ItemType Directory -Force $out | Out-Null
    $files = if (Test-Path $GameFiles) { "--game-files=$GameFiles" } else { '--game-files=' }
    & $godot --path $here --resolution 1280x720 --write-movie "$out\$Act.avi" --fixed-fps 60 '--' "--rest=$Act" $files
    ffmpeg -y -loglevel error -i "$out\$Act.avi" -an -c:v libx264 -pix_fmt yuv420p -crf 16 "$out\$Act.mp4"
    Remove-Item "$out\$Act.avi"
}
elseif ($Mode -eq 'shop') {
    $out = Join-Path (Resolve-Path "$here\..\..") 'art/render/shop'
    New-Item -ItemType Directory -Force $out | Out-Null
    $files = if (Test-Path $GameFiles) { "--game-files=$GameFiles" } else { '--game-files=' }
    $name = if ($Close) { 'shop_close' } else { 'shop' }
    $what = if ($Close) { '--shop=close' } else { '--shop' }
    & $godot --path $here --resolution 1280x720 --write-movie "$out\$name.avi" --fixed-fps 60 '--' $what $files
    ffmpeg -y -loglevel error -i "$out\$name.avi" -an -c:v libx264 -pix_fmt yuv420p -crf 16 "$out\$name.mp4"
    Remove-Item "$out\$name.avi"
}
elseif ($Mode -eq 'keeper') {
    $files = if (Test-Path $GameFiles) { "--game-files=$GameFiles" } else { '--game-files=' }
    & $godot --headless --path $here --import | Out-Null
    & $godot --path $here --resolution 1280x720 '--' '--shopkeeper' $files
}
elseif ($Mode -eq 'draw') {
    $out = Join-Path (Resolve-Path "$here\..\..") 'art/render/part_draw'
    New-Item -ItemType Directory -Force $out | Out-Null
    $files = if (Test-Path $GameFiles) { "--game-files=$GameFiles" } else { '--game-files=' }
    & $godot --path $here --resolution 1280x720 --write-movie "$out\$Arm.avi" --fixed-fps 60 '--' "--draw=$Arm" $files
    ffmpeg -y -loglevel error -i "$out\$Arm.avi" -an -c:v libx264 -pix_fmt yuv420p -crf 16 "$out\$Arm.mp4"
    Remove-Item "$out\$Arm.avi"
}
elseif ($Mode -eq 'thumb') {
    # Stills, not a film; the frame rate is fixed so that each still is the same moment every time.
    $what = if ($Move -eq 'alloy_awakening') { '--thumb-alloy' } else { '--thumb' }
    if ($Backdrop) { $what = "$what=$Backdrop" }
    & $godot --path $here --fixed-fps 60 '--' $what
}
elseif ($Mode -eq 'bench') {
    # Not filmed: the film-writing mode draws at its own pace, and this is about the real one.
    & $godot --path $here --resolution 1280x720 '--' '--move=bench_black_hole' 2>&1 | Select-String 'BENCH'
}
elseif ($Mode) { & $godot --path $here '--' "--$Mode" } else { & $godot --path $here }
