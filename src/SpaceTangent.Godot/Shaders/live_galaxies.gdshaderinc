// SPDX-License-Identifier: GPL-2.0-or-later
// Interactive illustrative density. Catalogue centres/axes and neighbour profiles come from GalacticLight.
const vec3 HOME_EXTENT = vec3(22.0, 22.0, 4.0);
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

vec4 live_density(vec3 p, int galaxy, float outside) {
    if (galaxy == 0) {
        float radius = length(p.xy);
        float inner = smoothstep(1.5, 4.0, radius);
        float disk = inner * exp(-(radius - 8.178) / 2.6) * exp(-abs(p.z) / 0.3);
        float thick = 0.12 * inner * exp(-(radius - 8.178) / 2.0) * exp(-abs(p.z) / 0.9);
        float ridges = live_noise(p * .61) - .5;
        float phase = .21*ridges + .12*sin(radius*.9) + atan(p.y, p.x) - log(max(radius, 0.1) / 8.178) / tan(radians(12.0));
        // Uneven pitch and broken spurs keep the four arms distinct at large radii.
        phase += .12 * sin(2.0 * phase + radius * .42) + .11 * ridges + .08 * sin(p.x * .64 + p.y * .38);
        float arm_distance = abs(fract((phase - PI - PI * 0.25) / (PI * 0.5) + 0.5) - 0.5) * PI * 0.5 * radius * sin(radians(12.0));
        float arms = exp(-arm_distance * arm_distance / (0.55 * 0.55)) * inner;
        float pockets = smoothstep(.44,.8, live_noise(p*2.7) + .23*ridges);
        float young = (1.8 + 5.0*pockets) * arms * exp(-(radius - 8.178) / 3.5) * exp(-abs(p.z) / 0.1) * (0.4 + 1.2 * live_noise(p * 3.0));
        vec3 q = vec3(p.x * 0.8910065 + p.y * 0.4539905, -p.x * 0.4539905 + p.y * 0.8910065, p.z);
        float bar = 25.0 * exp(-dot(q / vec3(3.5, 1.2, 0.6), q / vec3(3.5, 1.2, 0.6)));
        vec3 light = vec3(1.0, 0.9, 0.78) * (disk * (1.0 + 1.2 * arms) + thick) + vec3(1.0, 0.84, 0.66) * bar;
        light += vec3(0.42, 0.69, 1.0) * young + vec3(1.0, 0.35, 0.45) * young * max(0.0, live_noise(p * 22.0) - 0.62) * 6.0;
        float dust = exp(-(radius - 8.178) / 3.2) * exp(-abs(p.z) / 0.12) * (0.3 + arms * 1.6) * (0.3 + live_noise(p * 3.0));
        dust *= .45 + 2.8*smoothstep(.35,.68,live_noise(p*1.6)+.25*ridges);
        dust *= smoothstep(0.07, 0.2, length(p - vec3(-8.178, 0.0, 0.0208)));
        // Fade in the unresolved stellar population as the observer leaves the disk.
        // Sample in galactocentric coordinates so the knots stay anchored during flight.
        if (outside > 0.0) {
            float grain = live_noise(vec3(p.xy * 7.5, p.z * 1.8));
            float wisps = live_noise(vec3(p.xy * 1.8, p.z * .8)) + .44 * (grain - .5);
            float knots = smoothstep(.5, .85, wisps);
            float spine = exp(-arm_distance * arm_distance / .12);
            float lane = smoothstep(.25, .75, wisps + .18 * ridges);
            float burst = exp(-dot(q / vec3(1.4, .94, .64), q / vec3(1.4, .94, .64)));
            float band = mix(.49, 1.0, spine) * (1.0 + .68 * cos(2.0 * phase - .5 * PI));
            float stars = arms * band * exp((8.178 - radius) / 4.2 - abs(p.z) / .23);
            vec3 tint = mix(vec3(.29, .55, 1.0), vec3(1.0, .35, .43), smoothstep(.70, .92, grain));
            vec3 resolved = vec3(1.0, .74, .44) * (86.0 * burst + 1.5 * bar);
            resolved += tint * stars * (5.0 + 70.0 * knots) * (.44 + grain);
            resolved += vec3(.83, .78, .73) * disk * (1.0 + 3.0 * wisps);
            resolved += vec3(.45, .54, .77) * disk * (1.25 + 4.0 * knots);
            // Fade before the integration boundary, including in the inclined view from M31.
            float rim = 1.0 - smoothstep(.54, .98, length(p / HOME_EXTENT));
            light = mix(light, (light + resolved) * rim * rim, outside);
            dust *= mix(1.0, .12 + .64 * lane, outside);
        }
        return vec4(light, dust);
    }
    int i = galaxy - 1;
    vec4 disk = live_disks[i];
    vec4 ring = live_rings[i];
    vec4 bar = live_bars[i];
    float curl = live_noise(p*.76) - .5;
    // The Clouds have an offset bar and a stretched, patchy wing respectively.
    if (i == 0) p.y += .38*sin(1.7*p.x) + .4*curl;
    if (i == 1) p.xy = vec2(p.x*.8, p.y*1.46 - .32*p.x*p.x + .55*curl);
    float radius = length(p.xy);
    float offset = (radius - ring.x + .88*curl) / max(ring.y, 0.01);
    float annulus = exp(-offset*offset);
    float arm = i == 2 ? .5+.5*cos(2.0*atan(p.y,p.x) - 8.5*log(max(.2,radius)) + 2.5*curl) : 1.0;
    float clump = 1.0 - disk.w + 2.0 * disk.w * live_noise(p * (3.0 / disk.y));
    float light = disk.x * exp(-radius / disk.y - abs(p.z) / disk.z) * (1.0 + ring.z * annulus) * clump;
    float bulge = bar.w * exp(-dot(p / bar.xyz, p / bar.xyz));
    float dust = ring.w * annulus * exp(-abs(p.z) / (0.4 * disk.z)) * (0.3 + 1.4 * live_noise(p * 2.0));
    float clouds = live_noise(p*3.1) + .35*curl;
    float nursery = smoothstep(.49,.81,clouds) * (i == 2 ? .12*arm + annulus : 1.0);
    vec3 clusters = mix(vec3(.32,.54,1.0), vec3(1.0,.22,.46), smoothstep(.52,.75,live_noise(p*11.0)));
    vec3 population = live_disk_colors[i]*(.52+.58*arm+.56*curl) + 4.0*nursery*clusters;
    dust *= .25 + 2.8*smoothstep(.26,.65,clouds + .18*arm);
    float fade = 1.0-smoothstep(.70,1.0,length(p/live_bounds[i]));
    return vec4(population * light + live_bar_colors[i] * bulge, dust)*fade;
}

// Resolve nearby associations into points. Use a fixed lattice in galaxy coordinates
// with smoothly fading layers so a reverse seek retraces exactly the same parallax.
vec3 live_association(vec3 eye, vec3 ray) {
    if (abs(eye.z) > 2.4 || length(eye.xy) > 17.0) return vec3(0.0);
    vec3 result = vec3(0.0);
    for (int axis = 0; axis < 3; axis++) {
        eye = eye.yzx; ray = ray.yzx;
        if (abs(ray.z) < .25) continue;
        float plane = floor(eye.z * 7.0);
        for (int k = -2; k <= 3; k++) {
            float z = plane + float(k);
            float t = (z/7.0 - eye.z)/ray.z;
            if (t <= .035 || t >= .32) continue;
            vec2 q = (eye.xy + ray.xy*t)*670.0;
            vec3 cell = vec3(floor(q), z+float(axis)*50.0);
            float seed = live_hash(cell);
            if (seed < .955) continue;
            vec2 d = fract(q)-.18-.64*vec2(live_hash(cell+5.0),live_hash(cell-7.0));
            float width = min(.14, .02 + .65*t);
            float w = smoothstep(.035,.09,t)*(1.0-smoothstep(.21,.32,t))*smoothstep(.25,.55,abs(ray.z));
            result += mix(vec3(.4,.6,1.0),vec3(1.0,.64,.34),live_hash(cell+1.0)) *
                (w*smoothstep(.955,1.0,seed)*exp(-dot(d,d)/(width*width)));
        }
    }
    return result * (1.0-smoothstep(.4,2.4,abs(eye.z))) * (1.0-smoothstep(12.0,17.0,length(eye.xy)));
}

vec3 live_galaxy_radiance(vec3 equatorial_ray) {
    vec3 ray = normalize(vec3(dot(equatorial_ray, galactic_x), dot(equatorial_ray, galactic_y), dot(equatorial_ray, galactic_z)));
    vec3 origins[4];
    vec3 rays[4];
    vec2 spans[4];
    int order[4];
    origins[0] = live_eye;
    rays[0] = ray;
    spans[0] = live_intersection(live_eye, ray, HOME_EXTENT);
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
    float outside = smoothstep(1.0, 7.0, max(abs(live_eye.z), length(live_eye.xy) - 16.0));
    int steps = clamp(live_steps, 32, 96);
    for (int volume = 0; volume < 4; volume++) {
        int i = order[volume];
        vec2 span = spans[i];
        if (span.y <= span.x) continue;
        float width = (span.y - span.x) / float(steps);
        for (int step = 0; step < 96; step++) {
            if (step >= steps || max(transmission.r, max(transmission.g, transmission.b)) < 0.001) break;
            vec3 p = origins[i] + rays[i] * (span.x + (float(step) + 0.5) * width);
            vec4 source = live_density(p, i, outside);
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
    vec3 local = vec3(0.0);
    if (spans[3].y > spans[3].x) local = live_association(origins[3],rays[3]);
    if (spans[0].y > spans[0].x)
        local += live_association(live_eye, ray)*smoothstep(.16,.55,length(live_eye-vec3(-8.178,0.0,.0208)));
    // A broader, dimmer population in the same disk frame bridges the
    // observed solar neighbourhood and the unresolved light of the arms.
    if (arm_detail > .001 && spans[0].y > spans[0].x) {
        vec3 wide = live_association(live_eye * .24, ray);
        local += arm_detail * wide * (.025 + .22 * min(1.,light.b));
    }
    // Display gain for the distant disk as it resolves against the intergalactic sky.
    float distant = smoothstep(40.0,180.0,length(live_eye));
    return light * (.006 + .012*distant + .007*smoothstep(8.0,28.0,length(live_eye))*(1.0-distant)) + local;
}
