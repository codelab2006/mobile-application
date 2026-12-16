shader_type canvas_item;

uniform sampler2D light_map : filter_linear, repeat_disable;
uniform vec4 map_rect;
#include "res://Shaders/TorchMask.gdshaderinc"

uniform sampler2D placed_lights : filter_linear, repeat_disable, hint_default_white;
uniform vec4 placed_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform float daylight;
uniform vec4 light_colors[3];
uniform vec3 hand_channel;

varying vec2 placed_uv;
varying vec2 light_uv;
varying vec3 available;
varying vec3 transmission;

void vertex() {
    vec2 world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
    torch_uv = (world_pos - torch_rect.xy) / torch_rect.zw;
    placed_uv = (world_pos - placed_rect.xy) / placed_rect.zw;
    light_uv = (world_pos - map_rect.xy) / map_rect.zw;
}

// 同色先合成强度，再按原始光色混合，避免密集的同色火把变白。
vec3 torch_color(vec3 remaining) {
    vec3 intensity = 2.0 * (1.0 - remaining) / (2.0 - remaining);
    vec3 remaining_color = vec3(1.0);
    for (int i = 0; i < 3; i++) {
        remaining_color *= 1.0 - light_colors[i].rgb * intensity[i];
    }
    return 1.0 - remaining_color;
}

void fragment() {
    float energy = texture(light_map, light_uv).r * daylight * daylight * 4.0;
    float ambient = pow(energy / (1.0 + energy), 1.0 / 2.2);
    available = COLOR.rgb * (1.0 - ambient);
    transmission = texture(placed_lights, placed_uv).rgb;
    COLOR.rgb = COLOR.rgb * ambient + available * torch_color(transmission);
}

// 手持光源只补上合成后的差值。独立手持时沿用原生灯光的采样结果。
void light() {
    vec3 hand = LIGHT_COLOR.rgb * LIGHT_ENERGY * torch_weight(torch_uv);
    vec3 extra = hand;
    if (transmission != vec3(1.0)) {
        vec3 intensity = hand_channel * max(hand.r, max(hand.g, hand.b));
        vec3 combined = transmission * (1.0 - torch_opacity(intensity));
        extra = torch_color(combined) - torch_color(transmission);
    }
    LIGHT = vec4(available * extra, LIGHT_COLOR.a);
}
