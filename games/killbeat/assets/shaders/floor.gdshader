shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.012, 0.006, 0.028);
uniform vec3 line_a : source_color = vec3(0.16, 0.95, 1.0);
uniform vec3 line_b : source_color = vec3(1.0, 0.18, 0.55);
uniform float cell = 2.6;
uniform float ring_step = 7.0;
uniform float beat = 0.0;
uniform float drop = 0.0;

varying vec3 wp;

void vertex() {
    wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float grid_line(vec2 p, float c) {
    vec2 q = p / c;
    vec2 w = fwidth(q) * 0.9;
    vec2 g = abs(fract(q - 0.5) - 0.5) / max(w, vec2(0.0001));
    return 1.0 - min(min(g.x, g.y), 1.0);
}

void fragment() {
    vec3 V = normalize(CAMERA_POSITION_WORLD - wp);
    float r = length(wp.xz);
    float g1 = grid_line(wp.xz, cell);
    float g2 = grid_line(wp.xz, cell * 5.0);
    float rg = abs(fract(r / ring_step - 0.5) - 0.5);
    float ring = 1.0 - smoothstep(0.0, fwidth(r / ring_step) * 1.4, rg);
    float ang = atan(wp.z, wp.x);
    float spoke = smoothstep(0.985, 1.0, abs(sin(ang * 12.0))) * step(0.5, fract(r / ring_step));

    float pulse = 0.75 + 0.45 * beat;
    vec3 col = mix(line_a, line_b, smoothstep(0.0, 26.0, r) * 0.45);
    float lines = g1 * 0.5 + g2 * 1.0 + ring * 0.75 + spoke * 0.22;
    vec3 emission = col * lines * pulse * 1.05;
    emission += line_b * (drop * 0.35 + beat * 0.2) * smoothstep(2.0, 14.0, r);

    ALBEDO = base_color;
    ROUGHNESS = 0.32;
    METALLIC = 0.55;
    EMISSION = emission;
    // fake reflection sheen toward the camera
    float fres = pow(1.0 - clamp(dot(V, vec3(0.0, 1.0, 0.0)), 0.0, 1.0), 4.0);
    EMISSION += col * fres * 0.12;
}
