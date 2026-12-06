using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// Flat-coloured shapes gathered up and handed to the engine in one go. An effect made of a great many small
/// pieces must not draw them one by one: every <c>DrawColoredPolygon</c>, <c>DrawCircle</c>, <c>DrawLine</c>
/// is a piece of work of its own for the graphics card (the black hole form, drawn that way, cost about
/// thirty times what the whole Axebot costs: 1500 draw calls a frame, measured 2026-12-06). Gathered here,
/// a canvas item's whole picture is one call, in the order the shapes were added.
/// <para>In the item's draw handler: add shapes, then <see cref="Flush"/> once at the end. Do not mix with
/// the item's own draw calls unless the order between the two does not matter.</para>
/// </summary>
public sealed class ShapeBatch
{
    private const int Round = 48; // corners of a circle

    private static readonly Vector2[] Rim = MakeRim();

    private Vector2[] _points = new Vector2[1536];
    private Color[] _colours = new Color[1536];
    private int _count;
    private int _used; // how far the arrays held shapes last time
    private Transform2D _place = Transform2D.Identity;
    private bool _placed;

    private static Vector2[] MakeRim()
    {
        Vector2[] rim = new Vector2[Round + 1];
        for (int i = 0; i <= Round; i++)
        {
            rim[i] = Vector2.FromAngle(Mathf.Tau * i / Round);
        }

        return rim;
    }

    /// <summary>Shapes added from here on are moved by this first (what <c>DrawSetTransform</c> does for an
    /// item's own draw calls). <see cref="Unplace"/> ends it.</summary>
    public void Place(Transform2D place)
    {
        _place = place;
        _placed = true;
    }

    public void Unplace() => _placed = false;

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colour)
    {
        if (_count + 3 > _points.Length)
        {
            Array.Resize(ref _points, _points.Length * 2);
            Array.Resize(ref _colours, _colours.Length * 2);
            Array.Fill(_colours, Colors.Transparent, _count, _colours.Length - _count);
        }

        if (_placed)
        {
            a = _place * a;
            b = _place * b;
            c = _place * c;
        }

        _points[_count] = a;
        _points[_count + 1] = b;
        _points[_count + 2] = c;
        _colours[_count] = colour;
        _colours[_count + 1] = colour;
        _colours[_count + 2] = colour;
        _count += 3;
    }

    /// <summary>A triangle with a colour of its own at each corner, blended across it.</summary>
    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color atA, Color atB, Color atC)
    {
        Triangle(a, b, c, atA);
        _colours[_count - 2] = atB;
        _colours[_count - 1] = atC;
    }

    /// <summary>A ring whose colour runs from one at its inner edge to another at its outer edge; with no
    /// inner radius, a disc from its middle to its rim.</summary>
    public void Halo(Vector2 at, float inner, float outer, Color atInner, Color atOuter)
    {
        for (int i = 0; i < Round; i++)
        {
            Vector2 one = Rim[i];
            Vector2 other = Rim[i + 1];
            if (inner > 0f)
            {
                Triangle(at + one * inner, at + one * outer, at + other * outer, atInner, atOuter, atOuter);
                Triangle(at + one * inner, at + other * outer, at + other * inner, atInner, atOuter, atInner);
            }
            else
            {
                Triangle(at, at + one * outer, at + other * outer, atInner, atOuter, atOuter);
            }
        }
    }

    /// <summary>Four corners in order round the shape.</summary>
    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
    {
        Triangle(a, b, c, colour);
        Triangle(a, c, d, colour);
    }

    /// <summary>A shape of three or more corners that can be seen whole from its first corner, as a fan of
    /// triangles from that corner.</summary>
    /// <param name="least">Triangles thinner than this (twice their area) are left out.</param>
    public void Fan(ReadOnlySpan<Vector2> points, Color colour, float least = 0f)
    {
        for (int i = 1; i < points.Length - 1; i++)
        {
            if (least <= 0f || Mathf.Abs((points[i] - points[0]).Cross(points[i + 1] - points[0])) > least)
            {
                Triangle(points[0], points[i], points[i + 1], colour);
            }
        }
    }

    public void Circle(Vector2 at, float radius, Color colour)
    {
        if (radius <= 0f)
        {
            return;
        }

        for (int i = 0; i < Round; i++)
        {
            Triangle(at, at + Rim[i] * radius, at + Rim[i + 1] * radius, colour);
        }
    }

    /// <summary>Part of a ring, <paramref name="width"/> thick, in <paramref name="steps"/> straight pieces.</summary>
    public void Arc(Vector2 at, float radius, float from, float to, int steps, Color colour, float width)
    {
        if (width <= 0f || steps <= 0)
        {
            return;
        }

        float inner = Mathf.Max(radius - width * 0.5f, 0f);
        float outer = radius + width * 0.5f;
        Vector2 way = Vector2.FromAngle(from);
        for (int i = 1; i <= steps; i++)
        {
            Vector2 next = Vector2.FromAngle(Mathf.Lerp(from, to, (float)i / steps));
            Quad(at + way * inner, at + way * outer, at + next * outer, at + next * inner, colour);
            way = next;
        }
    }

    public void Line(Vector2 from, Vector2 to, Color colour, float width)
    {
        Vector2 along = to - from;
        if (width <= 0f || along.LengthSquared() < 0.0001f)
        {
            return;
        }

        Vector2 half = along.Normalized().Orthogonal() * width * 0.5f;
        Quad(from + half, to + half, to - half, from - half, colour);
    }

    /// <summary>Hands everything gathered to the item, as one piece of work, and starts afresh. Call in the
    /// item's draw handler.</summary>
    public void Flush(CanvasItem on)
    {
        if (_count > 0)
        {
            // The engine takes whole arrays, and making new ones every frame is what this is here to avoid:
            // what is left over from a fuller frame is flattened to triangles of no size, which draw nothing.
            if (_used > _count)
            {
                Array.Clear(_points, _count, _used - _count);
            }

            _used = _count;
            RenderingServer.CanvasItemAddTriangleArray(on.GetCanvasItem(), [], _points, _colours);
        }

        Clear();
    }

    /// <summary>Throws away what was gathered.</summary>
    public void Clear()
    {
        _count = 0;
        _placed = false;
    }
}
