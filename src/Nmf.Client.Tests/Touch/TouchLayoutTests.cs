using Nmf.Client.Touch;

namespace Nmf.Client.Tests.Touch;

/// <summary>Spec 2026-12-25-touch-ui-tips-design §4: sizes, gaps and the safe area, on every size of screen the game is for.</summary>
public class TouchLayoutTests
{
    private static readonly TouchScreen[] Screens =
    [
        new(667, 375, 0, 0, 0, 0), new(844, 390, 47, 0, 47, 21), new(956, 440, 62, 0, 62, 21), new(1180, 820, 0, 24, 0, 20), new(1376, 1032, 0, 24, 0, 20),
    ];

    public static TheoryData<int, int> Cases()
    {
        var cases = new TheoryData<int, int>();
        for (int screen = 0; screen < Screens.Length; screen++)
            for (int squads = 1; squads <= 3; squads++)
                cases.Add(screen, squads);
        return cases;
    }

    private static void InSafeArea(TouchScreen s, UiRect r)
    {
        if (r.X < s.Left || r.Y < s.Top || r.Right > s.W - s.Right || r.Bottom > s.H - s.Bottom)
            Assert.Fail($"{r} is outside the safe area of {s}");
    }

    private static void Apart(IReadOnlyList<UiRect> rects, float gap)
    {
        for (int i = 0; i < rects.Count; i++)
            for (int j = i + 1; j < rects.Count; j++)
                if (rects[i].Grow(gap - 0.01f).Meets(rects[j]))
                    Assert.Fail($"{rects[i]} is within {gap} of {rects[j]}");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_battle_view_fits_with_buttons_big_enough(int screen, int squads)
    {
        var s = Screens[screen];
        var all = TouchLayout.Battle(s, squads);
        Assert.Equal(squads, all.Squads.Count);
        Assert.Equal(squads > 1, all.All is not null); // with one squad it is everybody
        foreach (var button in all.Buttons)
        {
            InSafeArea(s, button);
            Assert.True(button.W >= 48 && button.H >= (s.IsPad ? 56 : 48), $"{button} is too small");
        }
        InSafeArea(s, all.Objective);
        Assert.True(all.Objective.W >= 200);
        Apart([.. all.Buttons, all.Objective], 8);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_order_buttons_fit_wherever_the_finger_taps(int screen, int squads)
    {
        var s = Screens[screen];
        var bars = TouchLayout.Battle(s, squads);
        for (int buttons = 1; buttons <= 4; buttons++)
            foreach (bool more in new[] { false, true })
                for (float x = 0; x <= s.W; x += s.W / 24)
                    for (float y = 0; y <= s.H; y += s.H / 16)
                    {
                        var around = TouchLayout.Around(s, bars, x, y, buttons, more);
                        Assert.Equal(buttons + (more ? 1 : 0), around.Count);
                        foreach (var r in around)
                        {
                            InSafeArea(s, r);
                            Assert.True(r.W >= 48 && r.H >= 48);
                        }
                        Apart(around, 8);
                        Assert.DoesNotContain(around, r => bars.Buttons.Any(b => b.Meets(r)) || bars.Objective.Meets(r));
                        // The mark stays in sight, unless the bars themselves are on it.
                        var mark = new UiRect(x - 12, y - 12, 24, 24);
                        Assert.DoesNotContain(around, r => r.Meets(mark));
                    }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_modes_stand_one_over_the_other_at_the_right_edge(int screen, int squads)
    {
        var s = Screens[screen];
        var modes = TouchLayout.Battle(s, squads).Modes;
        Assert.Equal(TouchModes.All.Count, modes.Count);
        Assert.All(modes, r => Assert.Equal(s.Safe.Right, r.Right, 1));
        for (int i = 1; i < modes.Count; i++)
            Assert.True(modes[i].Y > modes[i - 1].Bottom);
        Assert.Equal(s.Safe.Bottom, modes[^1].Bottom, 1);
    }

    [Fact]
    public void The_order_buttons_keep_clear_of_a_tip()
    {
        foreach (var s in Screens)
        {
            var bars = TouchLayout.Battle(s, 2);
            float w = Math.Min(560, bars.Modes[0].X - TouchLayout.Gap - s.Safe.X);
            var note = new UiRect(s.Safe.X, bars.Objective.Bottom + TouchLayout.Gap, w, 62);
            for (float x = 0; x <= s.W; x += s.W / 12)
                for (float y = 0; y <= s.H; y += s.H / 8)
                    foreach (var r in TouchLayout.Around(s, bars, x, y, 4, more: true, note))
                    {
                        InSafeArea(s, r);
                        Assert.False(r.Meets(note), $"{s.W}×{s.H}: a tap at {x},{y} puts a button at {r} under the tip");
                    }
        }
    }

    [Fact]
    public void In_the_open_the_four_buttons_stand_round_the_target()
    {
        var s = Screens[1];
        var r = TouchLayout.Around(s, TouchLayout.Battle(s, 2), 422, 190, 4, more: true);
        Assert.True(r[0].Right <= r[1].X && r[0].Bottom <= 190 - 12 && r[1].Bottom <= 190 - 12); // two above, the default on the left
        Assert.True(r[2].Y >= 190 + 12 && r[3].Y >= 190 + 12); // two below
        Assert.Equal(422, (r[0].X + r[1].Right) / 2, 1);
        Assert.True(r[4].X >= r[1].Right); // "Lisää" beside them
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_list_of_more_orders_fits_and_scrolls_when_it_must(int screen, int squads)
    {
        var s = Screens[screen];
        var bars = TouchLayout.Battle(s, squads);
        foreach (int rows in new[] { 1, 4, 9 })
            foreach (var (x, y) in new[] { (0f, 0f), (s.W, s.H), (s.W / 2, s.H / 2), (s.W, 0f) })
            {
                var list = TouchLayout.List(s, x, y, rows);
                InSafeArea(s, list);
                Assert.True(list.W >= 200 && list.H >= Math.Min(rows, 4) * 48);
            }
        Assert.NotEmpty(bars.Buttons);
    }
}
