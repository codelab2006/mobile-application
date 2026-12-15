shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform float elevation;
uniform float visibility;

void fragment() {
    float radius = length(UV * 2.0 - 1.0);
    float d = radius * 6.0;
    float core = 1.0 - smoothstep(0.92, 1.08, d);
    float corona = exp(-max(d - 1.0, 0.0) * 2.4) * 0.22;
    float halo = exp(-d * d * 0.1) * 0.065;
    float glow = (corona + halo) * (1.0 - smoothstep(0.8, 1.0, radius));

    vec3 disk_color = mix(vec3(255, 180, 64), vec3(255, 238, 178), elevation) / 255.0;
    vec3 glow_color = mix(vec3(255, 190, 80), vec3(255, 230, 168), elevation) / 255.0;
    float alpha = core * visibility;
    // 预乘混合让日面遮挡天空，外围光晕只增加亮度。
    COLOR = vec4(disk_color * alpha + glow_color * glow * visibility * (1.0 - alpha), alpha);
}
