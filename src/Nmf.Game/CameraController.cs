using Godot;

namespace Nmf.Game;

/// <summary>Pan with WASD/arrows, left (on bare ground) or middle mouse drag or two-finger trackpad pan; zoom with wheel or pinch.</summary>
public partial class CameraController : Camera2D
{
    private const float PanSpeed = 900f;

    public Vector2 WorldSize { get; set; }

    /// <summary>Farthest zoom; set from the map so the whole of a big map can be seen (see ViewScale).</summary>
    public float MinZoom { get; set; } = Nmf.Client.ViewScale.DefaultMinZoom;

    /// <summary>Closest zoom; a point of a touch screen is larger than the mouse view's unit, so there less is enough.</summary>
    public float MaxZoom { get; set; } = 4f;

    /// <summary>Screen pixels the view may extend past the map's south edge, so nothing stays hidden under the HUD.</summary>
    public float BottomOverscroll { get; set; }


    public override void _Process(double delta)
    {
        var direction = Vector2.Zero;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) direction.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) direction.X += 1;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) direction.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) direction.Y += 1;
        if (direction != Vector2.Zero)
            MoveBy(direction.Normalized() * PanSpeed * (float)delta / Zoom.X);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                ZoomBy(1.1f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                ZoomBy(1f / 1.1f);
                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Middle) != 0:
                Drag(motion.Relative);
                break;
            case InputEventPanGesture pan:
                MoveBy(pan.Delta * 20f / Zoom.X);
                break;
            case InputEventMagnifyGesture magnify:
                ZoomBy(magnify.Factor);
                break;
        }
    }

    public void CenterOn(Vector2 point) => Position = ClampToWorld(point);

    /// <summary>Two spots of the world in sight together, clear of what covers the top and the bottom of the screen; out if need be, never closer.</summary>
    public void Show(Vector2 a, Vector2 b, float top, float bottom)
    {
        const float edge = 90;
        var view = GetViewportRect().Size;
        var room = new Vector2(Mathf.Max(60, view.X - 2 * edge), Mathf.Max(60, view.Y - top - bottom));
        var apart = (a - b).Abs();
        float zoom = Mathf.Clamp(Mathf.Min(Zoom.X, Mathf.Min(room.X / Mathf.Max(1, apart.X), room.Y / Mathf.Max(1, apart.Y))), MinZoom, MaxZoom);
        Zoom = new Vector2(zoom, zoom);
        CenterOn((a + b) / 2 + new Vector2(0, (bottom - top) / 2 / zoom));
    }

    /// <summary>
    /// Keeps <paramref name="men"/> (world pixels) inside the inner part of what the player sees between the top bar
    /// (<paramref name="topPx"/>) and the cards: the camera glides after them, and a pan that would lose them is drawn
    /// back (<see cref="Nmf.Client.FollowLeash"/>).
    /// </summary>
    public void Follow(Rect2 men, float topPx, double delta)
    {
        var half = GetViewportRect().Size / (2f * Zoom.X);
        float top = topPx / Zoom.X, bottom = BottomOverscroll / Zoom.X;
        float halfY = Mathf.Max(1f, half.Y - (top + bottom) / 2f), shiftY = (top - bottom) / 2f;
        float x = Nmf.Client.FollowLeash.Centre(Position.X, half.X, men.Position.X, men.End.X, half.X * Nmf.Client.FollowLeash.InsetShare);
        float y = Nmf.Client.FollowLeash.Centre(Position.Y + shiftY, halfY, men.Position.Y, men.End.Y, halfY * Nmf.Client.FollowLeash.InsetShare) - shiftY;
        var target = ClampToWorld(new Vector2(x, y));
        var glided = Position.Lerp(target, 1f - Mathf.Exp(-(float)delta * 8f));
        // Never so far that the men are off the screen, whatever a held pan key does between frames.
        Position = ClampToWorld(new Vector2(
            Nmf.Client.FollowLeash.Centre(glided.X, half.X, men.Position.X, men.End.X, 0f),
            Nmf.Client.FollowLeash.Centre(glided.Y + shiftY, halfY, men.Position.Y, men.End.Y, 0f) - shiftY));
    }

    /// <summary>The map follows a hand that moved this many screen pixels.</summary>
    public void Drag(Vector2 pixels) => MoveBy(-pixels / Zoom.X);

    /// <summary>Two fingers: the map grows or shrinks about the point between them (<paramref name="at"/> on the screen).</summary>
    public void ZoomAbout(float factor, Vector2 at)
    {
        float before = Zoom.X, zoom = Mathf.Clamp(before * factor, MinZoom, MaxZoom);
        var view = GetViewportRect().Size;
        Zoom = new Vector2(zoom, zoom);
        Position = ClampToWorld(new Vector2(Nmf.Client.ViewScale.CentreAbout(Position.X, view.X, at.X, before, zoom),
            Nmf.Client.ViewScale.CentreAbout(Position.Y, view.Y, at.Y, before, zoom)));
    }

    /// <summary>World pixels under a point of the screen, and the other way round: by where the camera is now, not at the last frame.</summary>
    public Vector2 ToWorld(Vector2 screen) => Position + (screen - GetViewportRect().Size / 2) / Zoom.X;

    public Vector2 ToScreen(Vector2 world) => (world - Position) * Zoom.X + GetViewportRect().Size / 2;

    private void MoveBy(Vector2 offset) => Position = ClampToWorld(Position + offset);

    /// <summary>Keeps the camera centre where the whole view stays on the map (or centred if the map is smaller).</summary>
    private Vector2 ClampToWorld(Vector2 centre)
    {
        var half = GetViewportRect().Size / (2f * Zoom.X);
        float x = WorldSize.X <= 2 * half.X ? WorldSize.X / 2 : Mathf.Clamp(centre.X, half.X, WorldSize.X - half.X);
        float bottom = WorldSize.Y + BottomOverscroll / Zoom.Y;
        float y = bottom <= 2 * half.Y ? bottom / 2 : Mathf.Clamp(centre.Y, half.Y, bottom - half.Y);
        return new Vector2(x, y);
    }

    private void ZoomBy(float factor)
    {
        // The whole map may shrink inside the window (it is then centred on the dark background), down to MinZoom.
        float zoom = Mathf.Clamp(Zoom.X * factor, MinZoom, MaxZoom);
        Zoom = new Vector2(zoom, zoom);
        Position = ClampToWorld(Position);
    }
}
