// SPDX-License-Identifier: GPL-2.0-or-later
// Interactive illustrative density. Catalogue centres/axes and neighbour profiles come from GalacticLight.
uniform bool live_galaxies = false;
uniform vec3 live_eye;
uniform int live_steps = 64;
uniform int live_mask = 7;
uniform vec3 live_centres[3];
uniform vec3 live_majors[3];
uniform vec3 live_normals[3];
uniform vec3 live_bounds[3];
uniform vec4 live_disks[3];
uniform vec4 live_rings[3];
uniform vec4 live_bars[3];
uniform vec3 live_disk_colors[3];
uniform vec3 live_bar_colors[3];

vec2 live_intersection(vec3 p, vec3 ray, vec3 bound) {
    vec3 a = p / bound;
    vec3 b = ray / bound;
    float aa = dot(b, b);
    float ab = dot(a, b);
    float discriminant = ab * ab - aa * (dot(a, a) - 1.0);
    if (discriminant <= 0.0) return vec2(1e20, 0.0);
    float root = sqrt(discriminant);
    return vec2(max(0.0, (-ab - root) / aa), (-ab + root) / aa);
}

float live_hash(vec3 p) {
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + vec3(33.33));
    return fract((p.x + p.y) * p.z);
}

float live_noise(vec3 p) {
    vec3 cell = floor(p);
    vec3 f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(live_hash(cell), live_hash(cell + vec3(1.0, 0.0, 0.0)), f.x),
        mix(live_hash(cell + vec3(0.0, 1.0, 0.0)), live_hash(cell + vec3(1.0, 1.0, 0.0)), f.x), f.y),
        mix(mix(live_hash(cell + vec3(0.0, 0.0, 1.0)), live_hash(cell + vec3(1.0, 0.0, 1.0)), f.x),
        mix(live_hash(cell + vec3(0.0, 1.0, 1.0)), live_hash(cell + vec3(1.0, 1.0, 1.0)), f.x), f.y), f.z);
}

vec4 live_density(vec3 p, int galaxy) {
    if (galaxy == 0) {
        float radius = length(p.xy);
        float inner = smoothstep(1.5, 4.0, radius);
        float disk = inner * exp(-(radius - 8.178) / 2.6) * exp(-abs(p.z) / 0.3);
        float thick = 0.12 * inner * exp(-(radius - 8.178) / 2.0) * exp(-abs(p.z) / 0.9);
        float phase = atan(p.y, p.x) - log(max(radius, 0.1) / 8.178) / tan(radians(12.0));
        float arm_distance = abs(fract((phase - PI - PI * 0.25) / (PI * 0.5) + 0.5) - 0.5) * PI * 0.5 * radius * sin(radians(12.0));
        float arms = exp(-arm_distance * arm_distance / (0.55 * 0.55)) * inner;
        float young = 4.0 * arms * exp(-(radius - 8.178) / 3.5) * exp(-abs(p.z) / 0.1) * (0.4 + 1.2 * live_noise(p * 3.0));
        vec3 q = vec3(p.x * 0.8910065 + p.y * 0.4539905, -p.x * 0.4539905 + p.y * 0.8910065, p.z);
        float bar = 25.0 * exp(-dot(q / vec3(3.5, 1.2, 0.6), q / vec3(3.5, 1.2, 0.6)));
        vec3 light = vec3(1.0, 0.9, 0.78) * (disk * (1.0 + 1.2 * arms) + thick) + vec3(1.0, 0.84, 0.66) * bar;
        light += vec3(0.62, 0.76, 1.0) * young + vec3(1.0, 0.35, 0.45) * young * max(0.0, live_noise(p * 22.0) - 0.62) * 6.0;
        float dust = exp(-(radius - 8.178) / 3.2) * exp(-abs(p.z) / 0.12) * (0.3 + arms * 1.6) * (0.3 + live_noise(p * 3.0));
        dust *= smoothstep(0.07, 0.2, length(p - vec3(-8.178, 0.0, 0.0208)));
        return vec4(light, dust);
    }
    int i = galaxy - 1;
    vec4 disk = live_disks[i];
    vec4 ring = live_rings[i];
    vec4 bar = live_bars[i];
    float radius = length(p.xy);
    float annulus = exp(-pow((radius - ring.x) / max(ring.y, 0.01), 2.0));
    float clump = 1.0 - disk.w + 2.0 * disk.w * live_noise(p * (3.0 / disk.y));
    float light = disk.x * exp(-radius / disk.y - abs(p.z) / disk.z) * (1.0 + ring.z * annulus) * clump;
    float bulge = bar.w * exp(-dot(p / bar.xyz, p / bar.xyz));
    float dust = ring.w * annulus * exp(-abs(p.z) / (0.4 * disk.z)) * (0.3 + 1.4 * live_noise(p * 2.0));
    return vec4(live_disk_colors[i] * light + live_bar_colors[i] * bulge, dust);
}

vec3 live_galaxy_radiance(vec3 equatorial_ray) {
    vec3 ray = normalize(vec3(dot(equatorial_ray, galactic_x), dot(equatorial_ray, galactic_y), dot(equatorial_ray, galactic_z)));
    vec3 origins[4];
    vec3 rays[4];
    vec2 spans[4];
    int order[4];
    origins[0] = live_eye;
    rays[0] = ray;
    spans[0] = live_intersection(live_eye, ray, vec3(22.0, 22.0, 4.0));
    order[0] = 0;
    for (int i = 0; i < 3; i++) {
        vec3 minor = cross(live_normals[i], live_majors[i]);
        vec3 delta = live_eye - live_centres[i];
        origins[i + 1] = vec3(dot(delta, live_majors[i]), dot(delta, minor), dot(delta, live_normals[i]));
        rays[i + 1] = vec3(dot(ray, live_majors[i]), dot(ray, minor), dot(ray, live_normals[i]));
        spans[i + 1] = (live_mask & (1 << i)) != 0 ? live_intersection(origins[i + 1], rays[i + 1], live_bounds[i]) : vec2(1e20, 0.0);
        order[i + 1] = i + 1;
    }
    for (int i = 1; i < 4; i++) {
        for (int j = i; j > 0; j--) {
            if (spans[order[j]].x < spans[order[j - 1]].x) {
                int previous = order[j - 1]; order[j - 1] = order[j]; order[j] = previous;
            }
        }
    }
    vec3 light = vec3(0.0);
    vec3 transmission = vec3(1.0);
    int steps = clamp(live_steps, 32, 96);
    for (int volume = 0; volume < 4; volume++) {
        int i = order[volume];
        vec2 span = spans[i];
        if (span.y <= span.x) continue;
        float width = (span.y - span.x) / float(steps);
        for (int step = 0; step < 96; step++) {
            if (step >= steps || max(transmission.r, max(transmission.g, transmission.b)) < 0.001) break;
            vec3 p = origins[i] + rays[i] * (span.x + (float(step) + 0.5) * width);
            vec4 source = live_density(p, i);
            vec3 extinction = vec3(0.75, 1.0, 1.32) * (0.921 * source.a);
            vec3 attenuate = exp(-extinction * width);
            vec3 integral = vec3(width);
            for (int channel = 0; channel < 3; channel++) {
                float depth = extinction[channel] * width;
                integral[channel] = depth > 0.001 ? (1.0 - attenuate[channel]) / extinction[channel]
                    : width * (1.0 - depth * 0.5 + depth * depth / 6.0);
            }
            light += transmission * source.rgb * integral;
            transmission *= attenuate;
        }
    }
    return light * 0.006;
}
