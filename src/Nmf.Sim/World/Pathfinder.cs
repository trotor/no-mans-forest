using Nmf.Sim.Core;

namespace Nmf.Sim.World;

/// <summary>Deterministic 8-directional A* over map cells.</summary>
public static class Pathfinder
{
    /// <summary>Enough to cross a 1 km × 1 km map around obstacles.</summary>
    public const int MaxExpandedNodes = 1_000_000;

    // Search buffers reused between calls (per thread); a generation stamp marks which entries belong to this search.
    [ThreadStatic] private static int[]? _cost;
    [ThreadStatic] private static int[]? _parent;
    [ThreadStatic] private static int[]? _seen;
    [ThreadStatic] private static int[]? _closed;
    [ThreadStatic] private static int _generation;
    [ThreadStatic] private static PriorityQueue<int, (int F, int H, int Seq)>? _open;

    /// <summary>Lowest F, then lowest H, then first queued — written out to avoid the generic tuple comparer.</summary>
    private sealed class PriorityOrder : IComparer<(int F, int H, int Seq)>
    {
        public static readonly PriorityOrder Instance = new();
        public int Compare((int F, int H, int Seq) a, (int F, int H, int Seq) b) =>
            a.F != b.F ? (a.F < b.F ? -1 : 1) : a.H != b.H ? (a.H < b.H ? -1 : 1) : a.Seq.CompareTo(b.Seq);
    }

    private const int StraightCost = 100;
    private const int DiagonalCost = 141;

    private static readonly (int Dx, int Dy)[] Directions =
        [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    /// <summary>
    /// Waypoints from <paramref name="start"/> (excluded) to <paramref name="target"/> (last element),
    /// or null if the target is outside the map, impassable or unreachable.
    /// </summary>
    public static List<Vec2>? FindPath(GridMap map, Vec2 start, Vec2 target, int maxExpandedNodes = MaxExpandedNodes) =>
        FindPath(map, start, target, null, maxExpandedNodes);

    /// <summary>
    /// As <see cref="FindPath(GridMap, Vec2, Vec2, int)"/>, with an extra cost (≥ 0) for entering each cell (x, y): e.g. ground the
    /// enemy sees, so that a way round under cover is taken when there is one.
    /// </summary>
    public static List<Vec2>? FindPath(GridMap map, Vec2 start, Vec2 target, Func<int, int, int>? extraCost, int maxExpandedNodes = MaxExpandedNodes)
    {
        if (!map.Contains(start) || !map.Contains(target))
            return null;
        var startCell = start.ToCell();
        var goalCell = target.ToCell();
        if (!map[goalCell].IsPassable)
            return null;
        if (startCell == goalCell)
            return [target];

        int width = map.Width;
        int count = width * map.Height;
        if (_cost is null || _cost.Length < count)
        {
            _cost = new int[count];
            _parent = new int[count];
            _seen = new int[count];
            _closed = new int[count];
            _generation = 0;
        }
        if (++_generation == int.MaxValue)
        {
            Array.Clear(_seen!);
            Array.Clear(_closed!);
            _generation = 1;
        }
        int gen = _generation;
        var cost = _cost;
        var parent = _parent!;
        var seen = _seen!;
        var closed = _closed!;
        var open = _open ??= new PriorityQueue<int, (int F, int H, int Seq)>(PriorityOrder.Instance);
        open.Clear();

        int sequence = 0;
        int startIndex = startCell.Y * width + startCell.X;
        int goalIndex = goalCell.Y * width + goalCell.X;
        var cells = map.Cells;
        int height = map.Height;

        // On a big map, a target (or start) walled into a small pocket would make A* flood the whole map: find that out cheaply first.
        if (count > EnclosureCheckMinCells && maxExpandedNodes > EnclosureFloodLimit
            && (IsSmallPocketWithout(cells, width, height, goalIndex, startIndex) || IsSmallPocketWithout(cells, width, height, startIndex, goalIndex)))
            return null;

        cost[startIndex] = 0;
        parent[startIndex] = -1;
        seen[startIndex] = gen;
        int startH = Heuristic(startCell.X, startCell.Y, goalCell.X, goalCell.Y);
        open.Enqueue(startIndex, (startH, startH, sequence++));

        int expanded = 0;
        while (open.TryDequeue(out int current, out _))
        {
            if (closed[current] == gen)
                continue;
            if (current == goalIndex)
                return BuildWaypoints(map, parent, cost, current, width, start, target, extraCost);
            closed[current] = gen;
            if (++expanded > maxExpandedNodes)
                return null;

            int cx = current % width, cy = current / width;
            int currentCost = cost[current];
            for (int d = 0; d < Directions.Length; d++)
            {
                var (dx, dy) = Directions[d];
                int nx = cx + dx, ny = cy + dy;
                if ((uint)nx >= (uint)width || (uint)ny >= (uint)height)
                    continue;
                int nextIndex = ny * width + nx;
                ref readonly var next = ref cells[nextIndex];
                if (!next.IsPassable || closed[nextIndex] == gen)
                    continue;
                bool diagonal = dx != 0 && dy != 0;
                // No corner cutting: both orthogonal neighbours of a diagonal step must be passable.
                if (diagonal && (!cells[cy * width + nx].IsPassable || !cells[ny * width + cx].IsPassable))
                    continue;

                int step = (diagonal ? DiagonalCost : StraightCost) * next.MoveCostPct / 100;
                if (extraCost is not null)
                    step += extraCost(nx, ny);
                int tentative = currentCost + step;
                if (seen[nextIndex] == gen && tentative >= cost[nextIndex])
                    continue;

                seen[nextIndex] = gen;
                cost[nextIndex] = tentative;
                parent[nextIndex] = current;
                int h = Heuristic(nx, ny, goalCell.X, goalCell.Y);
                open.Enqueue(nextIndex, (tentative + h, h, sequence++));
            }
        }
        return null;
    }

    /// <summary>
    /// Whether a path exists, answered from connected regions of the map (A*'s moves) instead of a search.
    /// The regions are cached per map and rebuilt when its passability changes.
    /// </summary>
    public static bool Reachable(GridMap map, Vec2 from, Vec2 to)
    {
        if (!map.Contains(from) || !map.Contains(to))
            return false;
        var a = from.ToCell();
        var b = to.ToCell();
        if (!map[b].IsPassable)
            return false;
        if (a == b)
            return true;
        var labels = Regions.For(map);
        int la = labels[a.Y * map.Width + a.X], lb = labels[b.Y * map.Width + b.X];
        return la != 0 && la == lb;
    }

    /// <summary>
    /// <see cref="Reachable"/> from one place to many: the regions are looked up once (checking the cache costs a pass over
    /// the whole map), so a planner can test thousands of cells.
    /// </summary>
    public static Func<Vec2, bool> ReachableFrom(GridMap map, Vec2 from)
    {
        if (!map.Contains(from))
            return _ => false;
        var labels = Regions.For(map);
        var a = from.ToCell();
        int la = labels[a.Y * map.Width + a.X];
        return to =>
        {
            if (!map.Contains(to))
                return false;
            var b = to.ToCell();
            if (!map[b].IsPassable)
                return false;
            return b == a || (la != 0 && labels[b.Y * map.Width + b.X] == la);
        };
    }

    /// <summary>Region labels per map (0 = impassable), with a fingerprint of the passable cells to notice edits.</summary>
    private static class Regions
    {
        private sealed class Entry
        {
            public ulong Fingerprint;
            public int[] Labels = [];
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GridMap, Entry> Cache = new();

        public static int[] For(GridMap map)
        {
            var cells = map.Cells;
            ulong fingerprint = 14695981039346656037UL;
            for (int i = 0; i < cells.Length; i++)
                if (!cells[i].IsPassable)
                    fingerprint = (fingerprint ^ (ulong)i) * 1099511628211UL;
            lock (Cache)
            {
                var entry = Cache.GetOrCreateValue(map);
                if (entry.Labels.Length != cells.Length || entry.Fingerprint != fingerprint)
                {
                    entry.Labels = Label(cells, map.Width, map.Height);
                    entry.Fingerprint = fingerprint;
                }
                return entry.Labels;
            }
        }

        private static int[] Label(ReadOnlySpan<CellData> cells, int width, int height)
        {
            var labels = new int[cells.Length];
            var queue = new Queue<int>();
            int next = 0;
            for (int start = 0; start < cells.Length; start++)
            {
                if (labels[start] != 0 || !cells[start].IsPassable)
                    continue;
                labels[start] = ++next;
                queue.Enqueue(start);
                while (queue.TryDequeue(out int current))
                {
                    int cx = current % width, cy = current / width;
                    foreach (var (dx, dy) in Directions)
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if ((uint)nx >= (uint)width || (uint)ny >= (uint)height)
                            continue;
                        int n = ny * width + nx;
                        if (labels[n] != 0 || !cells[n].IsPassable)
                            continue;
                        if (dx != 0 && dy != 0 && (!cells[cy * width + nx].IsPassable || !cells[ny * width + cx].IsPassable))
                            continue;
                        labels[n] = next;
                        queue.Enqueue(n);
                    }
                }
            }
            return labels;
        }
    }

    private const int EnclosureCheckMinCells = 200_000;
    private const int EnclosureFloodLimit = 20_000;
    [ThreadStatic] private static int[]? _flood;
    [ThreadStatic] private static int _floodGeneration;
    [ThreadStatic] private static Queue<int>? _floodQueue;

    /// <summary>
    /// Flood-fills from <paramref name="from"/> with A*'s moves, at most <see cref="EnclosureFloodLimit"/> cells:
    /// true when the whole reachable pocket is smaller than that and does not contain <paramref name="other"/>.
    /// </summary>
    private static bool IsSmallPocketWithout(ReadOnlySpan<CellData> cells, int width, int height, int from, int other)
    {
        if (_flood is null || _flood.Length < cells.Length)
        {
            _flood = new int[cells.Length];
            _floodGeneration = 0;
        }
        if (++_floodGeneration == int.MaxValue)
        {
            Array.Clear(_flood);
            _floodGeneration = 1;
        }
        int gen = _floodGeneration;
        var flood = _flood;
        var queue = _floodQueue ??= new Queue<int>();
        queue.Clear();
        queue.Enqueue(from);
        flood[from] = gen;
        int visited = 0;
        while (queue.TryDequeue(out int current))
        {
            if (current == other || ++visited > EnclosureFloodLimit)
                return false;
            int cx = current % width, cy = current / width;
            foreach (var (dx, dy) in Directions)
            {
                int nx = cx + dx, ny = cy + dy;
                if ((uint)nx >= (uint)width || (uint)ny >= (uint)height)
                    continue;
                int nextIndex = ny * width + nx;
                if (flood[nextIndex] == gen || !cells[nextIndex].IsPassable)
                    continue;
                if (dx != 0 && dy != 0 && (!cells[cy * width + nx].IsPassable || !cells[ny * width + cx].IsPassable))
                    continue;
                flood[nextIndex] = gen;
                queue.Enqueue(nextIndex);
            }
        }
        return true;
    }

    /// <summary>Weighted octile distance (see <see cref="HeuristicWeightPct"/>).</summary>
    private static int Heuristic(int ax, int ay, int bx, int by)
    {
        int dx = Math.Abs(ax - bx), dy = Math.Abs(ay - by);
        int diagonal = Math.Min(dx, dy);
        return (diagonal * DiagonalCost + (Math.Max(dx, dy) - diagonal) * StraightCost) * HeuristicWeightPct / 100;
    }

    /// <summary>
    /// The octile distance is weighted up to about the cost of forest: far fewer cells searched on big wooded maps,
    /// for paths at most this much longer than the shortest (in practice a few percent).
    /// </summary>
    private const int HeuristicWeightPct = 125;

    /// <summary>How much slower than the searched way a straight line may be and still be taken, percent.</summary>
    private const int StraightTolerancePct = 112;
    /// <summary>Room a man needs on both sides of his line, and how closely the line is looked at.</summary>
    private const int ShoulderCm = 30, LineStepCm = 20;

    /// <summary>
    /// The way as a man walks it (spec 2026-12-26-look-design §6): the search goes from cell to cell in eight directions, but a man
    /// goes straight to the farthest point of the way he can reach over open ground without losing time by it.
    /// </summary>
    private static List<Vec2> BuildWaypoints(GridMap map, int[] parent, int[] cost, int goalIndex, int width, Vec2 start, Vec2 target, Func<int, int, int>? extraCost)
    {
        var way = new List<int>();
        for (int i = goalIndex; i != -1; i = parent[i])
            way.Add(i);
        way.Reverse(); // way[0] is the start cell
        int last = way.Count - 1;
        Vec2 At(int i) => i == 0 ? start : i == last ? target : new CellCoord(way[i] % width, way[i] / width).CenterCm;

        var waypoints = new List<Vec2>();
        for (int from = 0; from < last;)
        {
            bool Straight(int to)
            {
                // Ground the way takes care to go round (the enemy looks there) is not to be cut across, not even its corner.
                int worst = 0;
                for (int i = from; extraCost is not null && i <= to; i++)
                    worst = Math.Max(worst, extraCost(way[i] % width, way[i] / width));
                return LineCost(map, At(from), At(to), extraCost, worst) is { } line
                    && line <= (cost[way[to]] - cost[way[from]]) * (long)StraightTolerancePct / 100;
            }
            // The farthest that can be reached straight: the end, or found by halving.
            int near = from + 1, far = last;
            if (far > near && !Straight(far))
            {
                while (far - near > 1)
                {
                    int middle = (near + far) / 2;
                    if (Straight(middle))
                        near = middle;
                    else
                        far = middle;
                }
                far = near;
            }
            waypoints.Add(At(far));
            from = far;
        }
        return waypoints;
    }

    /// <summary>What walking straight from <paramref name="a"/> to <paramref name="b"/> costs, in the search's own measure; null if something is in the way.</summary>
    private static long? LineCost(GridMap map, Vec2 a, Vec2 b, Func<int, int, int>? extraCost, int worst)
    {
        long dx = b.X - a.X, dy = b.Y - a.Y;
        long length = IntMath.Isqrt(dx * dx + dy * dy);
        if (length == 0)
            return 0;
        int steps = (int)Math.Max(1, length / LineStepCm);
        long sideX = -dy * ShoulderCm / length, sideY = dx * ShoulderCm / length, sum = 0;
        for (int i = 1; i <= steps; i++)
        {
            var p = new Vec2((int)(a.X + dx * i / steps), (int)(a.Y + dy * i / steps));
            var cell = p.ToCell();
            // The first steps may leave a blocked cell he stands in, and beside him it is enough not to be in a wall.
            var side = new Vec2((int)sideX, (int)sideY);
            if (!map[cell].IsPassable || Blocked(p + side) || Blocked(p - side))
                return null;
            sum += map[cell].MoveCostPct + (extraCost?.Invoke(cell.X, cell.Y) ?? 0);
        }
        return sum * length / steps / SimConstants.CentimetersPerCell;

        bool Blocked(Vec2 beside) => map.Contains(beside) && beside.ToCell() is var c
            && (!map[c].IsPassable || (extraCost is not null && extraCost(c.X, c.Y) > worst));
    }
}
