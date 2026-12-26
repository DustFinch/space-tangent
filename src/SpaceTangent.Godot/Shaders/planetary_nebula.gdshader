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

uniform sampler3D noise_map : filter_linear, repeat_enable;
uniform float pixel_angle;

float bell(float x) { return exp(-x*x); }
vec4 lattice(vec3 p) { return textureLod(noise_map, p / 64.0, 0.0) - 0.5; }

// Turbulence lives in object space. Its high frequencies do not move with the eye.
vec4 weather(vec3 p) {
    vec4 warp = lattice(p * 4.5 + 13.41);
    vec3 q = p + 0.105 * warp.xyz;
    vec4 n = 0.56 * warp + 0.49 * lattice(q.yzx * 10.1);
    n += 0.32 * lattice(q.zxy * 22.7 + n.xyz);
    n += 0.22 * lattice(q * 46.5 - n.yzw);
    if (samples >= 64) n += 0.16 * lattice(q.yxz * 99.3 + n.zxy);
    if (samples >= 96) n += 0.105 * lattice(q.zyx * 192.3);
    return n;
}

// RGB is radiance per unit length. The fourth channel is total extinction.
vec4 planetary(vec3 p, vec4 n) {
    vec3 q = p + n.xyz * 0.073;
    float r = length(q.xy);
    float d = length(q);
    float rim;
    float gas;
    float knots;
    if (shape == 0) {
        float ellipse = length(q.xy * vec2(0.90, 1.08));
        float tube = length(vec2(ellipse - 0.55, q.z * 0.76));
        float skin = length(q / vec3(0.69,0.59,0.78));
        gas = 0.55 * bell(tube / 0.128) + 0.62 * bell((tube - 0.097) / 0.039);
        gas += 0.24 * bell((skin - 0.88) / 0.089) + 0.085 * bell(d * 2.4);
        gas += 0.085 * bell((skin - 1.19) / 0.078);
        rim = smoothstep(0.455, 0.66, ellipse + 0.16*n.w);
        vec2 spoke = q.xy / max(0.01, ellipse);
        knots = smoothstep(0.17,0.38, lattice(vec3(spoke * 29.0, q.z * 12.0)).r) * bell((ellipse-0.54)/0.101);
    } else if (shape == 1) {
        // Two unequal hollow bubbles and a faint outer shock front.
        vec3 lobe = q - vec3(0.16*q.z, 0.07*q.x, sign(q.z)*0.327);
        float bubble = length(lobe / vec3(0.41 + 0.11*q.z,0.34,0.437));
        float veil = length(q / vec3(0.57,0.46,0.84));
        gas = 0.69 * bell((bubble - 0.94)/0.16) + 0.25 * bell((veil-0.94)/0.094);
        gas += 0.48 * bell((r-0.215)/0.088) * bell(q.z/0.145) + 0.11 * bell(bubble);
        rim = smoothstep(0.95,1.20,bubble + 0.31*n.w + 0.17*abs(q.z));
        knots = smoothstep(0.13,0.43,n.y) * bell((bubble-1.0)/0.16);
    } else {
        float shell = length(q / vec3(0.9,0.7,1.0));
        gas = bell((shell - 0.7) / 0.10);
        rim = smoothstep(0.60, 0.78, shell);
        knots = 0.0;
    }
    float threads = bell((n.x - n.y + 0.07) * 13.0);
    float density = gas * exp(2.7*n.z) * (0.68 + 1.1 * threads);
    vec3 hue = mix(vec3(0.07,0.80,1.0), vec3(1.0,0.14,0.18), rim);
    hue += vec3(0.53,0.22,0.01) * bell((rim-0.73)*4.0);
    float shade = exp(-1.7 * knots - 0.83*max(0.0,lattice(p*7.0).y));
    return vec4(hue * density * shade * 5.3, density * 3.4 + knots * 9.0);
}

vec4 source_at(vec3 p) {
    float r2 = dot(p,p);
    if (r2 >= 0.98) return vec4(0.0);
    if (shape == 0 && abs(p.z) > 0.89) return vec4(0.0);
    if (shape == 1 && dot(p.xy,p.xy) > 0.545) return vec4(0.0);
    vec4 n = weather(p);
    vec4 field = planetary(p,n);
    return field * (1.0 - smoothstep(0.71,0.98,r2));
}

// Resolve a hot core analytically, even when it is narrower than one march step.
vec3 emitter(vec3 p, vec3 ray, float size, float start, float stop, inout float at) {
    vec3 delta = p - volume_eye;
    float along = dot(delta,ray);
    if (along < start || along > stop) return vec3(0.0);
    float width = max(size, pixel_angle * along * 0.74);
    float d = length(delta - along*ray) / width;
    if (d > 25.0) return vec3(0.0);
    at = along;
    return vec3(1.6,1.7,1.9)*bell(d) + vec3(0.19,0.43,0.82)*exp(-d*0.25);
}
// Sample fixed stellar associations on two spherical layers. Project candidate stars
// onto the ray so that their cores stay round at oblique angles. A gap at cell edges
// keeps a star from popping between neighbours.
vec3 association(vec3 ray, vec3 closest, float b, float radius, float far, inout float at) {
    float chord = radius*radius - dot(closest,closest);
    if (chord <= 0.0) return vec3(0.0);
    float along = sqrt(chord) - b;
    if (along <= 0.0 || along >= far) return vec3(0.0);
    vec3 surface = closest + ray * sqrt(chord);
    vec3 cell = floor(surface * 24.0);
    vec4 seed = lattice(cell + 0.5);
    if (seed.a < 0.27) return vec3(0.0);
    vec3 pos = (cell + 0.5 + 0.58*seed.xyz) / 24.0;
    if (abs(length(pos)-radius) > 0.014) return vec3(0.0);
    vec3 delta = pos - volume_eye;
    float t = dot(delta, ray);
    if (t <= 0.0 || t >= far) return vec3(0.0);
    float d = length(delta-t*ray)/max(0.00052,min(0.003,pixel_angle*t*0.49));
    float brightness = smoothstep(0.27,0.5,seed.a) * smoothstep(0.02,0.26,chord);
    brightness *= 1.0-smoothstep(0.005,0.011,length(surface-pos));
    if (brightness <= 0.0 || d > 5.0) return vec3(0.0);
    at = t;
    vec3 tint = mix(vec3(0.52,0.72,1.0),vec3(1.0,0.77,0.51),seed.g+0.5);
    return tint * brightness * (1.72*bell(d) + 0.14*bell(d*0.38));
}

void vertex() {
    local_point = VERTEX;
    view_point = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
    vec3 ray = normalize(local_point - volume_eye);
    float b = dot(volume_eye, ray);
    vec3 closest = volume_eye - ray*b;
    float disc = 1.0 - dot(closest, closest);
    if (disc <= 0.0) discard;
    float near = max(0.0, -b - sqrt(disc));
    float far = -b + sqrt(disc);
    float depth = textureLod(depth_texture, SCREEN_UV, 0.0).r;
    if (depth > 0.0) {
        float view_depth = clip_near * clip_far / (clip_near + (clip_far - clip_near) * depth);
        float surface_distance = view_depth / max(0.00001, -normalize(view_point).z) / radius_scene;
        far = min(far, surface_distance);
    }
    if (far <= near) discard;
    float star_depth = far;
    vec3 star = emitter(vec3(0.0),ray,0.0045,near,far,star_depth);
    float cluster_depth = far;
    vec3 cluster = association(ray,closest,b,0.89,far,cluster_depth);
    if (dot(cluster,cluster)==0.0) cluster = association(ray,closest,b,0.57,far,cluster_depth);
    float cluster_visibility = 1.0;
    int count = clamp(int(ceil(float(samples) * min(1.0,(far-near)*0.81))),16,96);
    float width = (far-near)/float(count);
    float jitter = fract(52.982 * fract(dot(FRAGCOORD.xy,vec2(0.06711,0.005838))));
    vec3 light = vec3(0.0);
    float transmission = 1.0;
    float star_visibility = 1.0;
    for (int step=0; step<96; step++) {
        if (step>=count || transmission<0.003) break;
        float t = near + (float(step)+0.33+0.34*jitter)*width;
        vec4 source = source_at(closest + ray*(b+t));
        float absorbed = 1.0-exp(-source.a*width);
        light += transmission * source.rgb / max(source.a,0.00001) * absorbed;
        transmission *= 1.0-absorbed;
        if (t <= cluster_depth) cluster_visibility = transmission;
        if (t <= star_depth) star_visibility = transmission;
    }
    light += star_visibility * star + cluster_visibility * cluster;
    float opacity = max(1.0-transmission, min(1.0,max(light.r,max(light.g,light.b))));
    if (opacity < 0.0001) discard;
    ALBEDO = light / opacity;
    ALPHA = opacity;
}
