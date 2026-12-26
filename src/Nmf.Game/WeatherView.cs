using Godot;
using Nmf.Client.Effects;

namespace Nmf.Game;

/// <summary>
/// Snow falling, or the thin mist of a summer dawn, over the battlefield and under the HUD (spec 2026-12-24-graphics-design
/// §4). Looks only: thin enough that every man shows through.
/// </summary>
public partial class WeatherView : Node2D
{
    private ShaderMaterial _material = null!;

    public Weather Weather { get; set; }
    public Vector2 WorldSize { get; set; }

    private const string Noise = """
        shader_type canvas_item;
        uniform vec2 world_size = vec2(16000.0);
        uniform float zoom = 1.0;
        float hash(vec2 p) {
            p = fract(p * vec2(0.1031, 0.1030));
            p += dot(p, p.yx + 33.33);
            return fract((p.x + p.y) * p.x * 7.13);
        }
        """;

    /// <summary>Three depths of flakes, each a grid with one flake a square, the same size on the screen at any zoom.</summary>
    private const string SnowCode = """
        void fragment() {
            vec2 p = UV * world_size * zoom;
            float flakes = 0.0;
            for (int i = 0; i < 3; i++) {
                float depth = float(i);
                float square = 74.0 - depth * 17.0;
                vec2 q = p + vec2(sin(TIME * 0.35 + depth) * 14.0 - TIME * (15.0 - depth * 3.0), -TIME * (52.0 - depth * 13.0));
                vec2 c = floor(q / square);
                float h = hash(c + depth * 57.0), g = hash(c.yx + 11.0 + depth * 31.0);
                vec2 at = vec2(0.2 + 0.6 * h, 0.2 + 0.6 * g) * square + vec2(sin(TIME * 1.1 + h * 40.0) * 5.0, 0.0);
                float r = 2.3 - depth * 0.5;
                flakes = max(flakes, (1.0 - smoothstep(r * 0.4, r, distance(q - c * square, at))) * (0.8 - depth * 0.18));
            }
            COLOR = vec4(0.97, 0.98, 1.0, flakes);
        }
        """;

    /// <summary>Banks of mist some tens of metres wide, sliding slowly downwind.</summary>
    private const string MistCode = """
        uniform float fog = 0.0;
        float soft(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
        }
        void fragment() {
            vec2 p = UV * world_size / 32.0;
            float t = TIME * 0.5;
            float bank = soft(p * 0.021 - vec2(t * 0.02, 0.0)) * 0.55 + soft(p * 0.06 - vec2(t * 0.045, -t * 0.01)) * 0.3 + soft(p * 0.17 - vec2(t * 0.08, 0.0)) * 0.15;
            COLOR = vec4(0.86, 0.88, 0.85, mix(smoothstep(0.42, 0.85, bank) * 0.2, 0.2 + smoothstep(0.3, 0.8, bank) * 0.3, fog));
        }
        """;

    public override void _Ready()
    {
        if (Weather == Weather.Clear)
        {
            SetProcess(false);
            return;
        }
        _material = new ShaderMaterial { Shader = new Shader { Code = Noise + "\n" + (Weather == Weather.Snowfall ? SnowCode : MistCode) } };
        _material.SetShaderParameter("world_size", WorldSize);
        _material.SetShaderParameter("fog", Weather == Weather.Fog ? 1f : 0f);
        AddChild(new ColorRect { Size = WorldSize, Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore });
    }

    public override void _Process(double delta) => _material.SetShaderParameter("zoom", GetCanvasTransform().Scale.X);
}
