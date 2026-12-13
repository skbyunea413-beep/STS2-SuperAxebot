using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.PartDraw.View;
using SuperAxebot.SuperAxebotCode.RestSite.View;
using SuperAxebot.SuperAxebotCode.Select.View;
using SuperAxebot.SuperAxebotCode.Shop.View;
using SuperAxebot.SuperAxebotCode.WeaponGet.View;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace WorkshopPreview;

/// <summary>
/// Shows the workshop screen outside the game. By default it plays a scripted visit into an off-screen
/// 1920x1080 picture, saves snapshots to art/render/workshop and quits. Started with "-- --play" it opens the
/// screen in a normal window for clicking around instead.
/// </summary>
public partial class PreviewMain : Control
{
    private static readonly Vector2I ScreenSize = new(1920, 1080);

    private SubViewport _viewport = null!;
    private WorkshopView _view = null!;
    private string _repo = "";
    private string _outDir = "";

    // Render equipment thumbnails from the actual moving rig. Do not read or write game saves.
    private async Task PrepareSkins(WorkshopState state)
    {
        string folder = Path.Combine(_repo, "SuperAxebot", "images", "skins");
        SubViewport viewport = new()
        {
            Size = new Vector2I(340, 400), TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        AxebotRig mannequin = AxebotRig.Create()!;
        viewport.AddChild(mannequin.Node);
        mannequin.Node.Call("get_animation_state").AsGodotObject()?.Call("set_time_scale", 0f);
        mannequin.Node.Position = new Vector2(149, 345);
        foreach (string id in DollSkin.Ids.Prepend("own"))
        {
            DollSkin? skin = id == "own" ? null : DollSkin.Load(id, part =>
                ImageTexture.CreateFromImage(Image.LoadFromFile(Path.Combine(folder, part + ".png"))));
            // Leave room for the command antenna and the wider boots on the icon.
            mannequin.Node.Scale = new Vector2(-1f, 1f) * (skin?.Armor != null ? 0.106f : 0.115f);
            mannequin.SetSkin(skin);
            await Wait(0.12);
            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            Image icon = viewport.GetTexture().GetImage();
            icon.SavePng(Path.Combine(folder, id + "_icon.png"));
            state.Skins.Add(new WorkshopHead { Id = id == "own" ? "" : id,
                Name = id switch
                {
                    "singer" => "무대의 곰", "encore" => "심야의 곰",
                    "field" => "자쿠 II", "ace" => "샤아 전용 자쿠", _ => "기본 외형"
                },
                Icon = ImageTexture.CreateFromImage(icon), Costume = skin });
        }
        viewport.QueueFree();
    }

    private void SetForgeStage()
    {
        GetWindow().ContentScaleSize = new Vector2I(1280, 720);
        GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        string file = Path.Combine(_repo, "SuperAxebot", "images", "select", "background.png");
        AddChild(new TextureRect
        {
            Texture = ImageTexture.CreateFromImage(Image.LoadFromFile(file)),
            Size = new Vector2(1280, 720), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Modulate = new Color(0.52f, 0.49f, 0.56f)
        });
    }

    private async Task FilmFaceoff()
    {
        SetForgeStage();
        if (AxebotRig.Create() is not { } hero || AxebotRig.Create() is not { } rival)
        {
            GD.PrintErr("Missing Axebot rig for the face-off.");
            return;
        }

        AddChild(rival.Node);
        AddChild(hero.Node);
        rival.Node.Position = new Vector2(956, 615);
        hero.Node.Position = new Vector2(321, 615);
        rival.Node.Scale = Vector2.One * 0.183f;
        hero.Node.Scale = new Vector2(-0.183f, 0.183f);
        hero.SetPaint(new PaintJob());
        AxebotMoves moves = AxebotMoves.Attach(hero.Node, null, hero.BodyPaint)!;
        await Wait(0.36);
        AxebotFaceoff.Beckon(rival.Node);
        moves.PlayFaceoff();
        await Wait(AxebotFaceoff.Length + 0.5f);
    }

    private async Task FilmFinalOutput()
    {
        SetForgeStage();
        if (AxebotRig.Create() is not { } hero || WeaponGetShow.Dummy.Create() is not { } dummy)
        {
            GD.PrintErr("Final Output needs both the player and the training dummy rigs.");
            return;
        }

        AddChild(dummy.Node);
        dummy.Node.Visible = true;
        dummy.Node.Position = new Vector2(980, 630);
        dummy.Node.Scale = Vector2.One * 1.02f;
        AddChild(hero.Node);
        hero.Node.Position = new Vector2(255, 630);
        hero.Node.Scale = new Vector2(-0.174f, 0.174f);
        hero.SetPaint(new PaintJob());
        if (OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith("--skin=")) is { } costume)
        {
            string folder = Path.Combine(_repo, "SuperAxebot", "images", "skins");
            hero.SetSkin(DollSkin.Load(costume["--skin=".Length..], part =>
                ImageTexture.CreateFromImage(Image.LoadFromFile(Path.Combine(folder, part + ".png")))));
        }
        AxebotMoves moves = AxebotMoves.Attach(hero.Node, null, hero.BodyPaint)!;
        moves.SetGlow(FurnacePalette.FactoryGlow);
        moves.FinalOutput.Struck += last =>
        {
            if (last) dummy.React(true);
            dummy.Node.Position = new Vector2(last ? 1005 : 986, 630);
            dummy.Node.Rotation = last ? 0.11f : 0.075f;
            Tween recoil = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            recoil.TweenProperty(dummy.Node, "position:x", 980f, last ? 0.32 : 0.1);
            recoil.TweenProperty(dummy.Node, "rotation", 0f, last ? 0.32 : 0.1);
        };
        await Wait(0.45);
        moves.PlayFinalOutput(dummy.Node.GlobalPosition + Vector2.Up * 250f, 3);
        await Wait(moves.FinalOutput.LastImpact + 0.38f);
        dummy.React(false);
        await Wait(0.42);
    }

    public override async void _Ready()
    {
        _repo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", ".."));
        _outDir = Path.Combine(_repo, "art", "render", "workshop");
        Directory.CreateDirectory(_outDir);

        if (OS.GetCmdlineUserArgs().Contains("--shopkeeper"))
        {
            await StillKeeper();
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        bool faceoff = OS.GetCmdlineUserArgs().Contains("--move=faceoff");
        if (faceoff || OS.GetCmdlineUserArgs().Contains("--move=final_output"))
        {
            if (faceoff) await FilmFaceoff();
            else await FilmFinalOutput();
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        // Film these without constructing an unused, off-tree workshop and all its Spine rigs.
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--move=")) is { } film)
        {
            await FilmMoves(film["--move=".Length..]);
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--weapon")) is { } weapon)
        {
            await FilmWeaponGet(weapon.Contains('=') ? weapon[(weapon.IndexOf('=') + 1)..] : "Vantom");
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--draw")) is { } draw)
        {
            await FilmPartDraw(draw.Contains('=') ? draw[(draw.IndexOf('=') + 1)..] : "common");
            GetTree().Quit();
            return;
        }

        WorkshopPart axe = new() { Id = "", Name = "도끼 팔", Description = "기본 팔입니다.", Slot = AxebotRig.AxeArm, IsBasic = true };
        WorkshopPart hammer = new() { Id = "", Name = "망치 팔", Description = "기본 팔입니다.", Slot = AxebotRig.HammerArm, IsBasic = true };
        WorkshopPart spike = new()
        {
            Id = "spike", Name = "가시 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.StabbotSpike, IsNew = true,
            Description = "대상에게 [color=#efc851]취약[/color]을 [color=#87ceeb]1[/color] 부여합니다."
        };
        WorkshopPart prong = new()
        {
            Id = "prong", Name = "전극 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.ZapbotProng,
            Description = "피해가 [color=#87ceeb]4[/color] 증가합니다."
        };
        WorkshopPart shield = new()
        {
            Id = "shield", Name = "방패 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.GuardbotShield,
            Description = "[color=#efc851]방어도[/color]가 [color=#87ceeb]4[/color] 증가합니다."
        };
        WorkshopPart speaker = new()
        {
            Id = "speaker", Name = "스피커 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.NoisebotSpeaker,
            Description = "모든 적에게 [color=#efc851]약화[/color]를 [color=#87ceeb]1[/color] 부여합니다."
        };
        // The second batch (the plainer arms).
        WorkshopPart sword = new()
        {
            Id = "sword", Name = "칼날 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.KnightSword,
            Description = "피해가 [color=#87ceeb]2[/color] 증가합니다."
        };
        WorkshopPart flail = new()
        {
            Id = "flail", Name = "철퇴 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.KnightFlail,
            Description = "무작위 적에게 피해를 [color=#87ceeb]3[/color] 줍니다."
        };
        WorkshopPart gun = new()
        {
            Id = "gun", Name = "기관포 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.TurretGun,
            Description = "모든 적에게 피해를 [color=#87ceeb]2[/color] 줍니다."
        };
        WorkshopPart fist = new()
        {
            Id = "fist", Name = "주먹 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.ConstructFist,
            Description = "[color=#efc851]방어도[/color]가 [color=#87ceeb]2[/color] 증가합니다."
        };
        WorkshopPart gripper = new()
        {
            Id = "gripper", Name = "집게 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.FabricatorGripper,
            Description = "다음 턴에 [color=#efc851]방어도[/color]를 [color=#87ceeb]3[/color] 얻습니다."
        };
        WorkshopPart lantern = new()
        {
            Id = "lantern", Name = "등불 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.AmalgamLantern,
            Description = "[color=#efc851]대분화[/color]의 피해가 [color=#87ceeb]2[/color] 증가합니다."
        };
        // The third batch.
        WorkshopPart crossbow = new()
        {
            Id = "crossbow", Name = "석궁 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.RaiderCrossbow,
            Description = "체력이 가장 낮은 적에게 피해를 [color=#87ceeb]4[/color] 줍니다."
        };
        WorkshopPart lance = new()
        {
            Id = "lance", Name = "기창 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.MagiLance,
            Description = "[color=#efc851]방어도[/color]를 [color=#87ceeb]2[/color] 얻습니다."
        };
        WorkshopPart stinger = new()
        {
            Id = "stinger", Name = "독침 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.HunterTail,
            Description = "대상에게 [color=#efc851]중독[/color]을 [color=#87ceeb]2[/color] 부여합니다."
        };
        WorkshopPart bomb = new()
        {
            Id = "bomb", Name = "폭탄 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.MagiBomb,
            Description = "이번 턴에 공격받으면 공격한 적에게 피해를 [color=#87ceeb]3[/color] 줍니다."
        };
        WorkshopPart globe = new()
        {
            Id = "globe", Name = "전구 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.GlobeHeadGlobe,
            Description = "[color=#efc851]활력[/color]을 [color=#87ceeb]2[/color] 얻습니다."
        };
        WorkshopPart clam = new()
        {
            Id = "clam", Name = "조개 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.ClamShell,
            Description = "[color=#efc851]판금[/color]을 [color=#87ceeb]1[/color] 얻습니다."
        };
        // The fourth batch.
        WorkshopPart tusk = new()
        {
            Id = "tusk", Name = "엄니 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.BoarTusk,
            Description = "동료가 살아있다면 동료도 대상에게 피해를 [color=#87ceeb]2[/color] 줍니다."
        };
        WorkshopPart ghostBlade = new()
        {
            Id = "ghostblade", Name = "유령검 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.GhostSword,
            Description = "[color=#efc851]방어도[/color]를 무시합니다."
        };
        WorkshopPart raiderAxe = new()
        {
            Id = "axe2", Name = "습격자 도끼 팔", Slot = AxebotRig.AxeArm, Graft = WorkshopGrafts.RaiderAxe,
            Description = "이 카드를 처음 사용 시, 추가로 피해를 [color=#87ceeb]8[/color] 줍니다."
        };
        WorkshopPart livingShield = new()
        {
            Id = "livingshield", Name = "산 방패 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.LivingShield,
            Description = "[color=#efc851]재고[/color] [color=#87ceeb]2[/color]."
        };
        WorkshopPart cube = new()
        {
            Id = "cube", Name = "큐브 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.CubexCube,
            Description = "[color=#efc851]배리어[/color] 수치를 [color=#87ceeb]2[/color] 높입니다."
        };
        WorkshopPart crusher = new()
        {
            Id = "crusher", Name = "압축 팔", Slot = AxebotRig.HammerArm, Graft = WorkshopGrafts.CrabClaw,
            Description = "이 카드를 처음 사용 시, [color=#efc851]손[/color]에 [color=#efc851]고철[/color]을 [color=#87ceeb]1[/color]장 추가합니다."
        };
        WorkshopState state = new() { Installed = [axe, hammer], Basics = [axe, hammer] };
        state.Inventory.AddRange([spike, prong, shield, speaker, sword, flail, gun, fist, gripper, lantern, crossbow, lance, stinger, bomb, globe, clam,
            tusk, ghostBlade, raiderAxe, livingShield, cube, crusher]);
        AddHeads(state);
        bool skinPreview = OS.GetCmdlineUserArgs().Contains("--skins");
        if (skinPreview) await PrepareSkins(state);

        WorkshopTexts texts = new()
        {
            Title = "개조",
            Help = "보관함의 팔을 누르면 지금 달린 팔과 바꿔 답니다.",
            InventoryEmpty = "보관함이 비어 있습니다.",
            Done = "완료",
            DockPending = "도킹 예정",
            DetachHint = "눌러서 기본 팔로 되돌리기",
            SlotNames = ["도끼 팔", "망치 팔"],
            SlotRoles = ["타격", "수비"],
            TabParts = "부품",
            TabHeads = "머리",
            TabSkins = "스킨",
            SkinsHelp = "버려진 인형가게에서 스킨을 찾으세요. 스킨을 벗으면 기존 머리와 도색, 팔이 다시 보입니다.",
            HeadsHelp = "머리를 누르면 바꿔 씁니다. 머리는 공짜이고, 다음 판에도 그대로 남습니다.",
            TabPaint = "도색",
            PaintHelp = "막대를 끌어서 색을 바꿉니다. 도색은 공짜이고, 다음 판에도 그대로 남습니다.",
            PaintOuter = "외장 색",
            PaintInner = "내부 색",
            PaintDetail = "세부 설정",
            PaintBody = "몸통",
            PaintHead = "머리",
            PaintArms = "팔",
            PaintLegs = "다리",
            PaintReset = "기본 색으로"
        };
        _view = new WorkshopView(state, texts, new SystemFont { FontNames = ["Malgun Gothic"], FontWeight = 700 });
        _view.DonePressed += () => GetTree().Quit();
        // Stands in for the rest site behind the screen.
        ColorRect room = new() { Color = new Color(0.33f, 0.24f, 0.2f) };
        room.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--select")) is { } select)
        {
            await FilmSelect(select.EndsWith("=bare"));
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument == "--shop" || argument.StartsWith("--shop=")) is { } shop)
        {
            await FilmShop(shop.EndsWith("=close"));
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().Contains("--shopprobe"))
        {
            await ProbeShop();
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--rest")) is { } rest)
        {
            await FilmRest(rest.Contains('=') ? rest[(rest.IndexOf('=') + 1)..] : "overgrowth");
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().Contains("--arms"))
        {
            await RenderArms([axe, hammer, spike, prong, shield, speaker, sword, flail, gun, fist, gripper, lantern, crossbow, lance, stinger, bomb, globe, clam,
            tusk, ghostBlade, raiderAxe, livingShield, cube, crusher]);
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().Contains("--head"))
        {
            await RenderHead();
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--thumb")) is { } thumb)
        {
            await RenderThumb(thumb.Contains('=') ? thumb[(thumb.IndexOf('=') + 1)..] : null, thumb.StartsWith("--thumb-alloy"));
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().Contains("--heads"))
        {
            await RenderHeadsOnBody();
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().Contains("--perf"))
        {
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;
        }

        // "-- --paintlook=0.5,0.2": the paint page with the armour and the glow turned that far, held still for
        // the engine's film-writing mode, to look at the painted surface frame by frame.
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--paintlook=")) is { } look)
        {
            float[] turns = look["--paintlook=".Length..].Split(',').Select(value => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            GetWindow().ContentScaleSize = ScreenSize;
            GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            AddChild(room);
            AddChild(_view.Root);
            await Wait(0.5);
            _view.ShowTab(WorkshopTab.Paint);
            _view.Paint(job =>
            {
                job.Outer = turns[0];
                job.Inner = turns.Length > 1 ? turns[1] : 0f;
            });
            await Wait(2.5);
            AxebotRig.ReleaseSharedData();
            GetTree().Quit();
            return;
        }

        if (OS.GetCmdlineUserArgs().Contains("--play"))
        {
            GetWindow().Size = new Vector2I(1600, 900);
            GetWindow().ContentScaleSize = ScreenSize;
            GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            AddChild(room);
            AddChild(_view.Root);
            return;
        }

        _viewport = new SubViewport { Size = ScreenSize, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_viewport);
        _viewport.AddChild(room);
        _viewport.AddChild(_view.Root);
        TextureRect window = new()
        {
            Texture = _viewport.GetTexture(),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale
        };
        window.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(window);

        if (skinPreview)
        {
            _view.ShowTab(WorkshopTab.Skins);
            foreach (int index in Enumerable.Range(1, state.Skins.Count - 1).Append(0))
            {
                _view.PickSkin(state.Skins[index]);
                await Wait(0.68);
                await Shot("skin_" + index);
            }
            _view.ShowTab(WorkshopTab.Parts);
            await Wait(0.45);
            await Shot("skin_restored");
            GetTree().Quit();
            return;
        }

        await Wait(1.2);
        await Shot("01_idle");

        // More arms than the panel has room for: the list moves a row at a time.
        _view.ScrollRows(1);
        await Wait(0.06);
        await Shot("01b_list_moving");
        _view.ScrollRows(9);
        await Wait(0.6);
        await Shot("01c_list_end");
        _view.ScrollRows(-9);
        await Wait(0.6);

        _view.HoverPart(spike);
        await Wait(0.8);
        await Shot("02_dock_preview");
        _view.Install(spike);
        await Wait(0.2);
        await Shot("03_arm_out");
        await Wait(0.3);
        await Shot("04_lightning_follows");
        await Wait(0.14);
        await Shot("04b_lightning_thin");
        await Wait(0.12);
        await Shot("05_new_arm_far");
        await Wait(0.1);
        await Shot("05b_new_arm_near");
        await Wait(0.12);
        await Shot("05c_new_arm_close");
        await Wait(0.3);
        await Shot("05d_dock_flash");
        await Wait(0.8);
        _view.HoverPart(null);
        await Wait(0.3);
        await Shot("06_docked");

        _view.HoverPart(shield);
        await Wait(0.8);
        await Shot("07_dock_preview_hammer");
        _view.Install(shield);
        await Wait(0.86);
        await Shot("08_new_arm_near_hammer");
        await Wait(1.3);
        _view.HoverPart(null);
        await Wait(0.3);
        await Shot("09_both_docked");

        _view.HoverPart(prong);
        await Wait(0.2);
        _view.Install(prong);
        await Wait(2.2);
        _view.HoverPart(speaker);
        await Wait(0.2);
        _view.Install(speaker);
        await Wait(2.2);
        _view.HoverPart(null);
        await Wait(0.3);
        await Shot("10_other_pair");

        _view.HoverSlot(AxebotRig.HammerArm);
        await Wait(0.7);
        await Shot("11_revert_hover");
        _view.Revert(AxebotRig.HammerArm);
        await Wait(2.2);
        _view.HoverSlot(null);
        await Wait(0.3);
        await Shot("12_end");

        _view.ShowTab(WorkshopTab.Heads);
        await Wait(0.8);
        await Shot("12b_heads_own");
        _view.PickHead(_view.State.Heads.Find(head => head.Id == "duck")!);
        await Wait(0.1);
        await Shot("12c_head_dropping");
        await Wait(0.8);
        await Shot("12d_head_duck");
        _view.PickHead(_view.State.Heads.Find(head => head.Id == "tv")!);
        await Wait(0.9);
        _view.ShowTab(WorkshopTab.Parts);
        await Wait(0.8);
        await Shot("12e_head_on_parts_page");

        _view.ShowTab(WorkshopTab.Paint);
        await Wait(0.8);
        await Shot("13_paint_factory");
        _view.Paint(job =>
        {
            job.Outer = 0.58f;
            job.Inner = 0.4f;
        });
        await Wait(0.3);
        await Shot("14_paint_two_colours");
        _view.Paint(job =>
        {
            job.Detail = true;
            job.Head = 0.92f;
            job.Arms = 0.12f;
            job.Legs = 0.7f;
        });
        await Wait(0.3);
        await Shot("15_paint_detail");
        _view.ShowTab(WorkshopTab.Parts);
        await Wait(0.8);
        await Shot("16_painted_parts");
        _view.HoverPart(spike);
        await Wait(0.2);
        _view.Install(spike);
        await Wait(2.2);
        _view.HoverPart(null);
        await Wait(0.3);
        await Shot("17_painted_swap");

        _view.ShowTab(WorkshopTab.Paint);
        _view.Paint(job => job.Head = 0.45f);
        await Wait(0.8);
        await Shot("18_head_painted");
        if (OS.GetCmdlineUserArgs().Contains("--perf"))
        {
            PrintFrameTimes();
        }

        GetTree().Quit();
    }

    // Frame times ("-- --perf"): the screen's refresh lock is switched off so each frame shows its real cost,
    // and the worst and average frame of every half second are printed when the scripted visit ends.
    private readonly List<(double At, double Worst, double Average)> _windows = [];
    private double _clock;
    private double _windowStart;
    private double _windowWorst;
    private int _windowFrames;

    public override void _Process(double delta)
    {
        _clock += delta;
        _windowWorst = Math.Max(_windowWorst, delta);
        _windowFrames++;
        if (_clock - _windowStart >= 0.5)
        {
            _windows.Add((_windowStart, _windowWorst * 1000.0, (_clock - _windowStart) / _windowFrames * 1000.0));
            _windowStart = _clock;
            _windowWorst = 0.0;
            _windowFrames = 0;
        }
    }

    private void PrintFrameTimes()
    {
        foreach ((double at, double worst, double average) in _windows)
        {
            GD.Print($"PERF t={at:F1}s average={average:F2}ms worst={worst:F1}ms");
        }

        GD.Print($"PERF collections gen0={GC.CollectionCount(0)} gen1={GC.CollectionCount(1)} gen2={GC.CollectionCount(2)}");
        {
        }
    }

    /// <summary>"-- --arms": saves each arm alone on a see-through background to art/render/arms, the raw
    /// material for the mod's icons (art/tools/make_icons.py cuts them to size).</summary>
    private async Task RenderArms(WorkshopPart[] parts)
    {
        const int size = 768;
        string folder = Path.Combine(_repo, "art", "render", "arms");
        Directory.CreateDirectory(folder);
        SubViewport viewport = new()
        {
            Size = new Vector2I(size, size), TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        string[] names = ["axe", "hammer", "spike", "prong", "shield", "speaker", "sword", "flail", "gun", "fist", "gripper", "lantern",
            "crossbow", "lance", "stinger", "bomb", "globe", "clam",
            "tusk", "ghostblade", "raideraxe", "livingshield", "cube", "crusher"];
        for (int i = 0; i < parts.Length; i++)
        {
            if (AxebotRig.Create(moving: false) is not { } rig)
            {
                GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
                return;
            }

            rig.ShowOnly(parts[i].Slot);
            rig.SetGraft(parts[i].Slot, parts[i].Graft);

            // A little small and left of the middle: a borrowed piece can reach well past the arm's own end.
            rig.Node.Scale = new Vector2(-0.26f, 0.26f);
            viewport.AddChild(rig.Node);
            for (int frame = 0; frame < 12; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                rig.Node.Position = new Vector2(size * 0.38f, size * 0.5f) - rig.LimbCenterLocal(parts[i].Slot) * rig.Node.Scale;
            }

            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            viewport.GetTexture().GetImage().SavePng(Path.Combine(folder, names[i] + ".png"));
            // Hidden rather than freed: the tree clears everything away in the right order when it quits.
            rig.Node.Visible = false;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // The borrowed arms on the whole Axebot, a pair at a time, facing right as in the game: worn_0.png on.
        WorkshopPart[] axes = parts.Where(part => part.Slot == AxebotRig.AxeArm && !part.IsBasic).ToArray();
        WorkshopPart[] hammers = parts.Where(part => part.Slot == AxebotRig.HammerArm && !part.IsBasic).ToArray();
        for (int i = 0; i < Math.Max(axes.Length, hammers.Length); i++)
        {
            if (AxebotRig.Create(moving: false) is not { } rig)
            {
                return;
            }

            rig.SetGraft(AxebotRig.AxeArm, axes[i % axes.Length].Graft);
            rig.SetGraft(AxebotRig.HammerArm, hammers[i % hammers.Length].Graft);
            rig.Node.Scale = new Vector2(-0.3f, 0.3f);
            rig.Node.Position = new Vector2(size * 0.42f, size * 0.9f);
            viewport.AddChild(rig.Node);
            for (int frame = 0; frame < 12; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            viewport.GetTexture().GetImage().SavePng(Path.Combine(folder, $"worn_{i}.png"));
            rig.Node.Visible = false;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>"-- --thumb" (or "--thumb=backdrop.png"): big stills of the golden hammer coming down, for the
    /// mod's picture on the Steam Workshop (art/tools/make_thumbnail.py puts the word on them), to
    /// art/render/thumbnail/shots. See-through behind the Axebot unless a backdrop is named: the blast's
    /// light is added to what is behind it, so the stills from the blow on want one. Start the engine with
    /// --fixed-fps 60, so that a frame is a sixtieth of a second.
    /// "--thumb-alloy": 초합금 장갑 instead (the seven gems circling, the prism burst, the gold and its blaze),
    /// as alloy_&lt;frame&gt;.png; all of it is flat paint, so these need no backdrop.</summary>
    private async Task RenderThumb(string? backdrop, bool alloy = false)
    {
        const int size = 2048;
        const float scale = 0.27f;
        string folder = Path.Combine(_repo, "art", "render", "thumbnail", "shots");
        Directory.CreateDirectory(folder);
        SubViewport viewport = new()
        {
            Size = new Vector2I(size, size), TransparentBg = backdrop == null, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        if (backdrop != null)
        {
            Texture2D picture = ImageTexture.CreateFromImage(Image.LoadFromFile(backdrop));
            viewport.AddChild(new Sprite2D { Texture = picture, Centered = false, Scale = Vector2.One * size / picture.GetWidth() });
        }

        Node2D stage = new();
        viewport.AddChild(stage);
        if (AxebotRig.Create() is not { } hero)
        {
            GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
            return;
        }

        stage.AddChild(hero.Node);
        if (AxebotMoves.Attach(hero.Node, null, hero.BodyPaint) is not { } moves)
        {
            GD.PrintErr("The Axebot would not take its moves.");
            return;
        }

        moves.GoldenHammerStrike.SetPicture(
            ImageTexture.CreateFromImage(Image.LoadFromFile(Path.Combine(_repo, "SuperAxebot", "images", "moves", "golden_hammer.png"))));
        // 초합금 장갑: the chest in the middle of the still, since its rays run out to every side.
        Vector2 feet = alloy ? new Vector2(size * 0.5f, size * 0.72f) : new Vector2(size * 0.27f, size * 0.84f);
        hero.Node.Scale = new Vector2(-scale, scale);
        hero.Node.Position = feet;
        hero.SetPaint(new PaintJob());
        moves.SetGlow(FurnacePalette.FactoryGlow);
        Node2D front = new();
        stage.AddChild(front);
        for (int frame = 0; frame < 30; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Held up with its rockets lit, on its way down, and the blow (which lands on frame 60).
        // 초합금 장갑: the gems on their ring, the ring closing, the burst (frame 96), the gold held.
        int[] wanted = alloy
            ? [36, 48, 54, 60, 66, 72, 80, 88, 98, 100, 102, 105, 108, 114, 120, 126, 132, 140]
            : [36, 44, 50, 52, 54, 56, 58, 62, 66, 72, 80];
        if (alloy)
        {
            moves.PlayAlloyAwakening();
        }
        else
        {
            moves.PlayGoldenHammerStrike([feet + new Vector2(1080f, -170f)], [null], front);
        }

        for (int frame = 1; frame <= wanted[^1]; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (wanted.Contains(frame))
            {
                await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                viewport.GetTexture().GetImage().SavePng(Path.Combine(folder, alloy ? $"alloy_{frame:000}.png" : $"{frame:00}.png"));
            }
        }
    }

    /// <summary>"-- --head": saves the whole Axebot and its head alone, facing right as in the game, to
    /// art/render/head. These are the pictures shown to an image model when asking for new heads.</summary>
    private async Task RenderHead()
    {
        const int size = 1024;
        string folder = Path.Combine(_repo, "art", "render", "head");
        Directory.CreateDirectory(folder);
        SubViewport viewport = new()
        {
            Size = new Vector2I(size, size), TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        foreach ((string name, float scale, Vector2 feet, bool headOnly) in new[]
                 {
                     ("body", 0.3f, new Vector2(size * 0.45f, size * 0.95f), false),
                     ("head", 0.55f, new Vector2(size * 0.3f, size * 1.75f), true)
                 })
        {
            if (AxebotRig.Create(moving: false) is not { } rig)
            {
                GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
                return;
            }

            if (headOnly)
            {
                rig.ShowOnlySlots(AxebotRig.HeadSlots);
            }

            rig.Node.Scale = new Vector2(-scale, scale);
            rig.Node.Position = feet;
            viewport.AddChild(rig.Node);
            for (int frame = 0; frame < 12; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            viewport.GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));
            rig.Node.Visible = false;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>"-- --heads": the Axebot wearing each head card from art/gen/heads/cut in turn, facing right as
    /// in a fight, saved to art/render/head/on_body. The first picture, "_own", is its own head.</summary>
    private async Task RenderHeadsOnBody()
    {
        const int size = 1024;
        string cards = Path.Combine(_repo, "art", "gen", "heads", "cut");
        string folder = Path.Combine(_repo, "art", "render", "head", "on_body");
        Directory.CreateDirectory(folder);
        SubViewport viewport = new()
        {
            Size = new Vector2I(size, size), TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        string?[] files = [null, .. Directory.GetFiles(cards, "*.png").OrderBy(file => file)];
        foreach (string? file in files)
        {
            if (AxebotRig.Create(moving: false) is not { } rig)
            {
                GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
                return;
            }

            if (file != null)
            {
                rig.SetHead(ImageTexture.CreateFromImage(Image.LoadFromFile(file)));
            }

            rig.Node.Scale = new Vector2(-0.3f, 0.3f);
            rig.Node.Position = new Vector2(size * 0.45f, size * 0.95f);
            viewport.AddChild(rig.Node);
            for (int frame = 0; frame < 12; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            if (file == files[1])
            {
                foreach (Node child in rig.Node.GetChildren())
                {
                    if (child is Node2D node && child.IsClass("SpineSlotNode") && child.Get("slot_name").AsString() == "head")
                    {
                        GD.Print($"head slot node: rotation {Mathf.RadToDeg(node.Rotation):0.00} scale {node.Scale} at {node.Position}");
                    }
                }
            }

            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            string name = file == null ? "_own" : Path.GetFileNameWithoutExtension(file);
            viewport.GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));
            rig.Node.Visible = false;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>The game's screens copy the screen for their own effects before the mod's things are drawn, and
    /// the engine hands that old copy to every later effect that reads the screen without taking a copy of
    /// its own. This stands in for it: a copy taken while only a loud green is on the screen, so that an
    /// effect which forgot its copy shows green in the film, instead of looking right here and wrong in the
    /// game.</summary>
    private void AddEarlierScreenCopy()
    {
        ColorRect marker = new() { Color = new Color(0f, 1f, 0f) };
        marker.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(marker);
        AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
    }

    /// <summary>"-- --move=great_eruption" (or rocket_punch): plays one of the Axebot's moves on a bare stage,
    /// for filming (run.ps1 starts the engine in its film-writing mode and turns the result into
    /// art/render/moves/&lt;move&gt;.mp4). Three takes: close up, at about the size and distance of a fight with
    /// something to hit, and that again repainted. The screen shake stands in for the game's own, which the
    /// mod asks for on the same beats.</summary>
    private async Task FilmMoves(string move)
    {
        Vector2 screen = GetViewportRect().Size;
        AddEarlierScreenCopy();
        ColorRect wall = new() { Color = new Color(0.17f, 0.14f, 0.16f) };
        wall.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(wall);
        ColorRect floor = new() { Color = new Color(0.24f, 0.2f, 0.2f), Position = new Vector2(0f, screen.Y * 0.8f), Size = new Vector2(screen.X, screen.Y * 0.2f) };
        AddChild(floor);
        // "--backdrop=<picture>": a picture behind the stage in place of the bare wall and floor, for films
        // that are to be shown to people ("forge" is the mod's own character-select background).
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--backdrop=")) is { } named
            && named["--backdrop=".Length..] is { Length: > 0 } backdrop)
        {
            string file = backdrop == "forge" ? Path.Combine(_repo, "SuperAxebot", "images", "select", "background.png") : backdrop;
            TextureRect picture = new()
            {
                Texture = ImageTexture.CreateFromImage(Image.LoadFromFile(file)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
            };
            picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(picture);
        }

        Node2D stage = new();
        AddChild(stage);

        if (AxebotRig.Create() is not { } hero || AxebotRig.Create() is not { } dummy)
        {
            GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
            return;
        }

        stage.AddChild(dummy.Node);
        stage.AddChild(hero.Node);
        // "--worn": the Axebot and its companions wear a head card, and the Axebot two grafted arms, put on the
        // way the game puts them on in a fight (HeadMount.Attach, ArmGraftMount) and not the workshop's way,
        // to see that a move which takes a body apart takes the worn head and arms along.
        Texture2D? wornCard = OS.GetCmdlineUserArgs().Contains("--worn")
            ? ImageTexture.CreateFromImage(Image.LoadFromFile(Path.Combine(_repo, "art", "gen", "heads", "cut", "bucket.png")))
            : null;
        void Dress(AxebotRig rig, bool arms)
        {
            if (wornCard == null)
            {
                return;
            }

            HeadMount.Attach(rig.Node, rig.Painter.HeadMaterial)?.Wear(wornCard);
            if (arms)
            {
                ArmGraftMount.Attach(rig.Node, rig.Painter)?.Wear(WorkshopGrafts.KnightFlail, WorkshopGrafts.AmalgamLantern);
            }
        }

        Dress(hero, arms: true);
        string door = Path.Combine(_repo, "SuperAxebot", "images", "moves", "hatch_door.png");
        AxebotMoves? moves = AxebotMoves.Attach(hero.Node,
            File.Exists(door) ? ImageTexture.CreateFromImage(Image.LoadFromFile(door)) : null, hero.BodyPaint);
        if (moves == null)
        {
            GD.PrintErr("The Axebot would not take its moves.");
            return;
        }

        float shake = 0f;
        RandomNumberGenerator dice = new() { Seed = 3 };
        void Flinch()
        {
            if (dummy.Node.Visible)
            {
                GodotObject? state = dummy.Node.Call("get_animation_state").AsGodotObject();
                state?.Call("set_animation", "hurt", false, 0);
                state?.Call("add_animation", "idle_loop", 0f, true, 0);
            }
        }

        moves.GreatEruption.Beat += beat =>
        {
            shake = beat switch { "burst" => 16f, "hit" => 9f, "slam" => 7f, _ => shake };
            if (beat == "hit")
            {
                Flinch();
            }
        };
        moves.RocketPunch.Beat += beat =>
        {
            shake = beat switch { "launch" => 8f, "punch" => 12f, "dock" => 7f, "smash" => 20f, "land" => 26f, _ => shake };
            if (beat is "punch" or "smash")
            {
                Flinch();
            }
        };
        // What the drill does to the screen goes behind the fighters, in front of the wall and floor.
        AddChild(moves.DrillBreak.Backdrop.Node);
        MoveChild(moves.DrillBreak.Backdrop.Node, stage.GetIndex());
        moves.TruckRush.Beat += beat =>
        {
            shake = beat switch { "split" => 14f, "thud" => 16f, "clunk" => 6f, "built" => 9f, "go" => 8f, "crash" => 30f, "bounce" => 4f, "snap" => 6f, "whole" => 9f, _ => shake };
            if (beat == "crash")
            {
                Flinch();
            }
        };
        moves.Barrier.Beat += beat =>
        {
            shake = beat switch { "open" => 7f, "hit" => 10f, "break" => 22f, _ => shake };
        };
        moves.AlloyAwakening.Beat += beat =>
        {
            shake = beat switch { "gather" => 5f, "flash" => 13f, _ => shake };
        };
        moves.BlackHoleLook.Beat += beat =>
        {
            shake = beat switch
            {
                "pull" => 15f, "rise" => 6f, "hole" => 18f, "burst" => 5f, "reflect" => 12f,
                "gamma_fire" => 44f, "gamma_burst" => 26f, _ => shake
            };
        };
        moves.BuddyGulp.Beat += beat =>
        {
            shake = beat switch { "open" => 9f, "tug" => 4f, "rip" => 3f, "in" => 4f, "slam" => 13f, "gulp" => 6f, "burp" => 4f, _ => shake };
        };
        moves.MegatonStrike.Beat += beat =>
        {
            shake = beat switch { "impact" => 17f, "wave" => 14f, _ => shake };
        };
        moves.ScrapPouch.Beat += beat =>
        {
            shake = beat switch { "open" => 8f, "hit" => 6f, "slam" => 9f, _ => shake };
            if (beat == "hit")
            {
                Flinch();
            }
        };
        moves.GoldenHammerStrike.Beat += beat =>
        {
            shake = beat switch { "call" => 8f, "ignite" => 18f, "impact" => 52f, "press" => 30f, "small" => 5f, _ => shake };
        };
        string goldenHammer = Path.Combine(_repo, "SuperAxebot", "images", "moves", "golden_hammer.png");
        if (File.Exists(goldenHammer))
        {
            moves.GoldenHammerStrike.SetPicture(ImageTexture.CreateFromImage(Image.LoadFromFile(goldenHammer)));
        }
        moves.SacrificeCannon.Beat += beat =>
        {
            shake = beat switch { "open" => 9f, "slam" => 13f, "fire" => 30f, "pierce" => 14f, "boom" => 44f, "after" => 20f, "shut" => 6f, _ => shake };
        };
        moves.BuddyBarrage.Beat += beat =>
        {
            shake = beat switch { "uppercut" => 26f, "punch" => 9f, "hit" => 8f, "smash" => 22f, "crash" => 20f, "land" => 5f, _ => shake };
        };
        moves.SynchroKick.Beat += beat =>
        {
            shake = beat switch { "leap" => 7f, "hit" => 34f, "land" => 8f, "grind" => 9f, "pierce" => 22f, "boom" => 40f, _ => shake };
            if (beat == "hit")
            {
                Flinch();
            }
            else if (beat == "boom")
            {
                // In a fight the enemy is dead by now and the game takes it away.
                dummy.Node.Visible = false;
            }
        };
        GetTree().ProcessFrame += () =>
        {
            stage.Position = new Vector2(dice.RandfRange(-1f, 1f), dice.RandfRange(-1f, 1f)) * shake;
            shake = Mathf.Max(0f, shake - 60f * (float)GetProcessDeltaTime());
        };

        float ground = screen.Y * 0.86f;
        async Task Take(float size, float heroAt, float? dummyAt, PaintJob paint)
        {
            hero.Node.Scale = new Vector2(-size, size);
            hero.Node.Position = new Vector2(screen.X * heroAt, ground);
            hero.SetPaint(paint);
            moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
            dummy.Node.Visible = dummyAt != null;
            dummy.Node.Scale = new Vector2(size, size);
            dummy.Node.Position = new Vector2(screen.X * (dummyAt ?? 2f), ground);
            await Wait(0.7);
            Vector2? aim = dummyAt == null ? null : dummy.Node.GlobalPosition + new Vector2(0f, -1300f * size);
            if (move == "truck_rush")
            {
                moves.PlayTruckRush(aim, dummyAt == null ? null : dummy.Node);
                await Wait(TruckRush.Length + 0.8);
            }
            else if (move == "rocket_punch")
            {
                moves.PlayRocketPunch(aim, dummyAt == null ? null : dummy.Node);
                await Wait(RocketPunch.Length + 0.7);
            }
            else if (move == "black_hole")
            {
                moves.BlackHoleLook.Enter();
                await Wait(BlackHoleLook.Length + 1.35);
                moves.BlackHoleLook.Leave();
                await Wait(1.2);
            }
            else if (move == "alloy_awakening")
            {
                moves.PlayAlloyAwakening();
                await Wait(AlloyAwakening.Length + 0.7);
            }
            else
            {
                // "ink_eruption" is 벤텀's alone; "mix_eruption" is several discs' brews at once, twice over.
                EruptionBrew[] brews = move switch
                {
                    "ink_eruption" => [EruptionBrew.Ink],
                    "mix_eruption" => Mix(),
                    _ => []
                };
                moves.PlayGreatEruption(aim, brews);
                if (move == "mix_eruption")
                {
                    await Wait(GreatEruption.DryTime + 0.1);
                    moves.PlayGreatEruption(aim, brews, again: true);
                }

                await Wait(GreatEruption.Length + (move == "great_eruption" ? 0.7 : 2.2));
            }
        }

        await Wait(0.3);
        if (move == "barrier")
        {
            // Up, a blow it stops, a blow that breaks it; then with an enemy doing the hitting (the Axebot's
            // own attack: the hammer is stopped, the axe goes through); then repainted, and lowered unbroken.
            void Set(float size, float heroAt, float? dummyAt, PaintJob paint)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                dummy.Node.Visible = dummyAt != null;
                dummy.Node.Scale = new Vector2(size, size);
                dummy.Node.Position = new Vector2(screen.X * (dummyAt ?? 2f), ground);
            }

            async Task Attacked(float size)
            {
                GodotObject? state = dummy.Node.Call("get_animation_state").AsGodotObject();
                state?.Call("set_animation", "attack", false, 0);
                state?.Call("add_animation", "idle_loop", 0f, true, 0);
                Vector2 from = dummy.Node.GlobalPosition + new Vector2(0f, -1700f * size);
                await Wait(0.19);
                moves.Barrier.Hit(from);
                await Wait(0.4);
                moves.Barrier.Break(dummy.Node.GlobalPosition + new Vector2(0f, -1900f * size));
            }

            Set(0.2f, 0.3f, null, new PaintJob());
            await Wait(0.6);
            moves.Barrier.Raise();
            await Wait(1.7);
            moves.Barrier.Hit();
            await Wait(1.1);
            moves.Barrier.Break();
            await Wait(1.6);

            Set(0.15f, 0.22f, 0.76f, new PaintJob());
            await Wait(0.5);
            moves.Barrier.Raise();
            await Wait(1.3);
            await Attacked(0.15f);
            await Wait(1.7);

            Set(0.15f, 0.22f, 0.76f, new PaintJob { Outer = 0.58f, Inner = 0.4f });
            await Wait(0.5);
            moves.Barrier.Raise();
            await Wait(1.3);
            moves.Barrier.Lower();
            await Wait(0.8);
            moves.Barrier.Raise();
            await Wait(1.0);
            await Attacked(0.15f);
            await Wait(1.5);
            return;
        }

        if (move == "buddy_gulp")
        {
            // A companion in front of the Axebot (another Axebot, in the same paint), nobody else. Far off, so
            // that it is seen dragged; then at fight size and close; then repainted.
            dummy.Node.Visible = false;
            Node2D front = new();
            stage.AddChild(front);

            async Task Meal(float size, float heroAt, float buddyAt, PaintJob paint)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                // A new companion each time: the last one is eaten.
                if (AxebotRig.Create() is not { } buddy)
                {
                    return;
                }

                buddy.SetPaint(paint);
                Dress(buddy, arms: false);
                buddy.Node.Scale = new Vector2(-size, size);
                buddy.Node.Position = new Vector2(screen.X * buddyAt, ground + 10f);
                stage.AddChild(buddy.Node);
                stage.MoveChild(front, -1);
                await Wait(0.9);
                moves.PlayBuddyGulp(buddy.Node, front);
                await Wait(BuddyGulp.Length + 0.9);
                buddy.Node.QueueFree();
            }

            await Meal(0.16f, 0.27f, 0.72f, new PaintJob());
            await Meal(0.13f, 0.24f, 0.42f, new PaintJob());
            await Meal(0.13f, 0.24f, 0.56f, new PaintJob { Outer = 0.58f, Inner = 0.4f });
            return;
        }

        if (move == "stock_arrivals")
        {
            dummy.Node.Visible = false;
            hero.Node.Scale = new Vector2(-0.109f, 0.109f);
            hero.Node.Position = new Vector2(screen.X * 0.195f, ground);
            if (WeaponGetShow.Dummy.Create() is not { } foe) return;
            stage.AddChild(foe.Node);
            foe.Node.Visible = true;
            foe.Node.Position = new Vector2(screen.X * 0.865f, ground);
            foe.Node.Scale = Vector2.One * 0.68f;
            await Wait(0.33);
            foreach (var kind in Enum.GetValues<BuddyArrival.Kind>())
            {
                if (AxebotRig.Create() is not { } buddy) return;
                Dress(buddy, arms: false);
                buddy.Node.Scale = new Vector2(-0.109f, 0.109f);
                buddy.Node.Position = new Vector2(screen.X * 0.51f, ground + 5f);
                stage.AddChild(buddy.Node);
                GD.Print($"Stock: {kind} at {Engine.GetProcessFrames()}");
                if (kind == BuddyArrival.Kind.Vanilla)
                {
                    var state = buddy.Node.Call("get_animation_state").AsGodotObject();
                    state?.Call("set_animation", "respawn", false, 0);
                    state?.Call("add_animation", "idle_loop", true, 0);
                }
                else if (!BuddyArrival.Play(buddy.Node, kind, 1f, beat =>
                    shake = beat switch { "slam" => 15f, "touch" => 2f, _ => shake }))
                    throw new InvalidOperationException("Missing Stock rig");
                await Wait(BuddyArrival.Length(kind) + 0.34f);
                buddy.Node.QueueFree();
                await Wait(0.13);
            }
            return;
        }

        if (move == "rocket_restore")
        {
            // Probe a post-card Curl and a changed combat layout while the uppercut is still in flight.
            dummy.Node.Visible = false;
            hero.Node.Scale = new Vector2(-0.115f, 0.115f);
            hero.Node.Position = new Vector2(screen.X * 0.2f, ground);
            Node2D holder = new() { Position = new Vector2(screen.X * 0.75f, ground - 65f) };
            stage.AddChild(holder);
            var foe = AxebotRig.CreateSprite("louse_progenitor/louse_progenitor", "louse_progenitor_skel_data.tres")
                ?? throw new InvalidOperationException("Needs the Louse Progenitor preview rig");
            holder.AddChild(foe);
            foe.Position = new Vector2(-7, 9);
            foe.Scale = Vector2.One * 0.16f;
            var state = foe.Call("get_animation_state").AsGodotObject()!;
            state.Call("set_animation", "idle_loop", true, 0);
            Transform2D home = foe.Transform;
            await Wait(0.38);
            void Punch() => moves.PlayRocketPunch(foe.GlobalPosition + Vector2.Up * 130, foe);
            Punch();
            await Wait(RocketPunch.SmashTime + 0.24f);
            float airborne = foe.Position.DistanceTo(home.Origin);
            state.Call("set_animation", "curl", false, 0);
            state.Call("add_animation", "curled_loop", true, 0);
            holder.Position += new Vector2(24, 64);
            holder.Scale = new Vector2(0.94f, 0.94f);
            await Wait(RocketPunch.Length - moves.RocketPunch.Clock + 0.18f);
            float landed = foe.Position.DistanceTo(home.Origin);
            bool normal = foe.Transform.IsEqualApprox(home) && !moves.RocketPunch.Playing;
            GD.Print($"Rocket probe: airborne={airborne:F2}, landed={landed:F2}, normal={normal}");
            foe.Transform = home;
            Punch();
            await Wait(RocketPunch.SmashTime + 0.18f);
            holder.Position += new Vector2(-12, -31);
            moves.StopAll();
            bool interrupted = foe.Transform.IsEqualApprox(home);
            Punch();
            await Wait(RocketPunch.PunchTime + 0.03f);
            if (!moves.RocketPunch.ArmFinish(stage, stage)) throw new InvalidOperationException("No finisher");
            await Wait(RocketPunch.SmashTime - moves.RocketPunch.Clock + 0.14f);
            bool zoom = foe.Transform.IsEqualApprox(home);
            moves.StopAll();
            await Wait(0.4);
            GD.Print($"Rocket probe: interrupted={interrupted}, zoom={zoom}, cancelled={foe.Transform.IsEqualApprox(home)}");
            if (!normal || airborne > 0.01f || !interrupted || !zoom || !foe.Transform.IsEqualApprox(home))
                throw new InvalidOperationException("Rocket Strike wrote into the target's transform");
            return;
        }


        if (move == "rocket_finish")
        {
            dummy.Node.Visible = false;
            if (WeaponGetShow.Dummy.Create() is not { } foe) return;
            var behind = new Node2D();
            stage.AddChild(behind);
            stage.MoveChild(behind, 0);
            stage.AddChild(foe.Node);
            hero.Node.Scale = new Vector2(-0.13f, 0.13f);
            hero.Node.Position = new Vector2(screen.X * 0.202f, ground);
            foe.Node.Visible = true;
            foe.Node.Scale = Vector2.One * 0.81f;
            foe.Node.Position = new Vector2(screen.X * 0.746f, ground);
            moves.RocketPunch.Beat += beat =>
            {
                shake = beat switch { "finish" => 14f, "ring" => 25f, "game" => 8f, _ => shake };
                if (beat == "punch") foe.React(true);
                if (beat == "ring") foe.Node.Visible = false;
            };
            await Wait(0.53);
            moves.PlayRocketPunch(foe.Node.GlobalPosition + Vector2.Up * 176f, foe.Node);
            await Wait(RocketPunch.PunchTime);
            if (!moves.RocketPunch.ArmFinish(behind, stage)) throw new InvalidOperationException("No finisher");
            await Wait(RocketPunch.ExitTime - moves.RocketPunch.Clock);
            moves.RocketPunch.ConfirmFinish();
            await Wait(RocketPunch.FinishLength - moves.RocketPunch.Clock + 0.36f);
            return;
        }

        if (move == "roller_finish")
        {
            dummy.Node.Visible = false;
            if (WeaponGetShow.Dummy.Create() is not { } foe) return;
            stage.AddChild(foe.Node);
            stage.MoveChild(foe.Node, 0);
            var front = new Node2D();
            stage.AddChild(front);
            var rollerSource = File.ReadAllText(Path.Combine(_repo, "SuperAxebot", "images", "moves", "road_roller.svg"));
            using var rollerImage = new Image();
            if (rollerImage.LoadSvgFromString(rollerSource) != Error.Ok) throw new InvalidDataException("road_roller.svg");
            var roller = ImageTexture.CreateFromImage(rollerImage);
            // Match the combat room's 1080p layout and the Axebot sprite's offset from its feet.
            float unit = screen.Y / 1080f;
            hero.Node.Scale = new Vector2(-0.13f, 0.13f) * unit;
            hero.Node.Position = new Vector2(screen.X * 0.204f, (540f + 200f - 44f) * unit);
            foe.Node.Visible = true;
            foe.Node.Scale = Vector2.One * unit;
            foe.Node.Position = new Vector2(screen.X * 0.708f, (540f + 200f) * unit);
            moves.Roller.Beat += beat =>
            {
                shake = beat switch { "jump" => 6f, "impact" => 24f, "clank" => 10f, "roar" => 9f, _ => shake };
                if (beat == "impact") foe.Node.Visible = false;
            };
            await Wait(0.53);
            moves.PlayRoller(roller, [foe.Node.GlobalPosition + Vector2.Up * (182f * unit)], front);
            await Wait(RoadRollerFinish.Length + 0.3);
            return;
        }

        if (move == "golden_hammer_strike")
        {
            // 황금 망치 타격: a row of enemies (Axebots, darkened). Three at a fight's distance, then one
            // close, then three again repainted at a third of the speed from just before the hammer is let go.
            List<AxebotRig> foes = [dummy];
            for (int i = 0; i < 2; i++)
            {
                if (AxebotRig.Create() is { } foe)
                {
                    stage.AddChild(foe.Node);
                    stage.MoveChild(foe.Node, 0);
                    foes.Add(foe);
                }
            }

            foreach (AxebotRig foe in foes)
            {
                foe.Node.Modulate = new Color(0.6f, 0.62f, 0.78f);
            }

            Node2D front = new();
            stage.AddChild(front);
            moves.GoldenHammerStrike.Beat += beat =>
            {
                // The card's damage lands with the hammer.
                if (beat != "impact")
                {
                    return;
                }

                foreach (AxebotRig foe in foes.Where(foe => foe.Node.Visible))
                {
                    GodotObject? state = foe.Node.Call("get_animation_state").AsGodotObject();
                    state?.Call("set_animation", "hurt", false, 0);
                    state?.Call("add_animation", "idle_loop", 0f, true, 0);
                }
            };

            async Task Blow(float size, float heroAt, float[] foesAt, PaintJob paint, double slow)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                for (int i = 0; i < foes.Count; i++)
                {
                    foes[i].Node.Visible = i < foesAt.Length;
                    foes[i].Node.Scale = new Vector2(size * 0.85f, size * 0.85f);
                    foes[i].Node.Position = new Vector2(screen.X * (i < foesAt.Length ? foesAt[i] : 2f), ground - (i == 1 ? 24f : 0f));
                }

                stage.MoveChild(front, -1);
                await Wait(0.9);
                List<AxebotRig> struck = foes.Where(foe => foe.Node.Visible).ToList();
                moves.PlayGoldenHammerStrike(
                    struck.Select(foe => foe.Node.GlobalPosition + new Vector2(0f, -1300f * size * 0.85f * 0.5f)).ToArray(),
                    struck.Select(foe => (Node2D?)foe.Node).ToArray(), front);
                if (slow < 1.0)
                {
                    await Wait(0.76);
                    Engine.TimeScale = slow;
                    await Wait(0.9);
                    Engine.TimeScale = 1.0;
                    await Wait(GoldenHammerBlow.Length - 0.76 - 0.9 * slow + 0.9);
                }
                else
                {
                    await Wait(GoldenHammerBlow.Length + 0.9);
                }
            }

            await Blow(0.14f, 0.2f, [0.62f, 0.78f, 0.92f], new PaintJob(), 1.0);
            await Blow(0.17f, 0.24f, [0.62f], new PaintJob(), 1.0);
            await Blow(0.14f, 0.2f, [0.62f, 0.78f, 0.92f], new PaintJob { Outer = 0.58f, Inner = 0.4f }, 0.3);
            return;
        }

        if (move == "flourish")
        {
            // What cards with no move of their own get: the rig's own buff motion (the axe and the hammer
            // struck together), 리미터 해제's steam and red heat, and something going up where the companion
            // would stand; then all of them again repainted, and the steam once more at a third of the speed.
            dummy.Node.Visible = false;
            Node2D front = new();
            stage.AddChild(front);
            foreach (PaintJob paint in new[] { new PaintJob(), new PaintJob { Outer = 0.58f, Inner = 0.4f } })
            {
                hero.Node.Scale = new Vector2(-0.14f, 0.14f);
                hero.Node.Position = new Vector2(screen.X * 0.3f, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                await Wait(0.7);
                GodotObject? state = hero.Node.Call("get_animation_state").AsGodotObject();
                state?.Call("set_animation", "sharpen", false, 0);
                state?.Call("add_animation", "idle_loop", 0f, true, 0);
                await Wait(1.7);
                moves.PlayFlourish(QuickFlourish.Kind.Vent, null, front);
                await Wait(1.8);
                moves.PlayFlourish(QuickFlourish.Kind.Blast, new Vector2(screen.X * 0.48f, ground - 150f), front);
                await Wait(1.6);
            }

            Engine.TimeScale = 1.0 / 3.0;
            moves.PlayFlourish(QuickFlourish.Kind.Vent, null, front);
            await Wait(1.5);
            Engine.TimeScale = 1.0;
            return;
        }

        if (move == "scrap_pouch")
        {
            // 고철 주머니: three pieces, eight, sixteen; then eight again repainted at a third of the speed,
            // and five at an enemy that goes down after the second (the rest are not thrown).
            Node2D front = new();
            stage.AddChild(front);
            async Task Dig(float size, float heroAt, float foeAt, int count, PaintJob paint, double slow, int enough = 0)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                dummy.Node.Visible = true;
                dummy.Node.Scale = new Vector2(size, size);
                dummy.Node.Position = new Vector2(screen.X * foeAt, ground);
                stage.MoveChild(front, -1);
                await Wait(0.7);
                void Down(int blow, bool last)
                {
                    if (enough > 0 && blow == enough - 1)
                    {
                        dummy.Node.Visible = false;
                        moves.ScrapPouch.Enough();
                    }
                }

                moves.ScrapPouch.Struck += Down;
                Engine.TimeScale = slow;
                moves.PlayScrapPouch(dummy.Node.GlobalPosition + new Vector2(0f, -1300f * size), count, front);
                await Wait(ScrapPouch.LengthFor(count) + 0.2);
                Engine.TimeScale = 1.0;
                await Wait(0.9);
                moves.ScrapPouch.Struck -= Down;
            }

            await Dig(0.14f, 0.22f, 0.7f, 3, new PaintJob(), 1.0);
            await Dig(0.14f, 0.22f, 0.7f, 8, new PaintJob(), 1.0);
            await Dig(0.14f, 0.22f, 0.7f, 16, new PaintJob(), 1.0);
            await Dig(0.17f, 0.26f, 0.62f, 8, new PaintJob { Outer = 0.58f, Inner = 0.4f }, 0.3);
            await Dig(0.14f, 0.22f, 0.7f, 5, new PaintJob(), 1.0, enough: 2);
            return;
        }

        if (move == "idle_duet")
        {
            if (AxebotRig.Create() is not { } partner) return;
            stage.AddChild(partner.Node);
            Dress(partner, arms: false);
            hero.Node.Scale = new Vector2(-0.136f, 0.136f);
            hero.Node.Position = new Vector2(screen.X * 0.213f, ground);
            partner.Node.Scale = new Vector2(-0.102f, 0.102f);
            partner.Node.Position = new Vector2(screen.X * 0.524f, ground + 6f);
            dummy.Node.Visible = false;
            if (WeaponGetShow.Dummy.Create() is not { } foe) return;
            stage.AddChild(foe.Node);
            foe.Node.Visible = true;
            foe.Node.Scale = Vector2.One * 0.74f;
            foe.Node.Position = new Vector2(screen.X * 0.84f, ground);
            await Wait(0.42);
            bool resolving = true, playerTurn = true;
            moves.InviteDuet(partner.Node, () => playerTurn, () => !resolving);
            await Wait(0.25);
            resolving = false;
            // One invitation, two complete phrases, then end the turn mid-step.
            await Wait(2.5 + 0.16 + 2 * 1.8 + 0.84);
            playerTurn = false;
            await Wait(0.55);
            return;
        }

        if (move == "megaton_strike")
        {
            dummy.Node.Visible = false;
            List<WeaponGetShow.Dummy> foes = [];
            for (int i = 0; i < 3; i++)
            {
                if (WeaponGetShow.Dummy.Create() is not { } foe) return;
                stage.AddChild(foe.Node);
                stage.MoveChild(foe.Node, 0);
                foes.Add(foe);
            }

            Node2D front = new();
            stage.AddChild(front);
            moves.MegatonStrike.Beat += beat =>
            {
                if (beat == "impact") foes[0].React(true);
            };

            async Task Blow(float size, float heroAt, float[] foesAt, PaintJob paint)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                for (int i = 0; i < foes.Count; i++)
                {
                    foes[i].React(false);
                    foes[i].Node.Visible = i < foesAt.Length;
                    foes[i].Node.Scale = Vector2.One * size * 6.25f;
                    foes[i].Node.Position = new Vector2(screen.X * (i < foesAt.Length ? foesAt[i] : 2f), ground);
                }
                stage.MoveChild(front, -1);
                await Wait(0.58);
                moves.PlayMegatonStrike(foes[0].Node.GlobalPosition + Vector2.Up * (1440f * size), foes[0].Node,
                    foes.Skip(1).Where(foe => foe.Node.Visible).Select(foe => (Node2D?)foe.Node).ToArray(), front);
                await Wait(MegatonStrike.Length + 0.46);
            }

            await Blow(0.126f, 0.195f, [0.663f], new PaintJob());
            await Blow(0.155f, 0.245f, [0.574f], new PaintJob());
            await Blow(0.105f, 0.158f, [0.52f, 0.706f, 0.886f], new PaintJob { Outer = 0.58f, Inner = 0.4f });
            return;
        }

        if (move == "sacrifice_cannon")
        {
            // 동료 희생포: a companion in front of the Axebot (another Axebot, in the same paint) and enemies
            // beyond it (more Axebots, darkened). One enemy close up, then three at fight size, then three
            // again repainted and at a third of the speed from the shot on, so the shell can be followed.
            List<AxebotRig> foes = [dummy];
            for (int i = 0; i < 2; i++)
            {
                if (AxebotRig.Create() is { } foe)
                {
                    stage.AddChild(foe.Node);
                    stage.MoveChild(foe.Node, 0);
                    foes.Add(foe);
                }
            }

            foreach (AxebotRig foe in foes)
            {
                foe.Node.Modulate = new Color(0.6f, 0.62f, 0.78f);
            }

            Node2D front = new();
            stage.AddChild(front);
            moves.SacrificeCannon.Beat += beat =>
            {
                // The card's damage lands as the shell goes up.
                if (beat != "boom")
                {
                    return;
                }

                foreach (AxebotRig foe in foes.Where(foe => foe.Node.Visible))
                {
                    GodotObject? state = foe.Node.Call("get_animation_state").AsGodotObject();
                    state?.Call("set_animation", "hurt", false, 0);
                    state?.Call("add_animation", "idle_loop", 0f, true, 0);
                }
            };

            async Task Shot(float size, float heroAt, float buddyAt, float[] foesAt, PaintJob paint, double slow)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                for (int i = 0; i < foes.Count; i++)
                {
                    foes[i].Node.Visible = i < foesAt.Length;
                    foes[i].Node.Scale = new Vector2(size * 0.85f, size * 0.85f);
                    foes[i].Node.Position = new Vector2(screen.X * (i < foesAt.Length ? foesAt[i] : 2f), ground - (i == 1 ? 30f : 0f));
                }

                // A new companion each time: the last one was fired.
                if (AxebotRig.Create() is not { } buddy)
                {
                    return;
                }

                buddy.SetPaint(paint);
                buddy.Node.Scale = new Vector2(-size * 0.7f, size * 0.7f);
                buddy.Node.Position = new Vector2(screen.X * buddyAt, ground + 10f);
                stage.AddChild(buddy.Node);
                stage.MoveChild(front, -1);
                await Wait(0.9);
                List<AxebotRig> struck = foes.Where(foe => foe.Node.Visible).ToList();
                moves.PlaySacrificeCannon(buddy.Node,
                    struck.Select(foe => foe.Node.GlobalPosition + new Vector2(0f, -1300f * size * 0.85f)).ToArray(),
                    struck.Select(foe => (Node2D?)foe.Node).ToArray(), front);
                if (slow < 1.0)
                {
                    await Wait(SacrificeCannon.FireTime - 0.12);
                    Engine.TimeScale = slow;
                    await Wait(0.9);
                    Engine.TimeScale = 1.0;
                    await Wait(SacrificeCannon.Length - SacrificeCannon.FireTime - 0.78 + 0.9);
                }
                else
                {
                    await Wait(SacrificeCannon.Length + 0.9);
                }

                buddy.Node.QueueFree();
            }

            await Shot(0.17f, 0.2f, 0.4f, [0.8f], new PaintJob(), 1.0);
            await Shot(0.13f, 0.18f, 0.32f, [0.6f, 0.74f, 0.88f], new PaintJob(), 1.0);
            await Shot(0.13f, 0.18f, 0.32f, [0.6f, 0.74f, 0.88f], new PaintJob { Outer = 0.58f, Inner = 0.4f }, 0.3);
            return;
        }

        if (move == "alloy_awakening")
        {
            await Take(0.122f, 0.50f, null, new PaintJob());
            if (WeaponGetShow.Dummy.Create() is { } target)
            {
                stage.AddChild(target.Node);
                stage.MoveChild(target.Node, 0);
                target.Node.Position = new Vector2(screen.X * 0.765f, ground);
                target.Node.Scale = Vector2.One * 0.77f;
                target.Node.Visible = true;
            }
            await Take(0.114f, 0.265f, null, new PaintJob { Outer = 0.58f, Inner = 0.4f });
            return;
        }

        if (move == "grand_eruption")
        {
            // Use the same training dummies as the other demonstrations.
            dummy.Node.Visible = false;
            List<WeaponGetShow.Dummy> foes = [];
            for (int i = 0; i < 3; i++)
            {
                if (WeaponGetShow.Dummy.Create() is not { } foe)
                    throw new InvalidOperationException("Missing training dummy rig");
                stage.AddChild(foe.Node);
                stage.MoveChild(foe.Node, 0);
                foes.Add(foe);
            }

            moves.GrandEruption.Beat += beat =>
            {
                shake = beat switch { "open" => 6f, "fire" => 5f, "hit" => 20f, "slam" => 6f, _ => shake };
                if (beat is "hit" or "slam")
                    foreach (var foe in foes.Where(foe => foe.Node.Visible)) foe.React(beat == "hit");
            };
            // The hard kick falls on contact, then settles before the stream contracts.
            GetTree().ProcessFrame += () =>
            {
                float age = moves.GrandEruption.Clock - GrandEruption.HitTime;
                if (age is >= 0f and < 0.38f)
                    shake = Mathf.Min(shake, 20f * Mathf.Exp(-age * 13f));
            };

            async Task Beam(float size, float heroAt, float[] foesAt, PaintJob paint, int times = 1)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                for (int i = 0; i < foes.Count; i++)
                {
                    bool there = i < foesAt.Length;
                    foes[i].Node.Visible = there;
                    // The one at the back is a little bigger, the way a fight's row of enemies is not all one size.
                    float foeSize = size * 2600f / WeaponGetShow.Dummy.Height * (i == 2 ? 1.1f : 1f);
                    foes[i].Node.Scale = new Vector2(foeSize, foeSize);
                    foes[i].Node.Position = new Vector2(screen.X * (there ? foesAt[i] : 2f), ground);
                }

                await Wait(0.7);
                Vector2[] aims = foes.Take(foesAt.Length)
                    .Select(foe => foe.Node.GlobalPosition + Vector2.Up * (WeaponGetShow.Dummy.Height * 0.5f * foe.Node.Scale.Y)).ToArray();
                Node2D[] bodies = foes.Take(foesAt.Length).Select(foe => foe.Node).ToArray();
                moves.PlayGrandEruption(aims, bodies);
                for (int i = 1; i < times; i++)
                {
                    await Wait(GrandEruption.GoneTime + 0.05 - (i > 1 ? GrandEruption.AgainFrom : 0.0));
                    moves.PlayGrandEruption(aims, bodies, again: true);
                }

                await Wait(GrandEruption.Length + 0.8);
            }

            await Beam(0.109f, 0.229f, [0.462f, 0.602f, 0.742f], new PaintJob());
            await Beam(0.118f, 0.245f, [0.52f, 0.72f], new PaintJob { Outer = 0.58f, Inner = 0.4f });
            await Beam(0.109f, 0.229f, [0.462f, 0.602f, 0.742f], new PaintJob(), 2);
            await Beam(0.164f, 0.34f, [], new PaintJob());
            return;
        }

        if (move is "synchro_kick" or "synchro_finish")
        {
            // A companion in front of the Axebot (another Axebot, in the same paint) and an enemy: at fight
            // size, repainted, and then the Axebot alone (no close-up).
            Node2D front = new();
            stage.AddChild(front);
            SynchroCutIn cutIn = moves.SynchroKick.CutIn;
            Texture2D? Painting(string name)
            {
                string file = Path.Combine(_repo, "SuperAxebot", "images", "moves", name);
                return File.Exists(file) ? ImageTexture.CreateFromImage(Image.LoadFromFile(file)) : null;
            }

            cutIn.SetPictures(Painting("synchro_faces.png"), Painting("synchro_kick.png"));
            AddChild(cutIn.Node);
            // In front of everything, as in the game: the fighters are raised above their own layer in the kick.
            cutIn.Node.ZIndex = 200;
            // What a finishing kick does to the screen goes behind the fighters, as the drill's does.
            AddChild(moves.SynchroKick.Backdrop.Node);
            MoveChild(moves.SynchroKick.Backdrop.Node, stage.GetIndex());

            if (AxebotRig.Create() is not { } buddy)
            {
                return;
            }

            stage.AddChild(buddy.Node);
            stage.MoveChild(front, -1);
            dummy.Node.Modulate = new Color(0.6f, 0.62f, 0.78f);

            async Task Kick(float size, float heroAt, float? buddyAt, float dummyAt, PaintJob paint, bool finish = false)
            {
                dummy.Node.Visible = true;
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                cutIn.SetPaint(paint.Outer, paint.Inner);
                buddy.Node.Visible = buddyAt != null;
                buddy.SetPaint(paint);
                buddy.Node.Scale = new Vector2(-size, size);
                buddy.Node.Position = new Vector2(screen.X * (buddyAt ?? -1f), ground + 10f);
                dummy.Node.Scale = new Vector2(size, size);
                dummy.Node.Position = new Vector2(screen.X * dummyAt, ground);
                await Wait(0.8);
                moves.PlaySynchroKick(dummy.Node.GlobalPosition + new Vector2(0f, -1300f * size), dummy.Node,
                    buddyAt == null ? null : buddy.Node, front, finish);
                await Wait(moves.SynchroKick.Length + 0.8);
            }

            if (move == "synchro_finish")
            {
                // The finishing blow: with the companion, in another paint, and alone.
                await Kick(0.15f, 0.16f, 0.3f, 0.62f, new PaintJob(), true);
                await Kick(0.15f, 0.16f, 0.3f, 0.62f, new PaintJob { Outer = 0.58f, Inner = 0.4f }, true);
                await Kick(0.15f, 0.2f, null, 0.62f, new PaintJob(), true);
                return;
            }

            await Kick(0.15f, 0.16f, 0.3f, 0.76f, new PaintJob());
            await Kick(0.15f, 0.16f, 0.3f, 0.76f, new PaintJob { Outer = 0.58f, Inner = 0.4f });
            await Kick(0.15f, 0.2f, null, 0.76f, new PaintJob());
            return;
        }

        if (move == "bench_black_hole")
        {
            // How much the black hole form costs to draw: not filmed (run without the film-writing mode),
            // the screen's refresh lock off, and the real time of a frame printed for each stretch.
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;
            dummy.Node.Visible = false;
            hero.Node.Scale = new Vector2(-0.15f, 0.15f);
            hero.Node.Position = new Vector2(screen.X * 0.36f, ground);
            async Task Measure(string what, double seconds, Action? every = null, double gap = 1.0)
            {
                ulong from = Time.GetTicksUsec();
                ulong frames = Engine.GetProcessFrames();
                long made = GC.GetTotalAllocatedBytes();
                int gen0 = GC.CollectionCount(0);
                for (double done = 0.0; done < seconds; done += gap)
                {
                    every?.Invoke();
                    await Wait(Math.Min(gap, seconds - done));
                }

                ulong drawn = Engine.GetProcessFrames() - frames;
                double each = (Time.GetTicksUsec() - from) / 1000.0 / Math.Max(drawn, 1UL);
                GD.Print($"BENCH {what}: {each:F3} ms a frame ({1000.0 / each:F0} a second), "
                    + $"{(GC.GetTotalAllocatedBytes() - made) / 1024.0 / Math.Max(drawn, 1UL):F1} KB made a frame, {GC.CollectionCount(0) - gen0} collections, "
                    + $"draw calls {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):F0}, primitives {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame):F0}");
            }

            await Wait(1.0);
            // What a companion costs to bring in, on this mod's side: another Axebot, painted, with a head.
            for (int time = 0; time < 3; time++)
            {
                ulong before = Time.GetTicksUsec();
                AxebotRig? buddy = AxebotRig.Create();
                ulong made = Time.GetTicksUsec();
                buddy?.SetPaint(new PaintJob { Outer = 0.58f, Inner = 0.4f });
                buddy?.PrepareHead();
                ulong painted = Time.GetTicksUsec();
                if (buddy != null)
                {
                    stage.AddChild(buddy.Node);
                    buddy.Node.Scale = new Vector2(0.15f, 0.15f);
                    buddy.Node.Position = new Vector2(screen.X * (0.6f + 0.12f * time), ground);
                }

                ulong frames = Engine.GetProcessFrames();
                ulong shown = Time.GetTicksUsec();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GD.Print($"BENCH companion {time + 1}: made {(made - before) / 1000.0:F2} ms, painted {(painted - made) / 1000.0:F2} ms, "
                    + $"its first two frames {(Time.GetTicksUsec() - shown) / 1000.0:F2} ms ({Engine.GetProcessFrames() - frames} frames)");
                await Wait(0.5);
                buddy?.Node.QueueFree();
            }

            await Wait(0.5);
            await Measure("the Axebot alone", 3.0);
            // 동료 희생포, three enemies: one companion made beforehand and fired over and over.
            if (AxebotRig.Create() is { } shell)
            {
                stage.AddChild(shell.Node);
                shell.Node.Scale = new Vector2(-0.105f, 0.105f);
                shell.Node.Position = new Vector2(screen.X * 0.5f, ground);
                Vector2[] line = [new Vector2(screen.X * 0.66f, ground - 200f), new Vector2(screen.X * 0.78f, ground - 200f), new Vector2(screen.X * 0.9f, ground - 200f)];
                await Wait(0.5);
                await Measure("the Axebot, a companion standing by", 2.0);
                await Measure("the Axebot and the sacrifice shot", (SacrificeCannon.Length + 0.1) * 3.0, () =>
                {
                    shell.Node.Visible = true;
                    moves.PlaySacrificeCannon(shell.Node, line, [null, null, null]);
                }, SacrificeCannon.Length + 0.1);
                await Wait(0.3);
                // 메가톤 타격, on one of the same three places (the companion still standing by).
                await Measure("the Axebot and the megaton blow", (MegatonStrike.Length + 0.1) * 3.0, () => moves.PlayMegatonStrike(line[1]),
                    MegatonStrike.Length + 0.1);
                await Wait(0.3);
                // 황금 망치 타격, on all three.
                await Measure("the Axebot and the golden hammer", (GoldenHammerBlow.Length + 0.1) * 3.0, () => moves.PlayGoldenHammerStrike(line),
                    GoldenHammerBlow.Length + 0.1);
                shell.Node.QueueFree();
                await Wait(0.3);
            }

            moves.BlackHoleLook.Enter(change: false);
            await Wait(BlackHoleLook.Length - BlackHoleLook.RiseTime + 1.1);
            await Measure("the form at rest", 4.0);
            await Measure("the form and the reflection's burst", 4.2, moves.PlaySupernovaReflect, BlackHoleLook.ReflectLength);
            await Measure("the form and its light", 3.6, moves.PlaySupernovaGuard, BlackHoleLook.GuardLength + 0.05);
            Vector2[] struck = [new Vector2(screen.X * 0.6f, ground - 200f), new Vector2(screen.X * 0.74f, ground - 200f), new Vector2(screen.X * 0.88f, ground - 200f)];
            await Measure("the form and three holes", 4.5, () => moves.PlayBlackHoleStrike(struck, [null, null, null]), 0.75);
            await Wait(1.2);
            await Measure("the form and the gamma ray", 5.4, () => moves.PlayGammaRay(struck, [null, null, null]), 2.7);
            await Wait(1.5);
            moves.BlackHoleLook.Leave();
            await Wait(1.2);
            await Measure("the Axebot alone again", 2.0);
            return;
        }

        if (move == "supernova_reflect")
        {
            // The burst that throws back what 초신성 수비 blocked: close up, at fight size, and close up again
            // at a third of the speed.
            dummy.Node.Visible = false;
            async Task Burst(float size, float heroAt, double slow)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                moves.BlackHoleLook.Enter(change: false);
                await Wait(BlackHoleLook.Length - BlackHoleLook.RiseTime + 1.1);
                for (int time = 0; time < 2; time++)
                {
                    Engine.TimeScale = slow;
                    moves.PlaySupernovaReflect();
                    await Wait(BlackHoleLook.ReflectLength + 0.1);
                    Engine.TimeScale = 1.0;
                    await Wait(0.7);
                }

                moves.BlackHoleLook.Leave();
                await Wait(0.9);
            }

            await Burst(0.19f, 0.42f, 1.0);
            await Burst(0.15f, 0.36f, 1.0);
            await Burst(0.19f, 0.42f, 0.34);
            return;
        }

        if (move == "supernova_defend")
        {
            // 초신성 수비: the form is on already. Close up, at fight size, and close up again at half speed
            // so the light can be followed.
            dummy.Node.Visible = false;
            async Task Shine(float size, float heroAt, double slow)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                moves.BlackHoleLook.Enter(change: false);
                await Wait(BlackHoleLook.Length - BlackHoleLook.RiseTime + 1.1);
                for (int time = 0; time < 2; time++)
                {
                    Engine.TimeScale = slow;
                    moves.PlaySupernovaGuard();
                    await Wait(BlackHoleLook.GuardLength + 0.1);
                    Engine.TimeScale = 1.0;
                    await Wait(0.8);
                }

                moves.BlackHoleLook.Leave();
                await Wait(0.9);
            }

            await Shine(0.19f, 0.42f, 1.0);
            await Shine(0.15f, 0.36f, 1.0);
            await Shine(0.19f, 0.42f, 0.5);
            return;
        }

        if (move == "gamma_ray")
        {
            // 감마선 대분화: the form is on already. One enemy close up, then three at fight size, fired twice
            // as the card does when it is doubled: the second firing comes while the first beam is still out.
            List<AxebotRig> foes = [dummy];
            for (int i = 0; i < 2; i++)
            {
                if (AxebotRig.Create() is { } foe)
                {
                    stage.AddChild(foe.Node);
                    stage.MoveChild(foe.Node, 0);
                    foes.Add(foe);
                }
            }

            foreach (AxebotRig foe in foes)
            {
                foe.Node.Modulate = new Color(0.6f, 0.62f, 0.78f);
            }

            moves.BlackHoleLook.Beat += beat =>
            {
                if (beat != "gamma_fire")
                {
                    return;
                }

                foreach (AxebotRig foe in foes.Where(foe => foe.Node.Visible))
                {
                    GodotObject? state = foe.Node.Call("get_animation_state").AsGodotObject();
                    state?.Call("set_animation", "hurt", false, 0);
                    state?.Call("add_animation", "idle_loop", 0f, true, 0);
                }
            };

            async Task Fire(float size, float heroAt, float[] foesAt, int times)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                for (int i = 0; i < foes.Count; i++)
                {
                    foes[i].Node.Visible = i < foesAt.Length;
                    foes[i].Node.Scale = new Vector2(size * 0.85f, size * 0.85f);
                    foes[i].Node.Position = new Vector2(screen.X * (i < foesAt.Length ? foesAt[i] : 2f), ground - (i == 1 ? 30f : 0f));
                }

                moves.BlackHoleLook.Enter(change: false);
                await Wait(BlackHoleLook.Length - BlackHoleLook.RiseTime + 1.1);
                for (int time = 0; time < times; time++)
                {
                    List<AxebotRig> struck = foes.Where(foe => foe.Node.Visible).ToList();
                    moves.PlayGammaRay(struck.Select(foe => foe.Node.GlobalPosition + new Vector2(0f, -1300f * size * 0.85f)).ToArray(),
                        struck.Select(foe => (Node2D?)foe.Node).ToArray());
                    // The card's blows land, and then it fires again.
                    await Wait(time == times - 1 ? 3.2 : GammaRay.HitTime + 0.55);
                }

                moves.BlackHoleLook.Leave();
                await Wait(0.9);
            }

            await Fire(0.17f, 0.33f, [0.84f], 1);
            await Fire(0.13f, 0.25f, [0.6f, 0.74f, 0.88f], 2);
            return;
        }

        if (move == "black_hole_strike")
        {
            // 블랙홀 타격: the form is on already (the card only exists while it is). One enemy close up, then
            // three at fight size, struck twice a third of a second apart, as two cards in a row would.
            List<AxebotRig> foes = [dummy];
            for (int i = 0; i < 2; i++)
            {
                if (AxebotRig.Create() is { } foe)
                {
                    stage.AddChild(foe.Node);
                    stage.MoveChild(foe.Node, 0);
                    foes.Add(foe);
                }
            }

            foreach (AxebotRig foe in foes)
            {
                foe.Node.Modulate = new Color(0.6f, 0.62f, 0.78f);
            }

            moves.BlackHoleLook.Beat += beat =>
            {
                // The card's damage lands as the holes pop out.
                if (beat != "hole")
                {
                    return;
                }

                foreach (AxebotRig foe in foes.Where(foe => foe.Node.Visible))
                {
                    GodotObject? state = foe.Node.Call("get_animation_state").AsGodotObject();
                    state?.Call("set_animation", "hurt", false, 0);
                    state?.Call("add_animation", "idle_loop", 0f, true, 0);
                }
            };

            async Task Squeeze(float size, float heroAt, float[] foesAt, int times)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                for (int i = 0; i < foes.Count; i++)
                {
                    foes[i].Node.Visible = i < foesAt.Length;
                    foes[i].Node.Scale = new Vector2(size * 0.85f, size * 0.85f);
                    foes[i].Node.Position = new Vector2(screen.X * (i < foesAt.Length ? foesAt[i] : 2f), ground - (i == 1 ? 30f : 0f));
                }

                moves.BlackHoleLook.Enter(change: false);
                await Wait(BlackHoleLook.Length - BlackHoleLook.RiseTime + 1.1);
                for (int time = 0; time < times; time++)
                {
                    List<AxebotRig> struck = foes.Where(foe => foe.Node.Visible).ToList();
                    moves.PlayBlackHoleStrike(struck.Select(foe => foe.Node.GlobalPosition + new Vector2(0f, -1300f * size * 0.85f)).ToArray(),
                        struck.Select(foe => (Node2D?)foe.Node).ToArray());
                    // Two cards one straight after the other: the second does not wait for the first.
                    await Wait(time == times - 1 ? BlackHoleLook.StrikeLength + 0.9 : 0.3);
                }

                moves.BlackHoleLook.Leave();
                await Wait(0.9);
            }

            await Squeeze(0.17f, 0.37f, [0.84f], 1);
            await Squeeze(0.13f, 0.27f, [0.6f, 0.74f, 0.88f], 2);
            return;
        }

        if (move == "buddy_barrage")
        {
            // A companion in front of the Axebot (another Axebot, in the same paint) and three enemies to
            // catch the pieces, darkened so they are not taken for it. Close, at fight size, and repainted
            // with more blows than the companion has parts.
            List<AxebotRig> foes = [dummy];
            for (int i = 0; i < 2; i++)
            {
                if (AxebotRig.Create() is { } foe)
                {
                    stage.AddChild(foe.Node);
                    stage.MoveChild(foe.Node, 0);
                    foes.Add(foe);
                }
            }

            foreach (AxebotRig foe in foes)
            {
                foe.Node.Modulate = new Color(0.6f, 0.62f, 0.78f);
            }

            Node2D front = new();
            stage.AddChild(front);
            moves.BuddyBarrage.Struck += (_, enemy, _) =>
            {
                GodotObject? state = foes[enemy].Node.Call("get_animation_state").AsGodotObject();
                state?.Call("set_animation", "hurt", false, 0);
                state?.Call("add_animation", "idle_loop", 0f, true, 0);
            };

            async Task Brawl(float size, float heroAt, float buddyAt, float[] foesAt, PaintJob paint, int blows, bool arriving = false)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                for (int i = 0; i < foes.Count; i++)
                {
                    foes[i].Node.Scale = new Vector2(size * 0.85f, size * 0.85f);
                    foes[i].Node.Position = new Vector2(screen.X * foesAt[i], ground - (i == 1 ? 30f : 0f));
                }

                // A new companion each time: the last one is in pieces.
                if (AxebotRig.Create() is not { } buddy)
                {
                    return;
                }

                buddy.SetPaint(paint);
                Dress(buddy, arms: false);
                buddy.Node.Scale = new Vector2(-size, size);
                buddy.Node.Position = new Vector2(screen.X * buddyAt, ground + 10f);
                stage.AddChild(buddy.Node);
                await Wait(0.9);
                if (arriving)
                {
                    // The card played while the companion is still dropping in: as the game's side of it
                    // does (AxebotMoveCmd.Settle), it is hurried down first, and taken apart on the ground.
                    GodotObject? state = buddy.Node.Call("get_animation_state").AsGodotObject();
                    state?.Call("set_animation", "respawn", false, 0);
                    state?.Call("add_animation", "idle_loop", 0f, true, 0);
                    await Wait(0.5);
                    if (SpineParts.Hurry(buddy.Node, 0.16f) is { } settled)
                    {
                        await Wait(0.18);
                        settled();
                    }
                }

                Vector2[] targets = foes.Select(foe => foe.Node.GlobalPosition + new Vector2(0f, -1300f * size)).ToArray();
                int[]? plan = blows == BuddyBarrage.DefaultBlows ? null : Enumerable.Range(0, blows).Select(i => i % foes.Count).ToArray();
                moves.PlayBuddyBarrage(buddy.Node, targets, foes.Select(foe => (Node2D?)foe.Node).ToArray(), plan, front);
                if (wornCard != null)
                {
                    // The blows are too quick to see it in the film: said in so many words.
                    GD.Print($"buddy_barrage: {front.GetChildren().Count(child => child is Node2D piece && HeadMount.WornOn(piece))} piece(s) wear the head card");
                }
                await Wait(BuddyBarrage.LengthFor(blows) + 0.9);
                buddy.Node.QueueFree();
            }

            await Brawl(0.16f, 0.12f, 0.33f, [0.64f, 0.8f, 0.95f], new PaintJob(), BuddyBarrage.DefaultBlows);
            await Brawl(0.13f, 0.16f, 0.33f, [0.6f, 0.74f, 0.88f], new PaintJob(), BuddyBarrage.DefaultBlows, arriving: true);
            await Brawl(0.13f, 0.16f, 0.33f, [0.6f, 0.74f, 0.88f], new PaintJob { Outer = 0.58f, Inner = 0.4f }, 14);
            return;
        }

        if (move == "drill_break")
        {
            dummy.Node.Visible = false;
            if (WeaponGetShow.Dummy.Create() is not { } foe) return;
            stage.AddChild(foe.Node);
            stage.MoveChild(foe.Node, 0);
            moves.DrillBreak.Beat += beat =>
            {
                shake = beat switch
                {
                    "spikes" => 5f, "raise" => 4f, "swell" => 5f, "level" => 7f, "dash" => 6f,
                    "contact" => 7f, "grind" => 3f, "pierce" => 14f, "arrive" => 5f,
                    "blast" => 20f, "land" => 4f, _ => shake
                };
                if (beat == "blast") foe.React(true);
                if (beat == "land") foe.React(false);
            };

            async Task Drill(float size, float heroAt, float aimAt, PaintJob paint)
            {
                hero.Node.Scale = new Vector2(-size, size);
                hero.Node.Position = new Vector2(screen.X * heroAt, ground);
                hero.SetPaint(paint);
                moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
                foe.Node.Visible = true;
                foe.Node.Scale = Vector2.One * size * 6.8f;
                foe.Node.Position = new Vector2(screen.X * aimAt, ground);
                await Wait(0.56);
                moves.PlayDrillBreak(foe.Node.GlobalPosition + Vector2.Up * 1440f * size, foe.Node);
                await Wait(DrillBreak.Length + 0.60);
            }

            await Drill(0.114f, 0.195f, 0.675f, new PaintJob());
            await Drill(0.143f, 0.236f, 0.604f, new PaintJob());
            await Drill(0.108f, 0.167f, 0.737f, new PaintJob { Outer = 0.58f, Inner = 0.4f });
            return;
        }

        if (move == "truck_rush")
        {
            await Take(0.17f, 0.2f, 0.74f, new PaintJob());
            await Take(0.13f, 0.2f, 0.78f, new PaintJob());
            await Take(0.13f, 0.2f, 0.78f, new PaintJob { Outer = 0.58f, Inner = 0.4f });
            return;
        }

        if (move == "black_hole")
        {
            // It is wide: stood well in from the edge. Close up, then as in a fight.
            ground = screen.Y * 0.78f;
            await Take(0.13f, 0.50f, null, new PaintJob());
            ground = screen.Y * 0.81f;
            if (WeaponGetShow.Dummy.Create() is not { } target) return;
            stage.AddChild(target.Node);
            stage.MoveChild(target.Node, 0);
            target.Node.Position = new Vector2(screen.X * 0.776f, ground);
            target.Node.Scale = Vector2.One * 0.75f;
            target.Node.Visible = true;
            await Take(0.108f, 0.287f, null, new PaintJob());
            return;
        }

        if (move == "rocket_punch")
        {
            // This one is about the enemy: close up with it, then at fight size, then repainted.
            await Take(0.2f, 0.2f, 0.72f, new PaintJob());
            await Take(0.15f, 0.22f, 0.76f, new PaintJob());
            await Take(0.15f, 0.22f, 0.76f, new PaintJob { Outer = 0.58f, Inner = 0.4f });
            return;
        }

        await Take(0.215f, 0.26f, null, new PaintJob());
        await Take(0.15f, 0.22f, 0.76f, new PaintJob());
        await Take(0.15f, 0.22f, 0.76f, new PaintJob { Outer = 0.58f, Inner = 0.4f });
    }

    /// <summary>The heads the mod ships, read straight from its picture folder (the game side reads the same
    /// pictures from the mod's pack).</summary>
    /// <summary>"-- --select": the Axebot's character-select background as the game shows it, under a stand-in
    /// for the screen's own panel and buttons, for the engine's film-writing mode. The joke plays once as it
    /// does on picking the Axebot, then once more as it does while the player waits. "--select=bare" leaves
    /// the stand-ins out.</summary>
    private async Task FilmSelect(bool bare)
    {
        GetWindow().ContentScaleSize = ScreenSize;
        GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
        AddEarlierScreenCopy();
        ColorRect black = new() { Color = Colors.Black };
        black.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(black);
        // The game's "AnimatedBg" box: wider and taller than the screen, and a little enlarged.
        Control box = new() { Position = new Vector2(-388f, -80f), Size = new Vector2(2560f, 1200f), PivotOffset = new Vector2(1280f, 600f), Scale = Vector2.One * 1.1f };
        AddChild(box);

        string pictures = Path.Combine(_repo, "SuperAxebot", "images", "select");
        string sounds = Path.Combine(_repo, "SuperAxebot", "audio", "select");
        Texture2D Picture(string name) => ImageTexture.CreateFromImage(Image.LoadFromFile(Path.Combine(pictures, name + ".png")));
        AudioStream? Sound(string name) =>
            File.Exists(Path.Combine(sounds, name + ".wav")) ? AudioStreamWav.LoadFromFile(Path.Combine(sounds, name + ".wav")) : null;
        Dictionary<string, Texture2D> pieces = [];
        Texture2D Piece(string name) => pieces.TryGetValue(name, out Texture2D? piece) ? piece : pieces[name] = Picture("axebot/" + name);
        SelectShow show = new(
            new SelectPictures(Piece, Picture("background")),
            new SelectSounds(Sound("pick")))
        {
            Pause = (3.2f, 3.2f)
        };

        if (!bare)
        {
            // Where the screen's own things lie over the picture.
            SystemFont font = new() { FontNames = ["Malgun Gothic"], FontWeight = 700 };
            Label Line(string text, int size, Color colour, Vector2 at)
            {
                Label label = new() { Text = text, Position = at };
                label.AddThemeFontOverride("font", font);
                label.AddThemeFontSizeOverride("font_size", size);
                label.AddThemeColorOverride("font_color", colour);
                label.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.06f, 0.05f));
                label.AddThemeConstantOverride("outline_size", size / 4);
                return label;
            }

            Control panel = new();
            panel.AddChild(Line("잘라봇", 76, new Color("f0a030"), new Vector2(296f, 345f)));
            panel.AddChild(Line("♥ 70/70      ● 99", 34, new Color(0.95f, 0.9f, 0.82f), new Vector2(300f, 460f)));
            panel.AddChild(Line("용광로를 품은 양산형 로봇.\n부서지면 재고가 대신 나섭니다.", 30, new Color(0.95f, 0.9f, 0.82f), new Vector2(300f, 525f)));
            panel.AddChild(Line("초고열 용광로", 30, new Color("efc851"), new Vector2(380f, 660f)));
            panel.AddChild(Line("(유물 설명 자리)", 26, new Color(0.95f, 0.9f, 0.82f), new Vector2(380f, 705f)));
            for (int i = 0; i < 5; i++)
            {
                panel.AddChild(new ColorRect
                {
                    Color = i == 4 ? new Color("f0a030") : new Color(0.32f, 0.27f, 0.25f),
                    Position = new Vector2(724f + i * 96f, 866f), Size = new Vector2(84f, 124f)
                });
            }

            AddChild(panel);
        }

        // Let the film's first frames show the room, then pick.
        await Wait(0.3);
        box.AddChild(show.Root);
        await Wait(13.5);
    }

    /// <summary>"-- --shop" (or "--shop=close", the same seen from near): the Axebot at the merchant's, looking
    /// the wares over and scratching its head, one whole go of it, for the engine's film-writing mode. It
    /// stands where the game's merchant room stands a character; with "--game-files=&lt;folder&gt;" naming a
    /// copy of the game's own files the room's painting is behind it (cut from the sheet of the room's rig;
    /// nothing in it moves here).</summary>
    private async Task FilmShop(bool close)
    {
        GetWindow().ContentScaleSize = ScreenSize;
        GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
        AddEarlierScreenCopy();
        ColorRect dark = new() { Color = new Color(0.12f, 0.06f, 0.08f) };
        dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dark);

        // Where the game's scene has a character: 396 left of the screen's middle, 226 below it.
        Vector2 spot = new(564f, 766f);
        Node2D room = new();
        if (close)
        {
            // The figure well over twice as large, in the middle of the picture.
            room.Scale = Vector2.One * 2.3f;
            room.Position = new Vector2(960f, 1000f) - (spot + new Vector2(40f, 0f)) * 2.3f;
        }

        AddChild(room);
        string game = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--game-files="))?["--game-files=".Length..] ?? "";
        string sheet = Path.Combine(game, "animations", "backgrounds", "merchant_room", "bottom", "shop_merchant_bottom.png");
        if (game != "" && File.Exists(sheet))
        {
            // The painting is the piece "bg" of the sheet; the room's box starts 10 left of the screen and 20
            // down, and shows the rig at half size (and all of it a hundredth larger).
            Image painting = Image.LoadFromFile(sheet).GetRegion(new Rect2I(3, 2122, 5120, 2400));
            room.AddChild(new Sprite2D
            {
                Texture = ImageTexture.CreateFromImage(painting), Centered = false, Position = new Vector2(-10f, 20f), Scale = Vector2.One * 0.505f
            });
        }

        if (AxebotRig.Create() is not { } rig)
        {
            GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
            return;
        }

        BrowsingAxebot browsing = new(rig, BrowsingAxebot.StandSize);
        browsing.Root.Position = spot;
        room.AddChild(browsing.Root);
        browsing.Seek(0f);
        await Wait(16.5);
    }

    /// <summary>"-- --shopkeeper": the Axebot that keeps shop, in the merchant's robe, where the game's room
    /// has its merchant, with the Axebot that came to buy before it: stills to art/render/shop/keeper (the
    /// whole room and the merchant from near; sat still, rattling, and with the outline the pointer gives it).
    /// The merchant's rig is the copy in animations/backgrounds/merchant_room/top.</summary>
    private async Task StillKeeper()
    {
        string folder = Path.Combine(_repo, "art", "render", "shop", "keeper");
        Directory.CreateDirectory(folder);
        SubViewport viewport = new() { Size = ScreenSize, TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(viewport);
        viewport.AddChild(new ColorRect { Color = new Color(0.12f, 0.06f, 0.08f), Size = ScreenSize });
        Node2D room = new();
        viewport.AddChild(room);
        string game = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--game-files="))?["--game-files=".Length..] ?? "";
        string sheet = Path.Combine(game, "animations", "backgrounds", "merchant_room", "bottom", "shop_merchant_bottom.png");
        if (game != "" && File.Exists(sheet))
        {
            Image painting = Image.LoadFromFile(sheet).GetRegion(new Rect2I(3, 2122, 5120, 2400));
            room.AddChild(new Sprite2D
            {
                Texture = ImageTexture.CreateFromImage(painting), Centered = false, Position = new Vector2(-10f, 20f), Scale = Vector2.One * 0.505f
            });
        }

        const string rigPath = "res://animations/backgrounds/merchant_room/top/shop_merchant_top";
        GodotObject atlas = ClassDB.Instantiate("SpineAtlasResource").AsGodotObject()!;
        GodotObject file = ClassDB.Instantiate("SpineSkeletonFileResource").AsGodotObject()!;
        GodotObject data = ClassDB.Instantiate("SpineSkeletonDataResource").AsGodotObject()!;
        atlas.Call("load_from_atlas_file", rigPath + ".atlas");
        file.Call("load_from_file", rigPath + ".skel");
        data.Set("atlas_res", atlas);
        data.Set("skeleton_file_res", file);
        Node2D merchant = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject()!;
        merchant.Call("set_skeleton_data_res", data);
        // The game's button is 246 right of the screen's middle and 72 above it; the merchant is in it here.
        Node2D button = new() { Position = new Vector2(960f + 246f, 540f - 72f) };
        room.AddChild(button);
        merchant.Position = new Vector2(-1122.7f, -396.68f);
        merchant.Scale = Vector2.One * 0.470095f;
        button.AddChild(merchant);
        merchant.Call("get_animation_state").AsGodotObject()!.Call("set_animation", "idle_loop", true, 0);

        bool bare = OS.GetCmdlineUserArgs().Contains("--bare");
        RobedAxebot? robed = null;
        if (!bare)
        {
            if (AxebotRig.Create() is not { } behind || AxebotRig.Create() is not { } front)
            {
                GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
                return;
            }

            // The pictures cut from the merchant's hood (art/tools/make_keeper_hood.py), as the mod ships them.
            Texture2D? Cut(string name)
            {
                string path = Path.Combine(_repo, "SuperAxebot", "images", "shop", name + ".png");
                return File.Exists(path) ? ImageTexture.CreateFromImage(Image.LoadFromFile(path)) : null;
            }

            robed = new RobedAxebot(merchant, behind, front, Cut("keeper_hood_back"), Cut("keeper_hood_front"), Cut("keeper_mask"),
                Cut("keeper_hood_outline"));
        }

        if (AxebotRig.Create() is { } rig)
        {
            BrowsingAxebot browsing = new(rig, BrowsingAxebot.StandSize) { Root = { Position = new Vector2(564f, 766f) } };
            room.AddChild(browsing.Root);
            browsing.Seek(0f);
        }

        async Task Shot(string name)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            Image image = viewport.GetTexture().GetImage();
            image.SavePng(Path.Combine(folder, name + ".png"));
            Image near = image.GetRegion(new Rect2I(1040, 330, 640, 560));
            near.Resize(1280, 1120, Image.Interpolation.Lanczos);
            near.SavePng(Path.Combine(folder, name + "_near.png"));
        }

        await Wait(1.0);
        await Shot(bare ? "bare" : "sat");
        if (robed == null)
        {
            return;
        }

        robed.Rattle();
        await Wait(0.08);
        await Shot("rattle");
        GodotObject skeleton = merchant.Call("get_skeleton").AsGodotObject()!;
        skeleton.Call("set_skin_by_name", "outline");
        skeleton.Call("set_slots_to_setup_pose");
        await Wait(0.8);
        await Shot("outline");

        // Use the same hand and scale as the inventory scene, with the real rug behind it.
        const string handPath = "res://animations/backgrounds/merchant_room/hand/merchanthand";
        if (!Godot.FileAccess.FileExists(handPath + ".skel")) return;
        room.Visible = false;
        string rug = Path.Combine(game, "images", "rooms", "merchant_room", "shop_rug.png");
        if (File.Exists(rug))
            viewport.AddChild(new TextureRect { Texture = ImageTexture.CreateFromImage(Image.LoadFromFile(rug)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = ScreenSize });
        var handAtlas = ClassDB.Instantiate("SpineAtlasResource").AsGodotObject()!;
        var handFile = ClassDB.Instantiate("SpineSkeletonFileResource").AsGodotObject()!;
        var handData = ClassDB.Instantiate("SpineSkeletonDataResource").AsGodotObject()!;
        handAtlas.Call("load_from_atlas_file", handPath + ".atlas");
        handFile.Call("load_from_file", handPath + ".skel");
        handData.Set("atlas_res", handAtlas);
        handData.Set("skeleton_file_res", handFile);
        for (int i = 0; i < 3; i++)
        {
            var hand = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject()!;
            hand.Call("set_skeleton_data_res", handData);
            hand.Scale = Vector2.One * 0.4f;
            hand.Position = new Vector2(385 + i * 570, i == 1 ? 390 : 780);
            viewport.AddChild(hand);
            hand.Call("get_animation_state").AsGodotObject()!.Call("set_animation", "default", true, 0);
            var hinge = hand.Call("get_skeleton").AsGodotObject()!.Call("find_bone", "rotate_me").AsGodotObject()!;
            float turn = (i - 1) * 74f;
            hand.Connect("before_world_transforms_change", Callable.From((GodotObject _) => hinge.Call("set_rotation", turn)));
            KeeperSleeve.Point(hand);
        }
        await Wait(0.45);
        await Shot("point");
    }

    /// <summary>"-- --shopprobe": where the Axebot's bones are, and which way each turns: one still per
    /// test to art/render/shop/probe, with the bones marked, and their places printed (the sprite's own
    /// space, y down). What a pose made from code has to be worked out from.</summary>
    private async Task ProbeShop()
    {
        const int size = 1024;
        string folder = Path.Combine(_repo, "art", "render", "shop", "probe");
        Directory.CreateDirectory(folder);
        SubViewport viewport = new()
        {
            Size = new Vector2I(size, size), TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        viewport.AddChild(new ColorRect { Color = new Color(0.25f, 0.25f, 0.28f), Size = new Vector2(size, size) });
        // Moving: a rig whose idle loop is stopped is not posed again, and a turned bone would not show.
        if (AxebotRig.Create() is not { } rig)
        {
            GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
            return;
        }

        rig.Node.Scale = new Vector2(-0.3f, 0.3f);
        rig.Node.Position = new Vector2(size * 0.5f, size * 0.95f);
        viewport.AddChild(rig.Node);
        BonePuppet puppet = new(rig.Node.Call("get_skeleton").AsGodotObject()!);
        string[] names = ["cog", "body", "head", "arm_upper_l", "arm_lower_l", "hammer_extension", "arm_upper_r", "arm_lower_r", "axe", "leg_ik_r", "leg_l_ik"];
        int[] bones = names.Select(puppet.Bone).ToArray();
        Color[] colours = names.Select((_, i) => Color.FromHsv(i / (float)names.Length, 0.9f, 1f)).ToArray();
        (string Bone, float Turn)[] tests =
        [
            ("", 0f), ("body", 15f), ("head", 15f), ("arm_upper_l", 30f), ("arm_lower_l", 30f), ("arm_upper_r", 30f), ("arm_lower_r", 30f)
        ];
        int test = 0;
        rig.Node.Connect("before_world_transforms_change", Callable.From((GodotObject _) =>
        {
            puppet.Clear();
            if (tests[test].Bone != "")
            {
                puppet.Set(puppet.Bone(tests[test].Bone), BonePuppet.Channel.Rotation, tests[test].Turn);
            }

            puppet.Push();
        }));
        Node2D marks = new();
        viewport.AddChild(marks);
        marks.Draw += () =>
        {
            for (int i = 0; i < bones.Length; i++)
            {
                Vector2 at = rig.Node.Transform * puppet.Where(bones[i]);
                marks.DrawCircle(at, 7f, Colors.Black);
                marks.DrawCircle(at, 5f, colours[i]);
                marks.DrawString(ThemeDB.FallbackFont, at + new Vector2(8f, -6f), names[i], HorizontalAlignment.Left, -1f, 15, colours[i]);
            }
        };
        for (test = 0; test < tests.Length; test++)
        {
            for (int frame = 0; frame < 8; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            GD.Print($"PROBE {tests[test].Bone}+{tests[test].Turn}: " + string.Join("  ", names.Select((name, i) => $"{name}=({puppet.Where(bones[i]).X:0},{puppet.Where(bones[i]).Y:0})")));
            marks.QueueRedraw();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            viewport.GetTexture().GetImage().SavePng(Path.Combine(folder, $"{test}_{tests[test].Bone}.png"));
        }
    }

    /// <summary>"-- --rest=overgrowth" (or hive, glory): the Axebot sat at a rest site, in both the left seat
    /// and the right one, for the engine's film-writing mode. The room is laid out as the game's first rest
    /// site is; with "--game-files=&lt;folder&gt;" naming a copy of the game's own files its pictures are
    /// shown too. The act only changes the colour of the fire's light. Near the end the fire goes out.</summary>
    private async Task FilmRest(string act)
    {
        GetWindow().ContentScaleSize = ScreenSize;
        GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
        AddEarlierScreenCopy();
        ColorRect black = new() { Color = new Color(0.02f, 0.03f, 0.03f) };
        black.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(black);

        // The game's "BgContainer", and its pictures where the game's scene puts them.
        Node2D room = new() { Position = new Vector2(26f, 74f) };
        AddChild(room);
        string game = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--game-files="))?["--game-files=".Length..] ?? "";
        string folder = Path.Combine(game, "images", "rooms", "rest_sites", "overgrowth");
        bool pictures = game != "" && Directory.Exists(folder);
        void Put(string name, Rect2 box, Color fallback)
        {
            string file = Path.Combine(folder, name + ".png");
            if (pictures && File.Exists(file))
            {
                Texture2D picture = ImageTexture.CreateFromImage(Image.LoadFromFile(file));
                room.AddChild(new Sprite2D { Texture = picture, Centered = false, Position = box.Position, Scale = box.Size / picture.GetSize() });
            }
            else
            {
                room.AddChild(new ColorRect { Color = fallback, Position = box.Position, Size = box.Size });
            }
        }

        Put("overgrowth_rest_site_bg", new Rect2(-444f, -139f, 2764.8f, 1296f), new Color(0.1f, 0.13f, 0.06f));
        Put("overgrowth_rest_site_l_log", new Rect2(519f, 550f, 310.5f, 201.15f), new Color(0.2f, 0.14f, 0.1f));
        Put("overgrowth_rest_site_r_log", new Rect2(1045f, 554f, 302.85f, 192.6f), new Color(0.2f, 0.14f, 0.1f));
        Put("overgrowth_rest_site_fire", new Rect2(844f, 670f, 188.55f, 124.65f), new Color(0.16f, 0.1f, 0.08f));

        // "probe" is no rest site of the game's: a fire of a colour nothing on the Axebot has, and a dark
        // that is nearly black, to see which side the light falls on without mistaking its gold trim for it.
        bool probe = act == "probe";
        Color light = probe ? new Color(1f, 0f, 1f) : SittingAxebot.FlameOf(act) ?? new Color(1f, 0.6f, 0.2f);
        RestFire fireLook(Node2D flame) => new(
            flame, new Vector2(820f, 100f), probe ? light : SittingAxebot.LightOf(light), probe ? new Color(0.25f, 0.25f, 0.25f) : SittingAxebot.Night);

        // The flame: a blob that flickers as the game's light does.
        Shader flicker = new()
        {
            Code = """
                shader_type canvas_item;
                render_mode blend_add;
                uniform sampler2D ramp : repeat_enable;
                void fragment() {
                    COLOR = texture(TEXTURE, UV) * COLOR * texture(ramp, vec2(TIME * 0.5, 0.5)).r;
                }
                """
        };
        ShaderMaterial flameLook = new() { Shader = flicker };
        flameLook.SetShaderParameter("ramp", SittingAxebot.Flicker());
        MoveArt art = new();
        Sprite2D flame = new()
        {
            Texture = art.Soft, Material = flameLook, Position = new Vector2(939f, 706f),
            Scale = Vector2.One * (150f / art.Soft.GetSize().X), Modulate = SittingAxebot.LightOf(light)
        };

        List<SittingAxebot> sat = [];
        List<Node2D> seats = [];
        foreach ((Vector2 at, bool flipped) in new[] { (new Vector2(624.775f, 641.775f), false), (new Vector2(1238.78f, 648.775f), true) })
        {
            if (AxebotRig.Create() is not { } rig)
            {
                GD.PrintErr("No Axebot rig: is the Spine add-on copied in?");
                return;
            }

            // The game's seat (half size) and a rest-site character's scene in it.
            Node2D seat = new() { Position = at, Scale = Vector2.One * 0.5f };
            Node2D scene = new() { Position = new Vector2(-2f, 42f), Scale = Vector2.One * 0.760006f };
            room.AddChild(seat);
            seat.AddChild(scene);
            seats.Add(seat);
            if (flipped)
            {
                // The one on the right has been to the workshop: the light has to fall on borrowed arms and
                // a head card as it does on the Axebot's own pieces.
                rig.SetGraft(AxebotRig.AxeArm, WorkshopGrafts.KnightFlail);
                rig.SetGraft(AxebotRig.HammerArm, WorkshopGrafts.AmalgamLantern);
                string cards = Path.Combine(_repo, "art", "gen", "heads", "cut");
                if (Directory.Exists(cards) && Directory.GetFiles(cards, "*.png").OrderBy(file => file).FirstOrDefault() is { } card)
                {
                    rig.PrepareHead();
                    rig.SetHead(ImageTexture.CreateFromImage(Image.LoadFromFile(card)));
                }
            }

            SittingAxebot sitting = new(rig, SittingAxebot.SeatSize);
            sitting.Root.Position = SittingAxebot.SeatAt * new Vector2(flipped ? -1f : 1f, 1f);
            sitting.Root.Scale = new Vector2(flipped ? -1f : 1f, 1f);
            scene.AddChild(sitting.Root);
            sitting.Light(fireLook(flame));
            sat.Add(sitting);
        }

        room.AddChild(flame);
        await Wait(11.0);
        flame.Visible = false;
        foreach (SittingAxebot sitting in sat)
        {
            sitting.PutOut();
        }

        // The game dims the seats when the fire goes out.
        foreach (Node2D seat in seats)
        {
            seat.Modulate = Colors.DarkGray;
        }

        await Wait(2.5);
    }

    /// <summary>"-- --weapon=WaterfallGiant": the "weapon get" show for a boss's disc, over a stand-in for the room it plays
    /// over, for the engine's film-writing mode. "--game-files=&lt;folder&gt;" names a copy of the game's own
    /// files, if this machine has one: the film then wears the game's ribbon and font, as it does in the game.</summary>
    private async Task FilmWeaponGet(string disc)
    {
        GetWindow().ContentScaleSize = ScreenSize;
        GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
        AddEarlierScreenCopy();
        ColorRect room = new() { Color = new Color(0.33f, 0.24f, 0.2f) };
        room.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(room);
        ColorRect floor = new() { Color = new Color(0.26f, 0.19f, 0.17f), Position = new Vector2(0f, 800f), Size = new Vector2(1920f, 280f) };
        AddChild(floor);

        string game = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--game-files="))?["--game-files=".Length..] ?? "";
        string letters = Path.Combine(game, "fonts", "kor", "GyeonggiCheonnyeonBatangBold.ttf");
        Font font = new SystemFont { FontNames = ["Malgun Gothic"], FontWeight = 700 };
        if (game != "" && File.Exists(letters))
        {
            FontFile file = new();
            if (file.LoadDynamicFont(letters) == Error.Ok)
            {
                font = file;
            }
        }

        static Texture2D? Picture(string path) => File.Exists(path) ? ImageTexture.CreateFromImage(Image.LoadFromFile(path)) : null;
        WeaponGetLook look = WeaponGetLook.Load(disc, font,
            file => game != "" ? Picture(Path.Combine(game, "images", file)) : null,
            file => Picture(Path.Combine(_repo, "SuperAxebot", "images", file)));

        // The mod's own Korean words, with the game's colour marks turned into the engine's.
        Dictionary<string, string> words = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(_repo, "SuperAxebot", "localization", "kor", "rest_site_ui.json"))) ?? [];
        string Words(string key) => (words.GetValueOrDefault("SUPERAXEBOT_WEAPON_GET." + key) ?? key)
            .Replace("[gold]", "[color=#efc851]").Replace("[/gold]", "[/color]")
            .Replace("[blue]", "[color=#87ceeb]").Replace("[/blue]", "[/color]");

        // "--owned=Vantom,TheKin": discs already in the furnace, whose brews come out as well.
        string had = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--owned="))?["--owned=".Length..] ?? "";
        EruptionBrew[] owned = had.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(BrewLook.OfDisc).ToArray();

        WeaponGetShow show = new(
            new WeaponGetTexts(Words("banner"), Words($"{disc}.name"), Words($"{disc}.description"), Words("skip")),
            look, WeaponKit.Of(disc), owned, new PaintJob(), null);
        TaskCompletionSource over = new();
        show.Done += () => over.TrySetResult();
        await Wait(0.5);
        AddChild(show.Root);
        await over.Task;
        show.Root.QueueFree();
        await Wait(0.7);
    }

    /// <summary>"-- --draw=rare" (or common, uncommon, or an arm's name such as clam): the show a new arm is
    /// come by with, over a stand-in for the room, for the engine's film-writing mode. A pointer that is not
    /// there looks the three cards over and picks one. "--game-files=&lt;folder&gt;" names a copy of the game's
    /// own files, if this machine has one: the film then has a room of the game's behind it and its font.</summary>
    private async Task FilmPartDraw(string which)
    {
        GetWindow().ContentScaleSize = ScreenSize;
        GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
        AddEarlierScreenCopy();
        string game = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--game-files="))?["--game-files=".Length..] ?? "";
        ColorRect room = new() { Color = new Color(0.33f, 0.24f, 0.2f) };
        room.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(room);
        string wall = Path.Combine(game, "images", "rooms", "rest_sites", "overgrowth", "overgrowth_rest_site_bg.png");
        if (game != "" && File.Exists(wall))
        {
            Texture2D picture = ImageTexture.CreateFromImage(Image.LoadFromFile(wall));
            AddChild(new Sprite2D { Texture = picture, Centered = false, Position = new Vector2(-418f, -65f), Scale = new Vector2(2764.8f, 1296f) / picture.GetSize() });
        }

        string letters = Path.Combine(game, "fonts", "kor", "GyeonggiCheonnyeonBatangBold.ttf");
        Font font = new SystemFont { FontNames = ["Malgun Gothic"], FontWeight = 700 };
        if (game != "" && File.Exists(letters))
        {
            FontFile file = new();
            if (file.LoadDynamicFont(letters) == Error.Ok)
            {
                font = file;
            }
        }

        // The arm: its words from the mod's own Korean tables, its picture from the mod's card pictures.
        (string Arm, int Slot, PartDrawRarity Rarity, int Pick) = which.ToLowerInvariant() switch
        {
            "common" or "crossbow" => ("CROSSBOW", 0, PartDrawRarity.Common, 0),
            "lance" => ("LANCE", 0, PartDrawRarity.Common, 1),
            "clam" => ("CLAM", 1, PartDrawRarity.Common, 2),
            "uncommon" or "globe" => ("GLOBE", 1, PartDrawRarity.Uncommon, 2),
            "stinger" => ("STINGER", 0, PartDrawRarity.Uncommon, 0),
            "bomb" => ("BOMB", 1, PartDrawRarity.Uncommon, 1),
            "shield" => ("SHIELD", 1, PartDrawRarity.Rare, 0),
            _ => ("SPIKE", 0, PartDrawRarity.Rare, 1)
        };
        Dictionary<string, string> Table(string name) => System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(_repo, "SuperAxebot", "localization", "kor", name + ".json"))) ?? [];
        Dictionary<string, string> arms = Table("enchantments");
        Dictionary<string, string> words = Table("rest_site_ui");
        string Words(string key) => words.GetValueOrDefault("SUPERAXEBOT_PART_DRAW." + key) ?? key;
        string Marks(string text) => text
            .Replace("[gold]", "[color=#efc851]").Replace("[/gold]", "[/color]")
            .Replace("[blue]", "[color=#87ceeb]").Replace("[/blue]", "[/color]");
        string card = Path.Combine(_repo, "SuperAxebot", "images", "card_portraits", "big", Arm.ToLowerInvariant() + "_arm_part_card.png");
        PartDrawPrize prize = new(
            arms.GetValueOrDefault($"SUPERAXEBOT-{Arm}_ARM_PART.title") ?? Arm,
            Words($"rarity{(int)Rarity}"),
            Marks(arms.GetValueOrDefault($"SUPERAXEBOT-{Arm}_ARM_PART.description") ?? ""),
            Words($"applies{Slot}"),
            File.Exists(card) ? ImageTexture.CreateFromImage(Image.LoadFromFile(card)) : null,
            Rarity);

        Texture2D? Picture(string file)
        {
            string path = Path.Combine(game, "images", file);
            return game != "" && File.Exists(path) ? ImageTexture.CreateFromImage(Image.LoadFromFile(path)) : null;
        }
        PartDrawShow show = new(prize, new PartDrawTexts(Words("title"), Words("pick"), Words("stored"), Words("continue")), font, Picture);
        TaskCompletionSource over = new();
        show.Done += () => over.TrySetResult();
        show.Beat += beat => GD.Print($"beat {beat}");
        async Task Until(Func<bool> so)
        {
            while (!so() && !over.Task.IsCompleted)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        await Wait(0.5);
        AddChild(show.Root);
        await Until(() => show.Choosing);
        await Wait(0.5);
        foreach (int over_ in new[] { 0, 1, 2 })
        {
            show.Hover(over_);
            await Wait(0.42);
        }

        show.Hover(Pick);
        await Wait(0.4);
        show.Pick(Pick);
        await Until(() => show.Waiting);
        await Wait(1.7);
        show.Continue();
        await over.Task;
        show.Root.QueueFree();
        await Wait(0.5);
    }

    /// <summary>"--brews=Ink,Torrent,Lore": which brews "mix_eruption" is made of (three of them if not said).</summary>
    private static EruptionBrew[] Mix()
    {
        string named = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--brews="))?["--brews=".Length..] ?? "";
        EruptionBrew[] brews = named.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(name => Enum.TryParse(name, true, out EruptionBrew brew) ? brew : EruptionBrew.Molten).ToArray();
        return brews.Length > 0 ? brews : [EruptionBrew.Ink, EruptionBrew.Torrent, EruptionBrew.Lore];
    }

    private void AddHeads(WorkshopState state)
    {
        string folder = Path.Combine(_repo, "SuperAxebot", "images", "heads");
        Texture2D? Read(string file) => File.Exists(file) ? ImageTexture.CreateFromImage(Image.LoadFromFile(file)) : null;
        state.Heads.Add(new WorkshopHead { Id = "", Name = "모루", Icon = Read(Path.Combine(folder, "icons", "own.png")) });
        foreach ((string id, string name) in new[]
                 {
                     ("duck", "오리"), ("hero", "용사"), ("tv", "텔레비전"), ("toaster", "토스터"), ("kettle", "주전자"),
                     ("shark", "상어"), ("cat", "고양이"), ("rooster", "수탉"), ("bucket", "양동이"),
                     ("traffic_light", "신호등"), ("skull", "해골"), ("pot", "냄비"), ("can", "깡통"), ("cone", "라바콘"),
                     ("flowerpot", "화분"), ("hive", "벌집")
                 })
        {
            state.Heads.Add(new WorkshopHead
            {
                Id = id, Name = name, Card = Read(Path.Combine(folder, id + ".png")),
                Icon = Read(Path.Combine(folder, "icons", id + ".png"))
            });
        }
    }

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task Shot(string name)
    {
        // "-- --perf": only time the frames; saving a picture is itself a long frame.
        if (OS.GetCmdlineUserArgs().Contains("--perf"))
        {
            return;
        }

        await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
        _viewport.GetTexture().GetImage().SavePng(Path.Combine(_outDir, name + ".png"));
    }
}
