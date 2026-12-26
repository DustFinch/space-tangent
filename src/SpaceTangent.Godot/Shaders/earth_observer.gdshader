// SPDX-License-Identifier: GPL-2.0-or-later
shader_type canvas_item;
render_mode unshaded;

#include "res://Shaders/earth_atmosphere.gdshaderinc"
#include "res://Shaders/galactic_background.gdshaderinc"
#include "res://Shaders/zodiacal_glow.gdshaderinc"

uniform bool show_galactic_sky = false;
uniform bool show_starlink = false;
uniform sampler2D starlink_view : filter_nearest;
uniform bool show_survey = false;
uniform sampler2D survey_view : filter_linear, repeat_disable;
uniform float survey_brightness = 1.0;

uniform sampler2D cloud_texture : filter_linear_mipmap, repeat_enable;
uniform sampler2D moon_texture : source_color, filter_linear_mipmap;
uniform vec3 observer;
uniform vec3 atmosphere_observer;
uniform float tan_half_field = 0.087488664;
uniform vec3 forward;
uniform vec3 right;
uniform vec3 camera_up;
uniform vec3 earth_to_sun;
uniform vec3 earth_to_moon;
uniform vec3 sun_seen;
uniform float sun_seen_distance = 0.0;
uniform vec3 moon_seen;
uniform float moon_seen_distance = 0.0;
uniform float sky_glow = 0.0;
uniform mat3 world_to_earth = mat3(1.0);
uniform float earth_radius;
uniform float moon_radius;
uniform float moon_disk_scale = 4.0;
uniform float lunar_strength;
uniform vec3 site_north;
uniform vec3 site_east;
uniform bool show_horizon_grid = false;
uniform bool show_clouds = true;
uniform bool show_atmosphere = true;
uniform bool lunar_cloud_light = true;
uniform int satellite_flare_count = 0;
uniform vec4 satellite_flares[8];
uniform int ground_planet_count = 0;
uniform vec4 ground_planet_discs[7];
uniform vec3 ground_planet_sun[7];
uniform vec3 ground_planet_color[7];
uniform vec4 ground_planet_poles[7];
uniform vec3 ground_planet_rings[7];
uniform vec4 ground_planet_meridians[7];
uniform sampler2DArray ground_planet_maps : filter_linear_mipmap, repeat_enable;
uniform bool use_ground_planet_maps;
uniform sampler2D ground_ring_atlas : source_color, filter_linear, repeat_disable;

#include "res://Shaders/earth_weather.gdshaderinc"

float soil_value(vec2 cell) {
    vec3 hash = fract(cell.xyx * vec3(0.1031, 0.11369, 0.13787));
    hash += dot(hash, hash.yzx + 31.7);
    return fract((hash.x + hash.y) * hash.z);
}

float soil_noise(vec2 position) {
    vec2 cell = floor(position);
    vec2 w = smoothstep(vec2(0.0), vec2(1.0), fract(position));
    return mix(mix(soil_value(cell), soil_value(cell + vec2(1.0, 0.0)), w.x),
        mix(soil_value(cell + vec2(0.0, 1.0)), soil_value(cell + vec2(1.0)), w.x), w.y);
}

// Neutral terrain when no local panorama covers the ground. Keep the pattern
// fixed in the observer's north/east frame as the camera turns.
vec3 local_ground(vec3 ray, vec3 up, vec3 sun, vec3 moon, float pixel_size) {
    float depression = max(-dot(ray, up), 0.0);
    vec2 horizontal = vec2(dot(ray, site_east), dot(ray, site_north));
    vec2 field_uv = horizontal / max(depression, 0.015);
    float field = soil_noise(field_uv * 0.32 + vec2(15.3, 21.6));
    // Fade fine detail before perspective compression makes it shimmer.
    float footprint = 2.0 * tan_half_field * pixel_size / max(0.0001, depression * depression);
    vec2 rotated = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * field_uv;
    float grass = mix(soil_noise(rotated * 4.0), 0.5, smoothstep(0.2, 0.8, 4.0 * footprint));
    float tuft = mix(soil_noise(field_uv * 15.0), 0.5, smoothstep(0.3, 1.1, 15.0 * footprint));
    float grain = mix(soil_noise(rotated * 58.0), 0.5, smoothstep(0.3, 1.2, 58.0 * footprint));
    vec3 soil = mix(vec3(0.21, 0.29, 0.17), vec3(0.45, 0.40, 0.26), field);
    soil *= 0.57 + 0.24 * grass + 0.28 * tuft + 0.34 * grain;
    float incidence = dot(sun, up);
    float twilight = smoothstep(-0.15, 0.10, incidence);
    float sunlight = sqrt(max(incidence, 0.0) * earth_solar_visibility(atmosphere_observer));
    if (show_clouds && sunlight > 0.0) {
        vec3 ground = atmosphere_observer + ray * min(100.0, max(0.0, length(atmosphere_observer) - earth_radius) /
            max(0.001, depression));
        vec3 cloud = ground + sun * air_exit(ground, sun, earth_radius + 6.0);
        float regional = textureLod(cloud_texture, globe_uv(normalize(cloud)), 0.0).r;
        sunlight *= 1.0 - 0.55 * cloud_density(cloud, regional, footprint);
    }
    float moonlight = sqrt(max(0.0, lunar_strength * dot(moon, up)));
    vec3 lit = soil * (0.035 + 0.18 * twilight + 0.85 * sunlight + vec3(0.18, 0.23, 0.32) * moonlight);
    if (show_atmosphere) {
        float haze = exp(-10.0 * depression);
        vec3 mist = mix(vec3(0.48, 0.36, 0.28), vec3(0.56, 0.68, 0.75), smoothstep(0.0, 0.35, incidence));
        lit = mix(lit, mist * (0.025 + 0.20 * twilight + 0.64 * sunlight + 0.12 * moonlight), haze);
    }
    return lit;
}

// A smooth response to the remaining crescent. Neither zoom nor playback
// direction affects exposure. An annular event always retains its bright ring.
float totality_response() {
    if (!solar_eclipse_active || sun_seen_distance <= 0.0 || moon_seen_distance <= 0.0 ||
            dot(sun_seen, moon_seen) <= 0.0) { return 0.0; }
    float radius = OCCULTATION_SUN_RADIUS_KM / sun_seen_distance;
    float excess = (moon_radius / moon_seen_distance - radius) / radius;
    float gap = length(cross(sun_seen, moon_seen)) / radius - excess;
    return smoothstep(0.0, 0.01, excess) * (1.0 - smoothstep(-0.002, 0.045, gap));
}

vec3 solar_disc(vec3 ray, vec3 background, float response, float pixel_y) {
    if (sun_seen_distance <= 0.0 || dot(ray, sun_seen) <= 0.0) { return background; }
    float radius = OCCULTATION_SUN_RADIUS_KM / sun_seen_distance;
    float r = length(cross(ray, sun_seen)) / radius;
    float px = max(0.00001, 2.0 * tan_half_field * pixel_y / radius);
    if (r > 1.0 + px + (response > 0.0 ? 6.0 : 0.0)) { return background; }
    vec3 east = normalize(cross(vec3(0.0, 0.0, 1.0), sun_seen));
    vec2 plane = vec2(dot(ray, east), dot(ray, cross(sun_seen, east))) / radius;
    float limb = sqrt(max(0.0, 1.0 - r*r));
    float disc = 1.0 - smoothstep(1.0 - px * 0.55, 1.0 + px * 0.55, r);
    // Filter the fine cells before they fall below a pixel. At wide angles
    // retain a bright solar marker without changing the contact geometry.
    float grain = (soil_noise(plane * 41.0) - 0.5) * (1.0 - smoothstep(0.012, 0.03, px));
    grain += (soil_noise(plane * 147.0) - 0.5) * (1.0 - smoothstep(0.003, 0.009, px));
    vec3 photo = vec3(1.24, 1.04, 0.75) * (0.50 + 0.50 * limb) * (1.0 + 0.24 * grain);
    vec3 result = mix(background, photo * (1.0 + 1.4 * smoothstep(0.04, 0.3, px)), disc);
    if (response <= 0.0 || r < 0.9) { return result; }

    // Sample the unit circle instead of an unwrapped angle so the streamers
    // remain continuous across the meridian and stationary under camera roll.
    float h = max(0.0, r - 1.0);
    vec2 axis = plane / r;
    vec2 arc = axis + vec2(-axis.y, axis.x) * (0.09 * axis.x * log(1.0 + h));
    float fan = soil_noise(arc * 5.0 + 3.8);
    float threads = soil_noise(arc * 38.0 + 1.6);
    threads += (soil_noise(arc * 123.0) - 0.5) * (1.0 - smoothstep(0.005, 0.018, px / r));
    float rays = 0.27 + fan * (0.42 + 1.65 * threads * threads);
    float falloff = exp(-h * (3.4 - 2.1 * fan));
    float light = (0.76 * exp(-h * 8.0) + 0.58 * rays * falloff) *
        (1.0 - smoothstep(3.0, 6.0, h));
    float loops = 0.0;
    for (int i = 0; i < 5; i++) {
        float a = 0.36 + float(i) * 2.4;
        float size = 0.042 + 0.033 * cos(2.0 * a);
        float d = length(plane - vec2(cos(a), sin(a)) * (1.0 + 0.56 * size));
        d += (soil_noise(plane * 38.0) - 0.5) * 0.016;
        float width = 0.017 + px;
        loops += (1.0 - smoothstep(0.0, width, abs(d - size))) * 0.014 / width;
    }
    vec3 corona = vec3(0.90, 0.96, 1.06) * light;
    corona = mix(corona, vec3(1.9, 0.09, 0.20), min(1.0, loops * (1.1 + soil_noise(plane * 27.0)) + 0.7 * exp(-48.0 * h)));
    return result + response * corona * (1.0 - disc);
}

vec3 lunar_disc(vec3 ray, vec3 moon_dir, float moon_distance, vec3 background, float pixel_y) {
    float radius = min(moon_disk_scale * moon_radius / moon_distance, 0.1);
    float edge = length(cross(ray, moon_seen)) - radius;
    float half_pixel = min(radius * 0.45, tan_half_field * pixel_y);
    if (dot(ray, moon_seen) <= 0.0 || edge >= half_pixel) {
        return background;
    }

    vec3 east = normalize(cross(vec3(0.0, 0.0, 1.0), moon_dir));
    vec3 north = normalize(cross(moon_dir, east));
    vec3 seen_east = normalize(cross(vec3(0.0, 0.0, 1.0), moon_seen));
    vec3 seen_north = normalize(cross(moon_seen, seen_east));
    float x = dot(ray, seen_east) / radius;
    float y = dot(ray, seen_north) / radius;
    float depth = sqrt(max(0.0, 1.0 - x * x - y * y));
    vec3 normal = x * east + y * north - depth * moon_dir;
    vec3 lunar_point = earth_to_moon + normal * moon_radius;
    vec3 sun_from_moon = earth_to_sun - lunar_point;
    float diffuse = max(0.0, dot(normal, normalize(sun_from_moon))) * solar_visibility(sun_from_moon, -lunar_point, earth_radius);
    vec2 uv = vec2(0.5 + atan(x, depth) / TAU, 0.5 - asin(clamp(y, -1.0, 1.0)) / PI);
    vec3 lunar = texture(moon_texture, uv).rgb;
    vec3 surface = pow(max(lunar, vec3(0.0)), vec3(0.58)) * (0.035 + 1.35 * diffuse);
    return mix(surface, background, smoothstep(-half_pixel, half_pixel, edge));
}

vec3 ground_ring(vec3 center, vec3 offset, vec4 pole, vec3 rings, vec3 sun,
    float globe_coverage, float globe_depth, vec3 background) {
    float cosine = dot(center, pole.xyz);
    if (rings.y <= 0.0 || abs(cosine) < 0.0001) {
        return background;
    }
    float depth = -dot(offset, pole.xyz) / cosine;
    vec3 point = offset + depth * center;
    float radius = length(point);
    if (radius < rings.x || radius > rings.y) {
        return background;
    }

    float u = (radius - rings.x) / (rings.y - rings.x);
    vec4 ring = texture(ground_ring_atlas, vec2(u, rings.z));
    // Test the Sun ray against the oblate planet in equatorial-radius units.
    float flattening = 1.0 / pole.w - 1.0;
    vec3 oblate_point = point + flattening * dot(point, pole.xyz) * pole.xyz;
    vec3 oblate_sun = normalize(sun + flattening * dot(sun, pole.xyz) * pole.xyz);
    float along = max(0.0, -dot(oblate_point, oblate_sun));
    float visibility = smoothstep(0.99, 1.01, length(oblate_point + along * oblate_sun));
    float alpha = ring.a * (depth > globe_depth ? 1.0 - globe_coverage : 1.0);
    vec3 color = air_srgb_to_linear(ring.rgb) * (0.035 + 0.965 * visibility);
    return mix(background, air_linear_to_srgb(color), alpha);
}

vec3 planet_discs(vec3 ray, vec3 background) {
    float pixel_angle = max(length(dFdx(ray)), length(dFdy(ray)));
    for (int index = 0; index < ground_planet_count; index++) {
        vec4 disc = ground_planet_discs[index];
        float along = dot(ray, disc.xyz);
        if (along <= 0.0) {
            continue;
        }
        vec3 transverse = ray - along * disc.xyz;
        float angular_distance = length(transverse);
        float radius = max(disc.w, pixel_angle * 0.55);
        float coverage = 1.0 - smoothstep(max(0.0, radius - pixel_angle * 0.5),
            radius + pixel_angle * 0.5, angular_distance);
        vec3 offset = transverse / radius;
        float globe_depth = -sqrt(max(0.0, 1.0 - dot(offset, offset)));
        if (coverage > 0.0) {
            vec3 normal = offset + globe_depth * disc.xyz;
            float sunlight = max(0.0, dot(normal, ground_planet_sun[index]));
            vec4 meridian = ground_planet_meridians[index];
            vec3 color = ground_planet_color[index];
            if (use_ground_planet_maps && meridian.w >= 0.0 && disc.w >= 1.5 * pixel_angle) {
                vec3 pole = ground_planet_poles[index].xyz;
                vec3 east = cross(pole, meridian.xyz);
                float longitude = atan(dot(normal, east), dot(normal, meridian.xyz));
                float latitude = asin(clamp(dot(normal, pole), -1.0, 1.0));
                vec2 uv = vec2(0.5 + longitude / TAU, clamp(0.5 - latitude / PI, 0.002, 0.998));
                float lod = max(0.0, log2(512.0 * pixel_angle / (TAU * disc.w)));
                color = air_srgb_to_linear(textureLod(ground_planet_maps, vec3(uv, meridian.w), lod).rgb);
                color = air_linear_to_srgb(color * (0.015 + 1.6 * sunlight));
            } else {
                color *= 0.015 + 1.6 * sunlight;
            }
            background = mix(background, color, coverage);
        }
        if (angular_distance <= disc.w * ground_planet_rings[index].y && disc.w >= 0.5 * pixel_angle) {
            background = ground_ring(disc.xyz, transverse / disc.w, ground_planet_poles[index],
                ground_planet_rings[index], ground_planet_sun[index], coverage, globe_depth, background);
        }
    }
    return background;
}

float grid_line(float coordinate) {
    float distance = abs(fract(coordinate + 0.5) - 0.5);
    return 1.0 - smoothstep(0.0, max(fwidth(coordinate), 0.001), distance);
}

uniform int ground_comet_count = 0;
uniform vec4 ground_comet_heads[4];
uniform vec4 ground_comet_ion[4];
uniform vec4 ground_comet_dust[4];

// Qualitative dust/ion activity laid out using physical nucleus and anti-solar directions.
float comet_ribbon(vec3 ray, vec3 head, vec4 tip) {
    vec3 axis = tip.xyz - head;
    float along = dot(ray - head, axis) / max(dot(axis, axis), 1e-12);
    if (along < 0.0 || along > 1.0) return 0.0;
    vec3 centre = normalize(mix(head, tip.xyz, along));
    float width = max(tip.w * (0.15 + 0.85 * along), 1e-6);
    vec3 delta = ray - centre;
    return exp(-3.0 * dot(delta, delta) / (width * width)) * pow(1.0 - along, 1.5) * smoothstep(0.0, 0.02, along);
}

vec3 comet_glow(vec3 ray) {
    vec3 glow = vec3(0.0);
    for (int i = 0; i < ground_comet_count; i++) {
        vec4 head = ground_comet_heads[i];
        float radius = max(ground_comet_dust[i].w * 0.1, 1e-6);
        vec3 delta = ray - head.xyz;
        float coma = 1.5 * exp(-5.0 * dot(delta, delta) / (radius * radius));
        glow += head.w * (vec3(0.89, 0.93, 1.0) * coma +
            vec3(0.88, 0.83, 0.73) * comet_ribbon(ray, head.xyz, ground_comet_dust[i]) +
            vec3(0.35, 0.55, 1.0) * 0.7 * comet_ribbon(ray, head.xyz, ground_comet_ion[i]));
    }
    return glow;
}

void fragment() {
    vec2 screen = vec2(2.0 * UV.x - 1.0, 1.0 - 2.0 * UV.y);
    screen.x *= SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
    vec3 ray = normalize(forward + tan_half_field * (screen.x * right + screen.y * camera_up));
    vec3 site_up = normalize(cross(site_east, site_north));
    vec3 sun_dir = normalize(earth_to_sun - observer);
    vec3 moon_delta = earth_to_moon - observer;
    vec3 moon_dir = normalize(moon_delta);
    float eye_projection = dot(atmosphere_observer, ray);
    float eye_radius = length(atmosphere_observer);
    float ground_offset = max(0.0, eye_radius - earth_radius) * (eye_radius + earth_radius);
    float ground_discriminant = eye_projection * eye_projection - ground_offset;
    bool ground = eye_projection < 0.0 && ground_discriminant >= 0.0;
    vec3 background = vec3(0.012, 0.018, 0.035);

    if (!ground && show_galactic_sky) {
        float dark = show_atmosphere ? 1.0 - smoothstep(-0.208, -0.087, dot(sun_dir, site_up)) : 1.0;
        float contrast = dark / (1.0 + 64.0 * sky_glow);
        background += galactic_radiance(ray) * contrast;
    }
    if (!ground && show_zodiacal_light) {
        background += zodiacal_radiance(ray);
    }
    if (!ground && show_survey) {
        float dark = show_atmosphere ? 1.0 - smoothstep(-0.208, -0.087, dot(sun_dir, site_up)) : 1.0;
        background += texture(survey_view, UV).rgb * (survey_brightness * dark / (1.0 + 64.0 * sky_glow));
    }
    if (!ground && ground_planet_count > 0) {
        background = planet_discs(ray, background);
    }
    if (!ground && ground_comet_count > 0) {
        float dark = show_atmosphere ? 1.0 - smoothstep(-0.208, -0.087, dot(sun_dir, site_up)) : 1.0;
        background += comet_glow(ray) * dark / (1.0 + 64.0 * sky_glow);
    }
    float response = totality_response();
    if (!ground) {
        background = solar_disc(ray, background, response, SCREEN_PIXEL_SIZE.y);
    }
    if (!ground && dot(moon_seen, site_up) > 0.0) {
        background = lunar_disc(ray, moon_dir, moon_seen_distance > 0.0 ? moon_seen_distance : length(moon_delta), background, SCREEN_PIXEL_SIZE.y);
    }

    if (!ground && show_starlink) {
        background += texture(starlink_view, UV).rgb;
    }

    if (!ground && satellite_flare_count > 0) {
        float width = max(length(dFdx(ray)), length(dFdy(ray)));
        for (int index = 0; index < satellite_flare_count; index++) {
            vec4 flare = satellite_flares[index];
            float radius = length(ray - flare.xyz) / max(width, 0.000001);
            background += vec3(flare.w * exp(-0.35 * radius * radius));
        }
    }

    vec2 view_column = vec2(0.0);
    vec3 air_radiance = vec3(0.0);
    vec3 cloud_radiance = vec3(0.0);
    float cloud_distance = 0.0;
    float coverage = 0.0;
    float pixel_angle = 2.0 * tan_half_field * SCREEN_PIXEL_SIZE.y;
    if (!ground && show_atmosphere) {
        float crossing = air_exit(atmosphere_observer, ray, earth_radius + 96.0);
        if (crossing > 0.0) {
            background += polar_curtain(atmosphere_observer + ray * crossing, sun_dir);
        }
    }
    if (show_clouds && eye_radius < earth_radius + 10.0 && dot(ray, site_up) > 0.0) {
        float base = eye_radius < earth_radius + 2.0 ? air_exit(atmosphere_observer, ray, earth_radius + 2.0) : 0.0;
        float top = air_exit(atmosphere_observer, ray, earth_radius + 10.0);
        cloud_distance = mix(base, top, 0.5);
        vec3 cloud = atmosphere_observer + ray * cloud_distance;
        vec3 normal = normalize(cloud);
        float solar_incidence = dot(normal, sun_dir);
        float night = 1.0 - smoothstep(-0.105, 0.0, solar_incidence);
        float sunlight = max(0.0, solar_incidence) * earth_solar_visibility(cloud);
        float moonlight = lunar_cloud_light ? lunar_strength * night *
            max(0.0, dot(normal, normalize(earth_to_moon - cloud - air_origin_offset))) : 0.0;
        vec3 light = vec3(0.045 + 0.88 * sunlight) + vec3(1.30, 1.57, 1.92) * moonlight
            + vec3(0.35, 0.16, 0.055) * city_uplight(normal, solar_incidence);
        float weighted_depth = 0.0;
        for (int i = 0; i < 4; ++i) {
            float t = (float(i) + 0.5) * 0.25;
            float distance_km = mix(base, top, t);
            vec3 point = atmosphere_observer + ray * distance_km;
            vec2 uv = globe_uv(normalize(point));
            float texels = float(textureSize(cloud_texture, 0).y) * distance_km * pixel_angle / (PI * earth_radius);
            float regional = textureLod(cloud_texture, uv, max(0.0, log2(max(1.0, texels)))).r;
            float density = cloud_density(point, regional, distance_km * pixel_angle);
            float depth = density * (0.72 + 0.28 * density) * min(1.0, 0.063 * (top - base));
            float amount = (1.0 - coverage) * (1.0 - exp(-depth));
            weighted_depth += amount * (0.50 + 0.53 * t);
            coverage += amount;
        }
        if (coverage > 0.0) {
            cloud_radiance = light * (weighted_depth / coverage);
            if (show_atmosphere) {
                air_integrate(atmosphere_observer, ray, sun_dir, earth_radius, 0.0, cloud_distance, 12, view_column, air_radiance);
                cloud_radiance = air_compose(cloud_radiance, view_column, air_radiance);
            }
        }
    }

    float sky_distance = air_exit(atmosphere_observer, ray, earth_radius + AIR_TOP_KM);
    if (ground) {
        sky_distance = ground_offset / (-eye_projection + sqrt(ground_discriminant));
        background = local_ground(ray, site_up, sun_dir, normalize(moon_delta), SCREEN_PIXEL_SIZE.y);
    }
    float start = coverage > 0.0 ? cloud_distance : 0.0;
    vec3 sky = background;
    if (show_atmosphere) {
        air_integrate(atmosphere_observer, ray, sun_dir, earth_radius, start, sky_distance, 20, view_column, air_radiance);
        sky = air_compose(background, view_column, air_radiance);
    }
    if (show_atmosphere && response > 0.0) {
        // Light scattered from beyond the umbra forms a twilight belt in
        // every azimuth. Fade its ground reflection faster below the horizon.
        float altitude = dot(ray, site_up);
        float belt = exp(-abs(altitude) * (ground ? 34.0 : 13.0));
        sky += response * belt * mix(vec3(0.082, 0.055, 0.10), vec3(0.49, 0.17, 0.036), belt);
    }
    vec3 composite = mix(sky, cloud_radiance, coverage);
    if (!ground && sky_glow > 0.0) {
        float night = 1.0 - smoothstep(-0.208, -0.087, dot(sun_dir, site_up));
        float horizon = 1.0 + 1.1 * pow(1.0 - max(0.0, dot(ray, site_up)), 2.0);
        composite += sky_glow * night * horizon * vec3(1.0, 0.58, 0.28);
    }
    vec3 color = air_linear_to_srgb(composite);
    if (show_horizon_grid) {
        float altitude = asin(clamp(dot(ray, site_up), -1.0, 1.0));
        float azimuth = atan(dot(ray, site_east), dot(ray, site_north));
        float lines = max(grid_line(altitude / radians(10.0)), grid_line(azimuth / radians(15.0)));
        color = mix(color, vec3(0.40, 0.66, 0.83), 0.50 * lines);
    }
    COLOR = vec4(color, 1.0);
}
