// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, blend_add, fog_disabled, shadows_disabled;

uniform vec3 eye;
uniform vec3 look;
uniform vec3 east;
uniform vec3 north;
uniform vec2 screen_size;
uniform float tangent;
uniform float scale_mpc;
uniform float slice;
uniform float reveal;
uniform int style;
uniform int shell;
uniform bool manual = false;
varying vec3 tint;
varying float strength;

void vertex() {
    vec3 p = INSTANCE_CUSTOM.xyz;
    vec3 d = p - eye;
    float depth = dot(d, look);
    float r = length(p);
    float density = smoothstep(0.06, 0.6, scale_mpc / max(.001, r));
    float brightness = fract(INSTANCE_CUSTOM.w);
    float warm = floor(INSTANCE_CUSTOM.w) / 255.0;
    float focal = .5 * screen_size.y / tangent;
    vec2 center = vec2(dot(d, east), dot(d, north)) * focal / max(.0001, depth);
    float pixels = focal * (shell == 0 ? .010 : .014) / max(depth,.001);
    float base_size = shell == 0 ? 1.15 : (shell == 1 ? 1.55 : .86);
    float size = clamp(pixels * (.25 + 1.65 * brightness), base_size, 15.0);
    float distant = smoothstep(5.0, 40.0, scale_mpc);
    float thin = 1.0 - smoothstep(.055, .125, abs(p.z) / max(.01, r));
    float weight = mix(1.0, mix(.012, 1.0, thin), slice);
    // Reveal the near-equatorial ridges in both caps at the final stop.
    float web = smoothstep(450.0, 865.0, scale_mpc);
    // The survey has a denser equatorial sample. Compensate outside the slice view.
    if (shell == 2 && abs(p.z) < r * .10453 && p.x < 0.0 && r > 211.0 && r < 460.0) {
        float a = degrees(atan(p.y, p.x));
        if (a > 125.0 || a < -115.0) weight *= mix(.20, 1.0, slice * (1.0 - .88 * web));
    }
    if (style == 0) weight = 1.0;
    if (shell == 0) weight *= 1.0 - .88 * distant;
    if (shell == 1) weight *= 1.3 - 1.23 * smoothstep(70.0, 280.0, scale_mpc);
    float signal = (.35 + .8 * brightness) * density * reveal * weight;
    if (shell == 2) signal *= mix(.63, .93, slice) * (1.0 + .62 * web);
    if (style == 0) signal *= .62;
    if (style == 2) signal *= .84;
    // A free view looks through the entire survey instead of a narrow slice.
    // Fade distant, overlapping populations without discarding either cap.
    if (manual) {
        if (shell == 2) signal *= mix(.64,.26,web);
        if (shell == 1) signal *= .88;
        float close_up = 1.0 - smoothstep(.06,.32,depth);
        size = mix(size, min(pixels * .6, 105.), close_up);
    }
    strength = signal;
    tint = mix(vec3(.24,.56,1.0), vec3(1.0,.62,.27), smoothstep(.26,.9,warm));
    if (style == 2) tint = mix(vec3(.28,.65,.95),vec3(1.0,.58,.21),
        smoothstep(.045,.065,r/4280.0)*(1.0-smoothstep(.082,.1,r/4280.0))*thin);
    if (style == 1 && shell == 1) tint = mix(vec3(.32,.54,.97), vec3(1.,.75,.51), brightness);
    float radius = size * (style == 1 ? 5.2 : 2.7);
    vec2 clip_xy = (center + VERTEX.xy * 2.0 * radius) * 2.0 / screen_size;
    // SubViewport projection may invert Y for a render texture. Match the camera
    // projection used for the scene and the projected canvas landmarks.
    clip_xy.y *= sign(PROJECTION_MATRIX[1][1]);
    POSITION = depth > .00001 && signal > .001 ? vec4(clip_xy, .5, 1.0) : vec4(3.0,3.0,.5,1.0);
}

void fragment() {
    vec2 q = UV * 2.0 - 1.0;
    float r2 = dot(q,q);
    if (r2 > 1.0) discard;
    float core = exp(-r2 * (style == 1 ? 52.0 : 17.0));
    float glow = style == 1 ? .145 * exp(-r2 * 4.8) : 0.0;
    ALBEDO = tint * (core + glow) + vec3(.34,.32,.28) * core * core;
    ALPHA = clamp(strength,0.0,1.0);
}
