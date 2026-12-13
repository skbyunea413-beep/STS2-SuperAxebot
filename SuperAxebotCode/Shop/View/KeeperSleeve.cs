using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;

namespace SuperAxebot.SuperAxebotCode.Shop.View;

/// <summary>The keeper wears the same cloth at the stall and when pointing at the wares.</summary>
public static class KeeperSleeve
{
    private const string Cloth = "res://animations/backgrounds/merchant_room/hand/merchanthand.png";
    private const string Metal = "res://animations/monsters/axebot/axe_bot.png";

    // Both shipped atlases use these regions. Leave the normal rig alone if they are repacked.
    private static Texture2D? Sheet(string path, int width, int height)
    {
        if (!ResourceLoader.Exists(path)) return null;
        var sheet = ResourceLoader.Load<Texture2D>(path);
        // VRAM-compressed pages can be padded to a multiple of four.
        return sheet != null && sheet.GetWidth() - width is >= 0 and < 4 &&
            sheet.GetHeight() - height is >= 0 and < 4 ? sheet : null;
    }

    private static Sprite2D Patch(Texture2D texture, Rect2 rect) => new()
    {
        Texture = texture, RegionEnabled = true, RegionRect = rect, RegionFilterClipEnabled = true,
        Centered = false, Offset = new Vector2(-rect.Size.X / 2, 0)
    };

    private static Sprite2D Sleeve(Texture2D cloth) => Patch(cloth, new Rect2(1184, 395, 475, 516));

    // On the seated figure the shoulder and the elbow are both in view. Round off
    // the cropped top of the hanging fabric where it folds over each joint.
    private static Polygon2D Fold(Texture2D cloth)
    {
        Vector2[] edge = [new(-236, 143), new(-220, 96), new(-165, 43), new(-99, 14),
            new(-28, 4), new(61, 11), new(148, 45), new(210, 92), new(236, 155),
            new(236, 515), new(-236, 515)];
        return new Polygon2D
        {
            Texture = cloth, Polygon = edge,
            UV = edge.Select(v => v + new Vector2(1421, 395)).ToArray()
        };
    }

    public static bool Dress(Node2D front)
    {
        if (Sheet(Cloth, 1661, 913) is not { } cloth ||
            front.Call("get_skeleton").AsGodotObject() is not { } skeleton) return false;
        BonePuppet rig = new(skeleton);
        int shoulder = rig.Bone("arm_upper_r"), elbow = rig.Bone("arm_lower_r"), wrist = rig.Bone("axe");
        if (shoulder < 0 || elbow < 0 || wrist < 0) return false;

        var upper = Fold(cloth);
        var lower = Fold(cloth);
        upper.SelfModulate = new Color(0.89f, 0.9f, 0.95f);
        front.AddChild(upper);
        front.AddChild(lower);
        front.Connect("world_transforms_changed", Callable.From((GodotObject _) =>
        {
            Vector2 a = rig.Where(shoulder), b = rig.Where(elbow), c = rig.Where(wrist);
            Fit(upper, a.Lerp(b, -0.34f), b.Lerp(a, -0.33f), 532);
            Fit(lower, b.Lerp(c, -0.39f), c.Lerp(b, -0.04f), 495);
        }));
        return true;
    }

    private static void Fit(Node2D part, Vector2 from, Vector2 to, float width)
    {
        Vector2 down = to - from;
        part.Transform = new Transform2D(down.Normalized().Orthogonal() * (width / 475f), down / 516f, from);
    }

    // The native hand still follows the selected item. The fingertip controls the spike
    // of the axe, and the arm bone supplies the tilt and idle sway.
    public static void Point(Node2D hand)
    {
        if (hand.HasNode("KeeperAxe") || !hand.HasSignal("world_transforms_changed") ||
            Sheet(Cloth, 1661, 913) is not { } cloth || Sheet(Metal, 1365, 507) is not { } metal) return;
        var tip = new Node2D { Name = "KeeperAxe", Visible = false };
        hand.AddChild(tip);
        foreach (bool shade in new[] { true, false })
        {
            var layer = new Node2D();
            tip.AddChild(layer);
            if (shade)
            {
                layer.Position = new Vector2(64, 54);
                layer.Modulate = new Color(0.075f, 0.038f, 0.067f, 0.35f);
            }
            var axe = Patch(metal, new Rect2(848, 285, 138, 117));
            axe.Offset = new Vector2(-65, -105);
            axe.Scale = Vector2.One * 4.05f;
            axe.Rotation = -0.094f;
            var socket = Patch(metal, new Rect2(1254, 282, 109, 61));
            socket.Offset = new Vector2(-12, -30);
            socket.Position = new Vector2(0, -370);
            socket.Rotation = -Mathf.Pi / 2;
            socket.Scale = new Vector2(2.8f, 3.7f);
            layer.AddChild(socket);
            layer.AddChild(axe);
            var sleeve = Sleeve(cloth);
            Fit(sleeve, new Vector2(0, -3030), new Vector2(0, -520), 775);
            layer.AddChild(sleeve);
        }

        // The inventory may be hidden until opened, so wait for the actual Spine update.
        BonePuppet? rig = null;
        int arm = -1, finger = -1;
        GodotObject?[]? slots = null;
        hand.Connect("before_world_transforms_change", Callable.From((GodotObject _) =>
        {
            if (rig == null)
            {
                if (hand.Call("get_skeleton").AsGodotObject() is not { } skeleton) return;
                rig = new BonePuppet(skeleton);
                arm = rig.Bone("arm");
                finger = rig.Bone("index1");
                slots = new[] { "arm", "sleeve", "shadow" }.Select(name =>
                    skeleton.Call("find_slot", name).AsGodotObject()).ToArray();
                if (arm < 0 || finger < 0 || slots.Any(slot => slot == null)) slots = null;
            }
            if (slots != null)
                foreach (var slot in slots) slot!.Call("set_color", new Color(1, 1, 1, 0));
        }));
        hand.Connect("world_transforms_changed", Callable.From((GodotObject _) =>
        {
            if (rig == null || slots == null) return;
            Vector2 at = rig.Where(finger);
            tip.Position = at;
            tip.Rotation = Vector2.Down.AngleTo(at - rig.Where(arm));
            tip.Visible = true;
        }));
    }
}

