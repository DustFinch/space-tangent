// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 volume_eye;
uniform int shape = 0;
uniform int samples = 64;
uniform float radius_scene = 1.0;
uniform float clip_near = 0.02;
uniform float clip_far = 12000.0;
varying vec3 local_point;
varying vec3 view_point;

float hash_cloud(vec3 p) {
    p = fract(p * 0.1031); p += dot(p, p.yzx + vec3(33.33));
    return fract((p.x + p.y) * p.z);
}
float cloud_noise(vec3 p) {
    vec3 c = floor(p); vec3 f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash_cloud(c), hash_cloud(c + vec3(1,0,0)), f.x), mix(hash_cloud(c + vec3(0,1,0)), hash_cloud(c + vec3(1,1,0)), f.x), f.y),
        mix(mix(hash_cloud(c + vec3(0,0,1)), hash_cloud(c + vec3(1,0,1)), f.x), mix(hash_cloud(c + vec3(0,1,1)), hash_cloud(c + vec3(1,1,1)), f.x), f.y), f.z);
}
vec4 source_at(vec3 p) {
    float r = length(p.xy);
    float large = cloud_noise(p * 7.0 + vec3(2.7));
    float detail = cloud_noise(p * 28.0);
    float ripple = (large - 0.5) * 0.045;
    float shell;
    float red;
    if (shape == 0) {
        float torus = length(vec2(r - 0.53 - ripple, p.z * 1.2));
        shell = exp(-pow(torus / 0.115, 2.0));
        shell += 0.12 * exp(-pow((length(p / vec3(0.66,0.66,0.85)) - 0.75) / 0.1, 2.0));
        red = smoothstep(0.49, 0.67, r);
    } else if (shape == 1) {
        float lobes = length(p / vec3(0.42, 0.42, 0.85));
        shell = exp(-pow((lobes - 0.81 - ripple) / 0.12, 2.0)) * (0.25 + 0.75 * smoothstep(0.03, 0.25, abs(p.z)));
        shell += 0.35 * exp(-pow((r - 0.28) / 0.08, 2.0) - pow(p.z / 0.14, 2.0));
        red = smoothstep(0.28, 0.43, r) * 0.8 + smoothstep(0.55, 0.8, abs(p.z)) * 0.4;
    } else {
        float radius = length(p / vec3(0.9,0.7,1.0));
        shell = exp(-pow((radius - 0.7 - ripple) / 0.10, 2.0));
        red = smoothstep(0.60, 0.78, radius);
    }
    float fade = 1.0 - smoothstep(0.88, 1.0, length(p));
    float knots = 0.55 + 0.65 * large + 0.55 * detail;
    float density = shell * knots * fade;
    vec3 color = mix(vec3(0.035,0.85,1.0), vec3(1.0,0.055,0.12), clamp(red,0.0,1.0));
    color += vec3(0.18,0.015,0.25) * smoothstep(0.65,0.95,large);
    return vec4(color * density * 3.2, density * 2.8);
}
void vertex() {
    local_point = VERTEX;
    view_point = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
    vec3 ray = normalize(local_point - volume_eye);
    float b = dot(volume_eye, ray);
    float discriminant = b*b - dot(volume_eye, volume_eye) + 1.0;
    if (discriminant <= 0.0) discard;
    float near = max(0.0, -b - sqrt(discriminant));
    float far = -b + sqrt(discriminant);
    // Clip the light column at the opaque scene surface, including an object inside the gas.
    float depth = textureLod(depth_texture, SCREEN_UV, 0.0).r;
    if (depth > 0.0) {
        float view_depth = clip_near * clip_far / (clip_near + (clip_far - clip_near) * depth);
        float surface_distance = view_depth / max(0.00001, -normalize(view_point).z) / radius_scene;
        far = min(far, surface_distance);
    }
    if (far <= near) discard;
    int count = clamp(samples,32,96);
    float width = (far-near)/float(count);
    vec3 light = vec3(0.0);
    float transmission = 1.0;
    for (int step=0; step<96; step++) {
        if (step>=count || transmission<0.003) break;
        vec3 p = volume_eye + ray * (near + (float(step)+0.5)*width);
        vec4 source = source_at(p);
        float absorbed = 1.0-exp(-source.a*width);
        light += transmission * source.rgb / max(source.a,0.00001) * absorbed;
        transmission *= 1.0-absorbed;
    }
    float opacity = 1.0-transmission;
    if (opacity < 0.0001) discard;
    ALBEDO = light / max(opacity,0.0001);
    ALPHA = opacity;
}
