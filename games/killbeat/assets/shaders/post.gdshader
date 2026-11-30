shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float beat = 0.0;
uniform float hurt = 0.0;
uniform float drop = 0.0;
uniform float flash = 0.0;
uniform float speed = 0.0;
uniform float aberration = 1.0;
uniform float time_s = 0.0;

float hash(vec2 p) {
    return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

void fragment() {
    vec2 uv = SCREEN_UV;
    vec2 c = uv - 0.5;
    float ca = (0.0011 + speed * 0.0019 + drop * 0.0016) * aberration;
    vec3 col;
    col.r = texture(screen_tex, uv + c * ca * 2.2).r;
    col.g = texture(screen_tex, uv).g;
    col.b = texture(screen_tex, uv - c * ca * 2.2).b;

    float vig = smoothstep(0.95, 0.28, length(c) * 1.28);
    col *= mix(0.72, 1.0, vig);

    col *= 0.955 + 0.045 * sin(uv.y * 1400.0);

    float n = hash(uv * vec2(1920.0, 1080.0) + fract(time_s) * 431.0);
    col += (n - 0.5) * 0.03;

    // dash speed streaks near the edges
    float ang = atan(c.y, c.x);
    float lines = smoothstep(0.9, 1.0, abs(sin(ang * 46.0 + time_s * 2.0)));
    lines *= smoothstep(0.22, 0.62, length(c)) * speed;
    col += vec3(0.55, 0.95, 1.0) * lines * 0.06;

    float lum = dot(col, vec3(0.299, 0.587, 0.114));
    vec3 frozen = vec3(lum * 0.5, lum * 0.32, lum * 0.72);
    frozen += vec3(0.16, 0.0, 0.1) * (0.5 + 0.5 * sin(time_s * 9.0));
    col = mix(col, frozen, drop);
    col += vec3(0.02, 0.0, 0.05) * drop;

    col = mix(col, vec3(0.55, 0.02, 0.05) + col * 0.35, clamp(hurt, 0.0, 1.0) * 0.65 * (0.4 + 0.6 * vig));
    col += vec3(0.05, 0.0, 0.09) * beat;
    col += flash;

    COLOR = vec4(col, 1.0);
}
