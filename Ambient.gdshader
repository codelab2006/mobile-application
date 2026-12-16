shader_type canvas_item;

uniform sampler2D light_map : filter_linear, repeat_disable;
uniform vec4 map_rect;
uniform sampler2D torch_mask : filter_linear, repeat_disable;
uniform vec4 torch_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform float daylight;

varying vec2 torch_uv;
varying vec2 light_uv;
varying vec3 albedo;

void vertex() {
    vec2 world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
    torch_uv = (world_pos - torch_rect.xy) / torch_rect.zw;
    light_uv = (world_pos - map_rect.xy) / map_rect.zw;
}

void fragment() {
    albedo = COLOR.rgb;
    float energy = texture(light_map, light_uv).r * daylight * daylight * 4.0;
    COLOR.rgb *= pow(energy / (1.0 + energy), 1.0 / 2.2);
}

// 原生灯光在环境光之后叠加，保留夜间被环境光压暗前的纹理颜色。
void light() {
    // 双线性采样平滑墙角，未到达的格子不接收相邻格的漏光。
    ivec2 grid = textureSize(torch_mask, 0);
    ivec2 cell = clamp(ivec2(torch_uv * vec2(grid)), ivec2(0), grid - 1);
    float weight = texelFetch(torch_mask, cell, 0).r > 0.0 ? texture(torch_mask, torch_uv).r : 0.0;
    LIGHT = vec4((albedo - COLOR.rgb) * LIGHT_COLOR.rgb * LIGHT_ENERGY * weight, LIGHT_COLOR.a);
}
