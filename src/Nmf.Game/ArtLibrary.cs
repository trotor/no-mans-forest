using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Nmf.Client.Art;
using Nmf.Sim.Units;
using Side = Nmf.Sim.Units.Side;

namespace Nmf.Game;

/// <summary>Loads the generated (or hand-made) art from content/core/art at runtime.</summary>
public sealed class ArtLibrary
{
    /// <summary>Every decoration's strip is the kind's name in lower case (spruce.png, fern.png, …).</summary>
    private static readonly Dictionary<DecorationKind, string> ObjectFiles =
        Enum.GetValues<DecorationKind>().ToDictionary(k => k, k => k.ToString().ToLowerInvariant());

    private readonly Dictionary<Side, Texture2D> _soldiers = [];
    private readonly Dictionary<Side, Texture2D> _portraits = [];
    private readonly Dictionary<Side, Texture2D> _silhouettes = [];
    private readonly Dictionary<DecorationKind, Texture2D> _objects = [];

    private ArtLibrary()
    {
    }

    public SpriteSheet SoldierSheet { get; private set; } = null!;
    public ObjectCatalog Catalog { get; private set; } = null!;
    public Texture2D Shadow { get; private set; } = null!;
    public Texture2D Blood { get; private set; } = null!;
    public IReadOnlyList<Texture2D> TerrainTextures { get; private set; } = [];
    public IReadOnlyDictionary<DecorationKind, int> VariantCounts { get; private set; } = new Dictionary<DecorationKind, int>();

    public Texture2D Soldiers(Side side) => _soldiers[side];
    public Texture2D Portraits(Side side) => _portraits[side];

    /// <summary>The soldier sheet as a white silhouette, tinted in the team colour to draw a glow outline.</summary>
    public Texture2D Silhouettes(Side side) => _silhouettes[side];
    public Texture2D Object(DecorationKind kind) => _objects[kind];

    private readonly Dictionary<string, Texture2D> _props = [];
    private string _propFolder = "";
    private ObjectCatalog _propCatalog = null!;

    /// <summary>A thing the mission has set on the map, facing one of eight ways: its picture and how wide it is in the world. Read when first needed.</summary>
    public (Texture2D Strip, Rect2 Part, float World) Prop(string kind, int headingDeg, bool winter)
    {
        var info = _propCatalog.Objects[kind];
        string file = kind + (winter ? "_snow" : "");
        if (!_props.TryGetValue(file, out var strip))
            _props[file] = strip = Texture(Path.Combine(_propFolder, file + ".png"), info.Size * info.Count, info.Size);
        return (strip, new Rect2(headingDeg / 45 % info.Count * info.Size, 0, info.Size, info.Size), info.Size * Coords.PixelsPerCell / _propCatalog.PixelsPerMetre);
    }

    public bool HasProp(string kind) => _propCatalog.Objects.ContainsKey(kind);

    /// <summary>The side of one picture in its strip, in art pixels.</summary>
    public int ObjectSize(DecorationKind kind) => Catalog.Objects[ObjectFiles[kind]].Size;

    /// <summary>How many of the world's pixels one art pixel is.</summary>
    public float ObjectScale => Coords.PixelsPerCell / Catalog.PixelsPerMetre;

    /// <summary>The faces of our men side by side, for a page without the rest of the art.</summary>
    public static Texture2D Faces(string contentRoot) =>
        Texture(Path.Combine(contentRoot, "core", "art", "portraits", "finnish.png"), PortraitCount * PortraitSize, PortraitSize);

    /// <summary>One man's face.</summary>
    public AtlasTexture Portrait(Side side, int index) =>
        new() { Atlas = _portraits[side], Region = new Rect2(index % PortraitCount * PortraitSize, 0, PortraitSize, PortraitSize) };

    /// <summary>The outfits large, a row for each of <see cref="Nmf.Client.Outfits.All"/> with <see cref="ShownPoses"/> men in it.</summary>
    public static Texture2D OutfitShow(string contentRoot) =>
        Texture(Path.Combine(contentRoot, "core", "art", "soldiers", "outfits.png"), ShownPoses * ShownSize, Nmf.Client.Outfits.All.Count * ShownSize);

    public const int ShownSize = 288, ShownPoses = 3;

    /// <param name="outfit">What our men wear.</param>
    public static ArtLibrary Load(string contentRoot, string outfit)
    {
        string art = Path.Combine(contentRoot, "core", "art");
        var library = new ArtLibrary
        {
            SoldierSheet = ParseWithPath(Path.Combine(art, "soldiers", "sheet.json"), SpriteSheet.Parse),
            Catalog = ParseWithPath(Path.Combine(art, "objects", "objects.json"), ObjectCatalog.Parse),
            _propFolder = Path.Combine(art, "props"),
            _propCatalog = ParseWithPath(Path.Combine(art, "props", "props.json"), ObjectCatalog.Parse),
            Shadow = Texture(Path.Combine(art, "objects", "shadow.png")),
            TerrainTextures = TerrainArt.TextureNames.Select(n => Texture(Path.Combine(art, "terrain", n + ".png"))).ToList(),
        };
        foreach (var (side, faction) in new[] { (Side.Blue, "finnish"), (Side.Red, "soviet") })
        {
            var (sheetWidth, sheetHeight) = library.SoldierSheet.RequiredSize();
            library._soldiers[side] = Texture(Path.Combine(art, "soldiers", (side == Side.Blue ? outfit : faction) + ".png"), sheetWidth, sheetHeight);
            library._silhouettes[side] = Silhouette(library._soldiers[side]);
            library._portraits[side] = Texture(Path.Combine(art, "portraits", faction + ".png"), PortraitSize * PortraitCount, PortraitSize);
        }
        var counts = new Dictionary<DecorationKind, int>();
        foreach (var (kind, file) in ObjectFiles)
        {
            if (!library.Catalog.Objects.TryGetValue(file, out var info))
                throw new FormatException($"objects.json has no entry for '{file}'");
            library._objects[kind] = Texture(Path.Combine(art, "objects", file + ".png"), info.Size * info.Count, info.Size);
            counts[kind] = info.Count;
        }
        library.VariantCounts = counts;
        if (!library.Catalog.Objects.TryGetValue("blood", out var bloodInfo))
            throw new FormatException("objects.json has no entry for 'blood'");
        library.Blood = Texture(Path.Combine(art, "objects", "blood.png"), bloodInfo.Size * bloodInfo.Count, bloodInfo.Size);
        return library;
    }

    private static T ParseWithPath<T>(string path, System.Func<string, T> parse)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"art file not found: {path}", path);
        try
        {
            return parse(File.ReadAllText(path));
        }
        catch (FormatException ex)
        {
            throw new FormatException($"{path}: {ex.Message}", ex);
        }
    }

    public const int PortraitSize = 128;
    public const int PortraitCount = 8;

    private static Texture2D Silhouette(Texture2D sheet)
    {
        var image = sheet.GetImage();
        image.ClearMipmaps();
        image.Convert(Image.Format.Rgba8);
        var data = image.GetData();
        for (int i = 0; i < data.Length; i += 4)
        {
            data[i] = 255;
            data[i + 1] = 255;
            data[i + 2] = 255;
        }
        // Lightness and opacity only: a quarter of the sheet's memory.
        var white = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data);
        white.Convert(Image.Format.La8);
        white.GenerateMipmaps();
        return ImageTexture.CreateFromImage(white);
    }

    private static Texture2D Texture(string path, int minWidth = 1, int minHeight = 1)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"art file not found: {path}", path);
        var image = Image.LoadFromFile(path);
        if (image is null || image.IsEmpty())
            throw new IOException($"could not read image: {path}");
        ArtSize.Require(path, image.GetWidth(), image.GetHeight(), minWidth, minHeight);
        // Seen from far away the picture is shown at a fraction of its size: without the smaller ones made ready it would glitter.
        if (image.DetectAlpha() != Image.AlphaMode.None)
            image.FixAlphaEdges();
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
