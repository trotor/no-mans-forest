using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.World;

namespace Nmf.Sim.Tests.Mission;

/// <summary>Spec 2026-12-26-look-design §4: things a mission sets on its map give cover, hide and slow, and never shut anyone in.</summary>
public class PropGroundTests
{
    private static GridMap Forest()
    {
        var map = new GridMap(40, 40, ["none", "grass", "forest"]);
        for (int y = 0; y < 40; y++)
            for (int x = 0; x < 40; x++)
                map[new CellCoord(x, y)] = new CellData(120, 1500, 8, 25, 2, 30);
        return map;
    }

    private static readonly Vec2 Middle = new CellCoord(20, 20).CenterCm;

    [Fact]
    public void A_breastwork_stands_across_its_heading_in_a_clearing()
    {
        var map = Forest();
        var laid = PropGround.Lay(map, [new PropSpec("sandbags", Middle, 0)]);
        var kind = PropGround.Kinds["sandbags"];
        foreach (int x in new[] { 19, 20, 21 })
            Assert.Equal((kind.Cover, kind.HeightCm, (short)120), (laid[new CellCoord(x, 20)].LowCover, laid[new CellCoord(x, 20)].LowCoverHeightCm, laid[new CellCoord(x, 20)].GroundHeightCm));
        Assert.Equal(0, laid[new CellCoord(20, 22)].LowCover);
        Assert.Equal(1, laid[new CellCoord(20, 22)].TerrainId); // felled round it
        Assert.Equal(2, laid[new CellCoord(20, 28)].TerrainId);
        Assert.Equal(2, map[new CellCoord(20, 20)].TerrainId); // the map itself is as it was

        var turned = PropGround.Lay(map, [new PropSpec("sandbags", Middle, 90)]);
        Assert.Equal(kind.Cover, turned[new CellCoord(20, 21)].LowCover);
        Assert.Equal(0, turned[new CellCoord(22, 20)].LowCover);
    }

    [Fact]
    public void Nothing_is_impassable_and_neighbours_keep_their_ground()
    {
        var laid = PropGround.Lay(Forest(), PropGround.Kinds.Keys.Select((k, i) => new PropSpec(k, Middle + new Vec2(i * 150, 0), 45)).ToList());
        Assert.All(Enumerable.Range(0, 40), x => Assert.True(laid[new CellCoord(x, 20)].IsPassable));
        var two = PropGround.Lay(Forest(), [new PropSpec("crates", Middle, 0), new PropSpec("wire", Middle + new Vec2(0, 200), 0)]);
        Assert.Equal(PropGround.Kinds["crates"].Cover, two[new CellCoord(20, 20)].LowCover); // the wire's clearing left the crates
        Assert.Equal(250, two[new CellCoord(20, 22)].ExtraMoveCost);
    }

    [Fact]
    public void A_mission_without_things_plays_on_the_map_itself()
    {
        var map = Forest();
        Assert.Same(map, PropGround.Lay(map, []));
        Assert.Same(map, PropGround.Lay(map, [new PropSpec("plane_wreck", Middle, 80)]));
    }
}
