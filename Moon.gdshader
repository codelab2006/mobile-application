shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform float elevation;
uniform float visibility;

float basin(vec2 p, vec2 center, vec2 size) {
    vec2 offset = (p - center) / size;
    return exp(-dot(offset, offset) * 2.0);
}

float crater(vec2 p, vec2 center, float size) {
    float d = length(p - center) / size;
    float bowl = 1.0 - smoothstep(0.35, 1.0, d);
    float rim = smoothstep(0.75, 0.95, d) * (1.0 - smoothstep(0.95, 1.25, d));
    return rim * 0.025 - bowl * 0.05;
}

void fragment() {
    vec2 p = (UV * 2.0 - 1.0) * 8.0;
    float r = length(p);
    float edge = max(fwidth(r), 0.015);
    float disk = 1.0 - smoothstep(1.0 - edge, 1.0 + edge, r);

    float seas = basin(p, vec2(-0.30, -0.24), vec2(0.48, 0.40)) * 0.14;
    seas += basin(p, vec2(0.24, -0.36), vec2(0.33, 0.30)) * 0.12;
    seas += basin(p, vec2(-0.34, 0.25), vec2(0.30, 0.38)) * 0.10;
    seas += basin(p, vec2(0.32, 0.22), vec2(0.36, 0.25)) * 0.08;
    float pits = crater(p, vec2(0.26, 0.48), 0.16);
    pits += crater(p, vec2(-0.52, -0.04), 0.12);
    pits += crater(p, vec2(0.46, -0.12), 0.10);
    float limb = 0.88 + 0.12 * sqrt(max(0.0, 1.0 - r * r));
    float surface = clamp(limb - seas + pits, 0.0, 1.0);

    float glow = exp(-max(r - 1.0, 0.0) * 3.0) * 0.035 + exp(-r * r * 0.65) * 0.012;
    glow *= 1.0 - smoothstep(0.75, 1.0, r / 8.0);
    float scatter = exp(-r * r * 0.05625) * 0.22 * (1.0 - smoothstep(0.7, 1.0, r / 8.0));

    vec3 disk_color = mix(vec3(224, 208, 176), vec3(210, 220, 232), elevation) / 255.0;
    vec3 glow_color = mix(vec3(218, 205, 178), vec3(190, 205, 226), elevation) / 255.0;
    vec3 scatter_color = mix(vec3(176, 160, 132), vec3(135, 154, 180), elevation) / 255.0;
    float alpha = disk * visibility;
    vec3 halo = glow_color * glow + scatter_color * scatter;
    COLOR = vec4(disk_color * surface * alpha + halo * visibility * (1.0 - alpha), alpha);
}
