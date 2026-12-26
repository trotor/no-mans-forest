shader_type canvas_item;

// One texel per 1 m cell. R = terrain slot / 255 (0 grass, 1 forest, 2 swamp, 3 road, 4 water).
uniform sampler2D terrain_map : filter_nearest;
// One texel per cell. R = ground height / height_range_m (half float).
uniform sampler2D height_map : filter_linear;
uniform sampler2D tex_grass : filter_linear_mipmap, repeat_enable;
uniform sampler2D tex_forest : filter_linear_mipmap, repeat_enable;
uniform sampler2D tex_swamp : filter_linear_mipmap, repeat_enable;
uniform sampler2D tex_road : filter_linear_mipmap, repeat_enable;
uniform sampler2D tex_water : filter_linear_mipmap, repeat_enable;
uniform vec2 map_cells = vec2(128.0, 96.0);
uniform float texture_cells = 4.0;   // one 128 px texture tile covers 4 x 4 cells
uniform float edge_noise = 0.45;     // border wobble in cells
// One texel per cell (Relief): R = light, 0..1 of relief_darkest..relief_lightest; G = rise above the ground around,
// −1..1 as 0..1.
uniform sampler2D relief_map : filter_linear;
uniform float relief_darkest = 0.7;
uniform float relief_lightest = 1.3;
uniform float relief = 0.35;         // fine hillshade (hummocks, the rims of pits) per metre of rise over two cells
uniform float height_range_m = 3.0;  // metres that R = 1 stands for
// Winter (spec 2026-10-10-winter-design §5): 0 summer, 1 the ground under snow — thinner under the trees, trodden on the
// road, open water left as it is.
uniform float snow = 0.0;

float hash(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float value_noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash(i);
    float b = hash(i + vec2(1.0, 0.0));
    float c = hash(i + vec2(0.0, 1.0));
    float d = hash(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// The gradients are of the unbroken map: the patches below jump about in the texture, and the seams would show.
vec3 terrain_texel(int slot, vec2 uv, vec2 gx, vec2 gy) {
    if (slot == 1) return textureGrad(tex_forest, uv, gx, gy).rgb;
    if (slot == 2) return textureGrad(tex_swamp, uv, gx, gy).rgb;
    if (slot == 3) return textureGrad(tex_road, uv, gx, gy).rgb;
    if (slot == 4) return textureGrad(tex_water, uv, gx, gy).rgb;
    return textureGrad(tex_grass, uv, gx, gy).rgb;
}

// The tile laid anew in patches a few metres wide, each from its own corner, running softly into each other: the 4 m
// repeat no longer shows as a grid.
vec3 terrain_color(int slot, vec2 px, vec2 gx, vec2 gy) {
    float k = value_noise(px * 0.23 + 53.0) * 9.0;
    float i = floor(k);
    float f = smoothstep(0.3, 0.7, k - i);
    vec2 uv = px / texture_cells;
    vec3 a = terrain_texel(slot, uv + vec2(hash(vec2(i, 3.0)), hash(vec2(i, 8.0))), gx, gy);
    if (f <= 0.0) return a;
    vec3 b = terrain_texel(slot, uv + vec2(hash(vec2(i + 1.0, 3.0)), hash(vec2(i + 1.0, 8.0))), gx, gy);
    return mix(a, b, f);
}

// Open water: slow ripples and a glint of the sky here and there.
vec3 water_color(vec2 px, vec2 gx, vec2 gy) {
    float t = TIME * 0.35;
    vec2 q = px;
    float a = value_noise(q * vec2(1.1, 2.6) + vec2(t, t * 0.6));
    float b = value_noise(q * vec2(2.3, 4.9) - vec2(t * 0.8, t * 1.1) + 13.0);
    vec3 col = terrain_color(4, px + vec2(a - 0.5, b - 0.5) * 0.35, gx, gy);
    col *= 0.84 + 0.34 * a;
    return col + vec3(0.2, 0.25, 0.27) * smoothstep(0.62, 0.8, a * 0.55 + b * 0.5);
}

// The ground of one kind at a spot, with its patches and its snow.
vec3 ground_color(int slot, vec2 px, vec2 gx, vec2 gy) {
    vec3 col = slot == 4 ? water_color(px, gx, gy) : terrain_color(slot, px, gx, gy);
    // Large-scale brightness and tint.
    float macro = value_noise(px * 0.07) * 0.6 + value_noise(px * 0.19 + 7.0) * 0.4;
    col *= mix(vec3(0.86, 0.9, 0.84), vec3(1.1, 1.06, 1.0), macro);
    // Patches of their own: dry, yellowing grass in the meadows; moss and needle litter on the forest floor; wetter,
    // darker hollows on the bog. Map coordinates, so the patches stay where they are.
    float patch = value_noise(px * 0.09 + 31.0) * 0.7 + value_noise(px * 0.31 + 5.0) * 0.3;
    if (slot == 0) col *= mix(vec3(1.0), vec3(1.12, 1.06, 0.76), smoothstep(0.52, 0.78, patch));
    if (slot == 1) col *= mix(vec3(0.94, 1.08, 0.9), vec3(1.08, 0.97, 0.9), smoothstep(0.3, 0.7, patch));
    if (slot == 2) col *= mix(vec3(1.0), vec3(0.8, 0.88, 0.97), smoothstep(0.5, 0.76, patch));
    if (snow > 0.0 && slot != 4) {
        float drift = value_noise(px * 0.6 + 23.0) * 0.6 + value_noise(px * 2.7 + 9.0) * 0.4;
        // Long low ridges the wind has laid across the open, their lee sides blue.
        vec2 along = vec2(px.x * 0.8 + px.y * 0.6, px.y * 0.8 - px.x * 0.6);
        float ridge = value_noise(along * vec2(0.22, 1.15) + vec2(0.0, value_noise(px * 0.17) * 3.0));
        float open_ground = slot == 1 ? 0.35 : 1.0;
        vec3 snow_col = mix(vec3(0.72, 0.77, 0.86), vec3(0.82, 0.84, 0.88), drift);
        snow_col *= mix(vec3(1.0), mix(vec3(0.91, 0.94, 0.99), vec3(1.04, 1.03, 1.02), smoothstep(0.2, 0.75, ridge)), open_ground);
        float cover = slot == 1 ? mix(0.62, 0.9, drift) : slot == 3 ? 0.55 : mix(0.88, 1.0, drift);
        col = mix(col, snow_col, cover * snow);
        // A crystal catching the light now and then.
        float grain = hash(floor(px * 16.0));
        col += vec3(0.16) * step(0.993, grain) * (0.5 + 0.5 * sin(TIME * 1.7 + grain * 9000.0)) * open_ground;
    }
    return col;
}

int slot_at(vec2 cell) {
    return int(texture(terrain_map, clamp(cell, vec2(0.01), map_cells - 0.01) / map_cells).r * 255.0 + 0.5);
}

void fragment() {
    vec2 cell = UV * map_cells;
    vec2 px = cell;
    vec2 gx = dFdx(cell) / texture_cells, gy = dFdy(cell) / texture_cells;
    vec2 wobble = vec2(value_noise(px * 1.3), value_noise(px * 1.3 + 17.0)) - 0.5;
    vec2 wobble_fine = vec2(value_noise(px * 5.0 + 3.0), value_noise(px * 5.0 + 41.0)) - 0.5;
    vec2 lookup = px + (wobble + 0.35 * wobble_fine) * edge_noise * 2.0;
    // The four cells round the spot, each with its share: the ground with the most of it wins, and near an even match the
    // two run into each other in tufts.
    vec2 corner = floor(lookup - 0.5);
    vec2 f = lookup - 0.5 - corner;
    float share[5] = {0.0, 0.0, 0.0, 0.0, 0.0};
    share[slot_at(corner + vec2(0.5, 0.5))] += (1.0 - f.x) * (1.0 - f.y);
    share[slot_at(corner + vec2(1.5, 0.5))] += f.x * (1.0 - f.y);
    share[slot_at(corner + vec2(0.5, 1.5))] += (1.0 - f.x) * f.y;
    share[slot_at(corner + vec2(1.5, 1.5))] += f.x * f.y;
    int slot = 0, other = 0;
    float most = -1.0, next = -1.0;
    for (int s = 0; s < 5; s++) {
        if (share[s] > most) { next = most; other = slot; most = share[s]; slot = s; }
        else if (share[s] > next) { next = share[s]; other = s; }
    }
    vec3 col = ground_color(slot, px, gx, gy);
    float lead = most - max(next, 0.0);
    if (lead < 0.6 && next > 0.0) {
        bool shore = (slot == 4) != (other == 4);
        if (shore) {
            float lap = 0.5 + 0.5 * sin(TIME * 0.9 + value_noise(px * 0.8) * 9.0);
            float wet = 1.0 - smoothstep(0.0, 0.55, lead);
            col = slot == 4 ? mix(col, vec3(0.62, 0.68, 0.66), wet * (0.14 + 0.2 * lap)) : col * mix(vec3(1.0), snow > 0.5 ? vec3(0.8, 0.86, 0.94) : vec3(0.6, 0.62, 0.64), wet);
        } else {
            float tufts = value_noise(px * 9.0 + 71.0) * 0.6 + value_noise(px * 21.0 + 5.0) * 0.4;
            float into = 0.5 * (1.0 - smoothstep(0.0, 0.3, lead + (tufts - 0.5) * 0.7));
            if (into > 0.01) col = mix(col, ground_color(other, px, gx, gy), into);
        }
    }

    // Hillshade: light from the north-west.
    vec2 texel = 1.0 / map_cells;
    vec2 huv = px / map_cells;
    float hl = texture(height_map, huv - vec2(texel.x, 0.0)).r;
    float hr = texture(height_map, huv + vec2(texel.x, 0.0)).r;
    float hu = texture(height_map, huv - vec2(0.0, texel.y)).r;
    float hd = texture(height_map, huv + vec2(0.0, texel.y)).r;
    float k = relief * height_range_m;
    vec3 normal = normalize(vec3((hl - hr) * k, (hu - hd) * k, 1.0));
    vec3 light_dir = normalize(vec3(-0.55, -0.7, 0.9));
    float shade = clamp(dot(normal, light_dir) / dot(vec3(0.0, 0.0, 1.0), light_dir), 0.85, 1.15);
    // The landforms: sunlit slopes and knolls a little lighter and warmer, shaded slopes and hollows darker and cooler.
    vec2 rel = texture(relief_map, huv).rg;
    float lit = mix(relief_darkest, relief_lightest, rel.r);
    float rise = rel.g * 2.0 - 1.0;
    // Dry knolls and ridges: pale lichen and heather in patches between the pines. Damp hollows: dark moss.
    if ((slot == 0 || slot == 1) && snow < 0.5) {
        float lichen = smoothstep(0.1, 0.75, rise) * (0.55 + 0.45 * smoothstep(0.35, 0.65, value_noise(px * 0.35 + 11.0)));
        col = mix(col, col * vec3(1.32, 1.28, 1.05) + vec3(0.06, 0.06, 0.04), lichen * 0.75);
        col *= mix(vec3(1.0), vec3(0.78, 0.9, 0.82), smoothstep(0.1, 0.75, -rise));
    }
    vec3 warmth = mix(vec3(0.93, 0.97, 1.07), vec3(1.05, 1.0, 0.9), smoothstep(0.8, 1.2, lit));
    // Snow is bright as it is: the relief shows in its shadows, its sunny side must not burn out.
    if (snow > 0.5 && slot != 4) lit = mix(1.0, lit, lit > 1.0 ? 0.35 : 0.8);
    col *= shade * lit * warmth;
    COLOR = vec4(col, 1.0);
}
