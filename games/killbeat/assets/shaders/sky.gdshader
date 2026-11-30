shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, fog_disabled;

uniform vec3 top_color : source_color = vec3(0.008, 0.002, 0.02);
uniform vec3 horizon_color : source_color = vec3(0.04, 0.005, 0.075);
uniform vec3 glow_color : source_color = vec3(1.0, 0.12, 0.55);
uniform float beat = 0.0;
uniform float time_s = 0.0;

varying vec3 wdir;

float hash(vec2 p) {
    p = fract(p * vec2(443.897, 441.423));
    p += dot(p, p.yx + 19.19);
    return fract((p.x + p.y) * p.x);
}

void vertex() {
    wdir = normalize(VERTEX);
}

void fragment() {
    float h = clamp(wdir.y, -0.25, 1.0);
    vec3 col = mix(horizon_color, top_color, smoothstep(-0.02, 0.55, h));
    float band = exp(-abs(wdir.y) * 11.0);
    col += glow_color * band * (0.1 + 0.13 * beat);
    col += glow_color * 0.12 * exp(-abs(wdir.y - 0.02) * 70.0);

    vec2 uv = vec2(atan(wdir.z, wdir.x) * 1.6, asin(clamp(wdir.y, -1.0, 1.0)) * 12.0);
    vec2 cell = floor(uv * 40.0);
    float n = hash(cell);
    float twinkle = 0.5 + 0.5 * sin(time_s * 2.0 + n * 40.0);
    float star = step(0.992, n) * smoothstep(-0.02, 0.35, wdir.y) * twinkle;
    col += vec3(0.75, 0.9, 1.0) * star * (0.5 + 0.35 * beat);

    ALBEDO = col;
}
