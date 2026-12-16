shader_type canvas_item;

uniform sampler2D light_map : filter_linear, repeat_disable;
uniform vec4 map_rect;
#include "res://Shaders/TorchMask.gdshaderinc"

uniform sampler2D placed_lights : filter_linear, repeat_disable, hint_default_white;
uniform vec4 placed_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform float daylight;
uniform sampler2D light_colors : filter_nearest, repeat_disable;
uniform int hand_index = -1;

varying vec2 placed_uv;
varying vec2 light_uv;
varying vec3 available;
varying vec3 other_remaining;
varying float hand_remaining;
varying vec3 hand_color;

void vertex() {
    vec2 world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
    torch_uv = (world_pos - torch_rect.xy) / torch_rect.zw;
    placed_uv = (world_pos - placed_rect.xy) / placed_rect.zw;
    light_uv = (world_pos - map_rect.xy) / map_rect.zw;
}

float intensity(float remaining) {
    return 2.0 * (1.0 - remaining) / (2.0 - remaining);
}

void fragment() {
    float energy = texture(light_map, light_uv).r * daylight * daylight * 4.0;
    float ambient = pow(energy / (1.0 + energy), 1.0 / 2.2);
    available = COLOR.rgb * (1.0 - ambient);

    int count = textureSize(light_colors, 0).x;
    int pages = (count + 2) / 3;
    other_remaining = vec3(1.0);
    hand_remaining = 1.0;
    hand_color = vec3(0.0);
    // 同色先合成强度，只有手持光对应的通道需要在 light() 中再次计算。
    vec2 uv = clamp(placed_uv, 0.5 / placed_rect.zw, 1.0 - 0.5 / placed_rect.zw);
    for (int page = 0; page < pages; page++) {
        vec3 remaining = texture(placed_lights, vec2(uv.x, (uv.y + float(page)) / float(pages))).rgb;
        for (int j = 0; j < 3; j++) {
            int i = page * 3 + j;
            if (i >= count) {
                break;
            }
            vec3 color = texelFetch(light_colors, ivec2(i, 0), 0).rgb;
            if (i == hand_index) {
                hand_remaining = remaining[j];
                hand_color = color;
            } else {
                other_remaining *= 1.0 - color * intensity(remaining[j]);
            }
        }
    }
    vec3 unlit = other_remaining * (1.0 - hand_color * intensity(hand_remaining));
    COLOR.rgb = COLOR.rgb * ambient + available * (1.0 - unlit);
}

void light() {
    vec3 hand = LIGHT_COLOR.rgb * LIGHT_ENERGY * torch_weight(torch_uv);
    float peak = max(hand_color.r, max(hand_color.g, hand_color.b));
    float strength = max(hand.r, max(hand.g, hand.b)) / max(peak, 0.000001);
    float combined = hand_remaining * (1.0 - torch_opacity(vec3(strength)).r);
    float extra = intensity(combined) - intensity(hand_remaining);
    LIGHT = vec4(available * other_remaining * hand_color * extra, LIGHT_COLOR.a);
}
