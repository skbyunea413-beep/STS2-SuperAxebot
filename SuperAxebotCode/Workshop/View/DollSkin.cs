using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>The same skeleton, draw order and card moves, with costume pieces on its own slots.</summary>
public sealed record DollSkin(Texture2D Head, Texture2D Chest, Texture2D Shin, Texture2D Foot, Texture2D Sleeve,
    Texture2D RightHand, Texture2D LeftHand, Texture2D Shoulder, DollArmor? Armor = null)
{
    public static readonly string[] Ids = ["singer", "encore", "field", "ace"];
    public const float HeadLean = 1f;

    public static DollSkin? Load(string id, Func<string, Texture2D?> load)
    {
        if (id is "field" or "ace")
        {
            Texture2D? Part(string part) => load(id + "_" + part);
            return Part("head") is { } helmet && Part("chest") is { } body
                && Part("shin") is { } leg && Part("foot") is { } boot && Part("arm") is { } arm
                && Part("hand") is { } right && load("mono_fist") is { } left
                && Part("spikes") is { } spikes && Part("plate") is { } plate && Part("thigh") is { } thigh
                ? new DollSkin(helmet, body, leg, boot, arm, right, left, spikes, new DollArmor(plate, thigh, id == "ace" ? 635f : 640f)) : null;
        }
        if (id is not ("singer" or "encore")) return null;
        bool worn = id == "encore";
        return load(id + "_head") is { } head
            && load(worn ? "torn" : "chest") is { } chest && load("shin") is { } shin
            && load("foot") is { } foot && load("sleeve") is { } sleeve
            && load("mic") is { } mic && load(worn ? "paw" : "fist") is { } paw && load("socket") is { } socket
            ? new DollSkin(head, chest, shin, foot, sleeve, mic, paw, socket) : null;
    }
}

public sealed record DollArmor(Texture2D Plate, Texture2D Thigh, float LensY);

/// <summary>Hide only the original pixels, keeping slot alpha available to moves which detach limbs.
/// Duplicate SpineSlotNodes on the same slot must always have matching materials.</summary>
internal sealed class DollMount
{
    private const string PieceName = "DollPiece";
    private readonly List<(Node2D Seat, string Property, Variant Material)> _original = [];
    private readonly List<(Sprite2D Art, GodotObject Slot)> _pieces = [];
    private readonly Callable _sync;
    private readonly Node2D _sprite;
    private static readonly StringName GetColor = "get_color";

    private static readonly StringName GetX = "get_x";
    private static readonly StringName GetY = "get_y";
    private static readonly StringName Rust = "doll_rust";
    private static readonly StringName LensY = "mono_lens_y";
    private readonly AxebotPainter _painter;

    private void SetFinish(bool rust, float lensY)
    {
        _painter.BodyMaterial?.SetShaderParameter(Rust, rust);
        _painter.HeadMaterial?.SetShaderParameter(Rust, rust);
        _painter.HeadMaterial?.SetShaderParameter(LensY, lensY);
    }

    // Both hands are children of their respective forearm bones. Follow their local translations
    // in both axes, including the recoil, without moving the elbow end of either sleeve.
    private static void FitSleeve(Sprite2D? sleeve, GodotObject? wrist, Vector2 start, float inset)
    {
        if (sleeve == null || wrist == null) return;
        Vector2 end = new(wrist.Call(GetX).AsSingle() - inset, -wrist.Call(GetY).AsSingle());
        Vector2 span = end - start;
        sleeve.Rotation = span.Angle();
        sleeve.Position = (start + end) * 0.5f;
        sleeve.Scale = new Vector2(span.Length() / sleeve.Texture.GetWidth(), sleeve.Scale.Y);
    }

    public DollMount(Node2D sprite, AxebotPainter painter, DollSkin skin)
    {
        _sprite = sprite;
        _painter = painter;
        if (sprite.Call("get_skeleton").AsGodotObject() is not { } skeleton) return;
        bool armored = skin.Armor != null;
        SetFinish(!armored, skin.Armor?.LensY ?? 0f);
        var right = skeleton.Call("find_bone", "axe").AsGodotObject();
        var left = skeleton.Call("find_bone", "hammer_extension").AsGodotObject();
        Sprite2D? nearSleeve = null, farSleeve = null;
        _sync = Callable.From((GodotObject _) =>
        {
            foreach ((Sprite2D art, GodotObject slot) in _pieces)
                art.Modulate = slot.Call(GetColor).AsColor();
            FitSleeve(nearSleeve, right, new Vector2(35, 106), armored ? -82 : -48);
            FitSleeve(farSleeve, left, new Vector2(-30, 8), armored ? 116 : 142);
        });
        ShaderMaterial hidden = new()
        {
            ResourceName = "DollHidden",
            Shader = new Shader { Code = "shader_type canvas_item; void fragment() { COLOR = vec4(0.0); }" }
        };
        var seats = sprite.GetChildren().Where(n => n.IsClass("SpineSlotNode")).OfType<Node2D>()
            .ToLookup(n => n.Get("slot_name").AsString());

        void Cover(string slot, Texture2D? image = null, float x = 0, float y = 0, float angle = 0,
            float width = 0, float height = 0, bool mirror = true, float light = 1f)
        {
            string property = slot == "tummy glow" ? "additive_material" : "normal_material";
            foreach (Node2D seat in seats[slot])
            {
                _original.Add((seat, property, seat.Get(property)));
                seat.Set(property, hidden);
            }
            if (image == null || seats[slot].FirstOrDefault() is not { } parent
                || skeleton.Call("find_slot", slot).AsGodotObject() is not { } source) return;
            Sprite2D art = new()
            {
                Name = PieceName, Texture = image, Material = painter.BodyMaterial,
                SelfModulate = new Color(light, light, light),
                Position = new Vector2(x, y), RotationDegrees = angle, FlipH = mirror,
                Scale = new Vector2(width / image.GetWidth(), height / image.GetHeight())
            };
            parent.AddChild(art);
            _pieces.Add((art, source));
            if (slot == "arm 2") nearSleeve = art;
            if (slot == "bottom arm fill") farSleeve = art;
        }

        // Local coordinates of each slot, before the player sprite is mirrored.
        Cover("tummy grate");
        Cover("tummy glow");
        Cover("hinges");
        Cover("shoulder joint");
        Cover("bottom arm left");
        Cover("leg joint");
        Cover("leg cover");

        if (skin.Armor is { } armor)
        {
            Cover("bod", skin.Chest, 190, -12, 98, 1510, 1180);
            Cover("top shoulder", skin.Shoulder, 163, -108, 1, 768, 699);
            Cover("shoulder left", armor.Plate, -228, 10, 0, 555, 878, light: 0.85f);
            Cover("top arm 1", armor.Thigh, 371, 0, 0, 717, 380, false, 0.94f);
            Cover("arm upper left", armor.Thigh, 261, 0, 0, 678, 355, false, 0.78f);
            Cover("arm 2", skin.Sleeve, 333, 50, -11, 607, 372, false);
            Cover("bottom arm fill", skin.Sleeve, 353, -2, -1.6f, 766, 358, false, 0.82f);
            Cover("axe", skin.RightHand, 197, -34, 166, 575, 408);
            Cover("hammer", skin.LeftHand, -26, -5, -17, 587, 438, light: 0.87f);
            Cover("top leg", armor.Thigh, 241, 6, 0, 702, 502);
            Cover("bottom leg", armor.Thigh, 228, 4, 0, 672, 479, light: 0.79f);
            Cover("top foot", skin.Shin, 296, 10, -90, 768, 962);
            Cover("bottom foot", skin.Shin, 290, 8, -90, 724, 930, light: 0.80f);
        }
        else
        {
            Cover("bod", skin.Chest, 53, -26, 98, 1390, 1400);

            // Shoulder to elbow and elbow to wrist are separate links. Their dark end caps overlap
            // the joints, so an arm can fold without showing a steel rod through the costume.
            Cover("top shoulder", skin.Shoulder, 0, 0, 8, 415, 414);
            Cover("shoulder left", skin.Shoulder, 0, 0, 8, 405, 404, light: 0.76f);
            Cover("top arm 1", skin.Sleeve, 327, 0, 0, 806, 363, false, 0.9f);
            Cover("arm 2", skin.Sleeve, 316, 50, -11, 574, 348, false);
            Cover("arm upper left", skin.Sleeve, 260, 0, 0, 683, 344, false, 0.74f);
            // Put the far sleeve behind the fist so the cuff stays visible on the return stroke.
            Cover("bottom arm fill", skin.Sleeve, 340, -2, -1.6f, 741, 330, false, 0.76f);

            // Rotate the grip around the cuff centre (35,265 in the 290 x 420 mic artwork).
            Vector2 grip = new Vector2((35f / 290f - 0.5f) * 641, (0.5f - 265f / 420f) * 918)
                .Rotated(Mathf.DegToRad(166));
            Cover("axe", skin.RightHand, grip.X, grip.Y, 166, 641, 918, light: 0.91f);
            Cover("hammer", skin.LeftHand, -24, -5, -18, 673, 471, light: 0.79f);

            Cover("top leg", skin.Sleeve, 247, 4, 0, 652, 416);
            Cover("bottom leg", skin.Sleeve, 236, 6, 0, 622, 401, light: 0.72f);
            Cover("top foot", skin.Shin, 301, 0, -90, 578, 1010);
            Cover("bottom foot", skin.Shin, 282, 0, -90, 545, 975, light: 0.76f);
        }

        // Use a toe slot per foot so the paw stays flat as the shin pivots over it.
        foreach (int toe in new[] { 1, 3, 4, 5, 6, 8 }) Cover("toe " + toe);
        Cover("toe 6 top layer");
        Cover("toe 7", skin.Foot, armored ? 16 : 70, armored ? 162 : 89, -146, 923, armored ? 737 : 532);
        Cover("toe 2", skin.Foot, -202, armored ? 2 : -79, -164, 854, armored ? 682 : 490, light: 0.76f);
        sprite.Connect("world_transforms_changed", _sync);
    }

    public void Remove()
    {
        SetFinish(false, 0f);
        if (_sprite.IsConnected("world_transforms_changed", _sync)) _sprite.Disconnect("world_transforms_changed", _sync);
        foreach (var (seat, property, material) in _original) seat.Set(property, material);
        foreach (var (art, _) in _pieces)
        {
            art.GetParent().RemoveChild(art);
            art.QueueFree();
        }
    }

    public static void CopyPiece(Node source, Node copy)
    {
        if (source.GetNodeOrNull<Sprite2D>(PieceName) is { } art && art.Duplicate() is Sprite2D piece)
        {
            piece.Modulate = Colors.White;
            copy.AddChild(piece);
        }
    }
}
