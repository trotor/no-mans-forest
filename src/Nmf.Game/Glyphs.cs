using System.Collections.Generic;
using Godot;
using Nmf.Client;
using Nmf.Sim.Combat;

namespace Nmf.Game;

public enum Glyph
{
    Pause, Play, Menu, Close, Map, Halt, FireFree, FireReturn, FireHold, Everyone, Squad,
    Move, Run, Sneak, Crawl, Fire, AreaFire, Attack, Assault, Search, Carry, LayDown, FirstAid, Position, Mortar, CutWire, More,
    Orders, Settings, Save, Restart, Home, Flag, Follow, Stand, Crouch,
}

/// <summary>The signs on the buttons, drawn on a grid of 24 with a stroke of 2.</summary>
internal static class Glyphs
{
    private const string Bullet = "M{0} 20 V12 Q{0} 7 {1} 4 Q{2} 7 {2} 12 V20 Z";

    private static string Round(float x) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "<path d=\"" + Bullet + "\" fill=\"#fff\"/>", x - 2, x, x + 2);

    private static string Lines(string path) => $"<path d=\"{path}\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>";

    private static string Solid(string path) => $"<path d=\"{path}\" fill=\"#fff\"/>";

    private static string Helmet(float x, float y, float r) => string.Format(System.Globalization.CultureInfo.InvariantCulture,
        "<path d=\"M{0} {1} Q{0} {2} {3} {2} Q{4} {2} {4} {1} Z\" fill=\"#fff\"/><path d=\"M{5} {6} H{7}\" stroke=\"#fff\" stroke-width=\"2\" stroke-linecap=\"round\"/>",
        x - r, y, y - r * 1.15f, x, x + r, x - r - 1.2f, y + 2, x + r + 1.2f);

    private static readonly Dictionary<Glyph, string> Drawn = new()
    {
        [Glyph.Pause] = Solid("M6 4 H10 V20 H6 Z M14 4 H18 V20 H14 Z"),
        [Glyph.Play] = Solid("M7 4 L20 12 L7 20 Z"),
        [Glyph.Menu] = Lines("M4 6 H20 M4 12 H20 M4 18 H20"),
        [Glyph.Close] = Lines("M6 6 L18 18 M18 6 L6 18"),
        [Glyph.Map] = Lines("M3 6 L9 4 L15 6 L21 4 V18 L15 20 L9 18 L3 20 Z M9 4 V18 M15 6 V20"),
        [Glyph.Halt] = Solid("M7 12 V6 Q7 4.6 8.3 4.6 Q9.6 4.6 9.6 6 V10.5 H10.3 V4 Q10.3 2.6 11.6 2.6 Q12.9 2.6 12.9 4 V10.5 H13.6 V4.8 Q13.6 3.4 14.9 3.4 Q16.2 3.4 16.2 4.8 V11 H16.9 V7.4 Q16.9 6 18.2 6 Q19.5 6 19.5 7.4 V15 Q19.5 21.5 13.4 21.5 Q9.8 21.5 7.8 18.4 L4 13.4 Q3.2 12 4.4 11.3 Q5.5 10.7 6.4 11.6 Z"),
        [Glyph.FireFree] = Round(5.5f) + Round(12) + Round(18.5f),
        [Glyph.FireReturn] = Round(18) + Lines("M12 7 H7 Q3.5 7 3.5 11 Q3.5 15 7 15 H12 M9 11.5 L12.5 15 L9 18.5"),
        [Glyph.FireHold] = Round(12) + "<path d=\"M4 20 L20 4\" stroke=\"#fff\" stroke-width=\"2.4\" stroke-linecap=\"round\"/><circle cx=\"12\" cy=\"12\" r=\"10\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2\"/>",
        [Glyph.Everyone] = Helmet(12, 9, 4.2f) + Helmet(6.4f, 18, 3.6f) + Helmet(17.6f, 18, 3.6f),
        [Glyph.Squad] = Helmet(12, 14, 7.5f),
        [Glyph.Move] = Lines("M5 19 L18 6 M9 6 H18 V15"),
        [Glyph.Run] = Lines("M4 5 L11 12 L4 19 M12 5 L19 12 L12 19"),
        [Glyph.Sneak] = Solid("M20.5 14.5 Q13.5 16.5 10.5 11.5 Q8.5 7.5 11 3 Q3.5 5 3.5 12.5 Q4 20.5 12 20.8 Q18.5 20.6 20.5 14.5 Z"),
        [Glyph.Crawl] = "<circle cx=\"18.5\" cy=\"11\" r=\"3\" fill=\"#fff\"/>" + Lines("M3 18 L9 14.5 L15 15 L19 18"),
        [Glyph.Fire] = Lines("M12 2 V7 M12 17 V22 M2 12 H7 M17 12 H22") + "<circle cx=\"12\" cy=\"12\" r=\"6.5\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2\"/><circle cx=\"12\" cy=\"12\" r=\"1.8\" fill=\"#fff\"/>",
        [Glyph.AreaFire] = "<circle cx=\"12\" cy=\"12\" r=\"9\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2\" stroke-dasharray=\"4 3\"/><circle cx=\"9\" cy=\"10\" r=\"1.7\" fill=\"#fff\"/><circle cx=\"15\" cy=\"11\" r=\"1.7\" fill=\"#fff\"/><circle cx=\"11.5\" cy=\"15.5\" r=\"1.7\" fill=\"#fff\"/>",
        [Glyph.Attack] = Lines("M4 21 Q3 9 9.5 6.5 M6.5 4.5 L10 6.3 L8.2 9.8 M20 21 Q21 9 14.5 6.5 M17.5 4.5 L14 6.3 L15.8 9.8") + "<circle cx=\"12\" cy=\"14\" r=\"2.6\" fill=\"#fff\"/>",
        [Glyph.Assault] = Solid("M12 1.5 L14.3 8 L20.5 4.5 L17 10.7 L23 13 L16.6 14.6 L18.6 21 L12.8 17.4 L8.6 22 L8.4 15.8 L1.5 15.4 L7 11.6 L3.4 6 L9.6 8.2 Z"),
        [Glyph.Search] = "<circle cx=\"10\" cy=\"10\" r=\"6\" fill=\"none\" stroke=\"#fff\" stroke-width=\"2.2\"/>" + Lines("M14.5 14.5 L21 21"),
        [Glyph.Carry] = "<circle cx=\"5.5\" cy=\"9\" r=\"2.5\" fill=\"#fff\"/>" + Lines("M2 15 H22 M5 15 V19 M19 15 V19 M9 11 H19"),
        [Glyph.LayDown] = Lines("M12 3 V14 M7 9.5 L12 14.5 L17 9.5 M4 20 H20"),
        [Glyph.FirstAid] = Solid("M9 3 H15 V9 H21 V15 H15 V21 H9 V15 H3 V9 H9 Z"),
        [Glyph.Position] = Solid("M12 2.5 L20 5.5 V12 Q19.5 18.5 12 21.8 Q4.5 18.5 4 12 V5.5 Z"),
        [Glyph.Mortar] = Lines("M7 20 L14 8 M11 21 L11.5 13 M4 20.5 H14") + "<circle cx=\"18\" cy=\"5\" r=\"2.6\" fill=\"#fff\"/>",
        [Glyph.CutWire] = Lines("M2 12 H8 M16 12 H22 M9 7 L15 17 M15 7 L9 17"),
        [Glyph.More] = "<circle cx=\"5\" cy=\"12\" r=\"2.3\" fill=\"#fff\"/><circle cx=\"12\" cy=\"12\" r=\"2.3\" fill=\"#fff\"/><circle cx=\"19\" cy=\"12\" r=\"2.3\" fill=\"#fff\"/>",
        [Glyph.Orders] = Lines("M6 3 H15 L19 7 V21 H6 Z M9 9 H15 M9 13 H16 M9 17 H14"),
        [Glyph.Settings] = Lines("M4 7 H20 M4 17 H20") + "<circle cx=\"9\" cy=\"7\" r=\"3\" fill=\"#fff\"/><circle cx=\"15\" cy=\"17\" r=\"3\" fill=\"#fff\"/>",
        [Glyph.Save] = Lines("M12 3 V14 M7 9.5 L12 14.5 L17 9.5 M4 16 V20 H20 V16"),
        [Glyph.Restart] = Lines("M19 12 Q19 19 12 19 Q5 19 5 12 Q5 5 12 5 H17 M14 1.8 L17.4 5 L14 8.2"),
        [Glyph.Home] = Lines("M3 12 L12 4 L21 12 M6 10 V20 H18 V10"),
        [Glyph.Flag] = Lines("M6 21 V3") + Solid("M7 4 L19 7.5 L7 12 Z"),
        [Glyph.Follow] = "<circle cx=\"12\" cy=\"12\" r=\"3.4\" fill=\"#fff\"/>" + Lines("M3 8 V3 H8 M16 3 H21 V8 M21 16 V21 H16 M8 21 H3 V16"),
        [Glyph.Stand] = "<circle cx=\"12\" cy=\"4.5\" r=\"2.6\" fill=\"#fff\"/>" + Lines("M12 8 V15 M12 15 L9 21.5 M12 15 L15 21.5 M8 11 H16"),
        [Glyph.Crouch] = "<circle cx=\"13\" cy=\"6.5\" r=\"2.6\" fill=\"#fff\"/>" + Lines("M12 10 L9 15 L14 16 V21 M9 15 L5 17 V21 M12 11 L17 13"),
    };

    private static readonly Dictionary<Glyph, Texture2D> Made = [];

    public static Texture2D Of(Glyph glyph) => Made.TryGetValue(glyph, out var made) ? made : Made[glyph] = Svg(Drawn[glyph], 24, 24, 3);

    /// <summary>A drawing as a texture; shown at its own size it is <paramref name="scale"/> times as fine.</summary>
    public static ImageTexture Svg(string body, int width, int height, float scale)
    {
        var image = new Image();
        image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">{body}</svg>", scale == 1 ? 3 : scale);
        image.GenerateMipmaps();
        var texture = ImageTexture.CreateFromImage(image);
        if (scale == 1)
            texture.SetSizeOverride(new Vector2I(width, height));
        return texture;
    }

    public static Glyph For(MenuSlot slot) => slot switch
    {
        MenuSlot.Go => Glyph.Move,
        MenuSlot.Run => Glyph.Run,
        MenuSlot.Sneak => Glyph.Sneak,
        MenuSlot.Crawl => Glyph.Crawl,
        MenuSlot.AreaFire => Glyph.AreaFire,
        MenuSlot.TakePosition => Glyph.Position,
        MenuSlot.Mortar => Glyph.Mortar,
        MenuSlot.CutLine => Glyph.CutWire,
        MenuSlot.Fire => Glyph.Fire,
        MenuSlot.Assault => Glyph.Assault,
        MenuSlot.Search => Glyph.Search,
        MenuSlot.Carry or MenuSlot.HelpCarry => Glyph.Carry,
        MenuSlot.LayDown => Glyph.LayDown,
        MenuSlot.FirstAid => Glyph.FirstAid,
        MenuSlot.Select or MenuSlot.SelectSquad or MenuSlot.ClearSelection => Glyph.Squad,
        _ => Glyph.Attack,
    };

    public static Glyph For(FirePolicy? policy) => policy switch
    {
        FirePolicy.HoldFire => Glyph.FireHold,
        FirePolicy.ReturnFire => Glyph.FireReturn,
        _ => Glyph.FireFree,
    };
}
