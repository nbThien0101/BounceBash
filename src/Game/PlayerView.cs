using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Draws one explorer from a <see cref="PlayerSnapshot"/> (greybox stand-in for
/// the sprite). Holds no game state: host and clients draw the same snapshot.
/// Node origin is the feet. GDD v1.0.1 §1.6.3 (charge bar, ghost alpha).
/// </summary>
public partial class PlayerView : Node2D
{
    /// <summary>Player colours P1–P4 (red, blue, green, yellow).</summary>
    public static readonly Color[] Palette =
    {
        new(0.86f, 0.22f, 0.2f),
        new(0.25f, 0.45f, 0.92f),
        new(0.3f, 0.75f, 0.3f),
        new(0.95f, 0.8f, 0.2f),
    };

    private float _w = 14f, _h = 26f;
    private PlayerSnapshot _s;
    private Color _color;
    private string _tag = "";

    /// <summary>Configure size, colour and the name tag drawn above the head.</summary>
    public void Setup(Tuning tuning, int index, string tag)
    {
        _w = tuning.ColliderWidth;
        _h = tuning.ColliderHeight;
        _color = Palette[index % Palette.Length];
        _tag = tag;
    }

    /// <summary>Show the given state.</summary>
    public void Apply(in PlayerSnapshot s)
    {
        _s = s;
        Position = new Vector2(s.X, s.Y);
        Visible = s.Status == PlayerStatus.Active;
        Modulate = new Color(1, 1, 1, s.Ghost ? 0.45f : 1f);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        var body = new Rect2(-_w / 2f, -_h, _w, _h);
        DrawRect(body, _color);
        DrawRect(new Rect2(-_w / 2f - 2f, -_h, _w + 4f, 3f), new Color(0.45f, 0.3f, 0.15f)); // hat brim
        DrawRect(new Rect2(-_w / 2f, -_h + 9f, _w, 2f), new Color(0.95f, 0.85f, 0.6f));      // scarf
        DrawRect(new Rect2(_s.Facing > 0 ? 2f : -5f, -_h + 5f, 3f, 3f), Colors.White);       // eye = facing

        float top = -_h - 8f;
        if (_s.ChargeQ > 0f)
        {
            const float barW = 22f, barH = 3f;
            var origin = new Vector2(-barW / 2f, top);
            DrawRect(new Rect2(origin, new Vector2(barW, barH)), new Color(0, 0, 0, 0.6f));
            DrawRect(new Rect2(origin, new Vector2(barW * _s.ChargeQ, barH)), new Color(1f, 0.85f - 0.6f * _s.ChargeQ, 0.2f));
            top -= 4f;
        }
        DrawString(ThemeDB.FallbackFont, new Vector2(-20f, top), _tag, HorizontalAlignment.Center, 40f, 8, _color.Lightened(0.3f));
    }
}
