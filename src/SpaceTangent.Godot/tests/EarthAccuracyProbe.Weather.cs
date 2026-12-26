// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;
using SpaceTangent.Godot.Simulation;

namespace SpaceTangent.Godot.Tests;

public partial class EarthAccuracyProbe
{
    // Controlled, unchanging maps isolate lighting from continents and seasonal cloud cover.
    private async Task ExerciseWeather(SolarSystemSample sample, SurfaceTextures maps, string output)
    {
        var port = new SubViewport { Size = new(640, 480), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(port);
        var globe = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 192, Rings = 96 } };
        port.AddChild(globe);
        var camera = new Camera3D { Position = Vector3.Back * 3, Fov = 44 };
        port.AddChild(camera);
        camera.MakeCurrent();
        var model = DeltaTModel.MorrisonStephenson2004;
        using var ocean = Solid(new Color("083365"));
        using var land = Solid(new Color("653308"));
        using var city = Solid(new Color("383838"));
        using var deck = Solid(new Color("dddddd"));
        var sky = new EarthOrbitRenderer(globe, new(ocean, city, deck), null);
        sky.Update(sample, model, false, false);
        var mat = (ShaderMaterial)globe.MaterialOverride;
        mat.SetShaderParameter("world_to_earth", Basis.Identity);
        mat.SetShaderParameter("solar_eclipse_active", false);
        mat.SetShaderParameter("sun_direction", Vector3.Back);
        mat.SetShaderParameter("moon_direction", Vector3.Forward);
        mat.SetShaderParameter("lunar_strength", 0f);
        using var specular = await Capture(port);
        mat.SetShaderParameter("day_map", land);
        using var matte = await Capture(port);
        if (Center(specular).G < Center(matte).G + 0.15f)
            throw new InvalidOperationException("Missing solar reflection or the land mask was lost.");

        mat.SetShaderParameter("day_map", ocean);
        mat.SetShaderParameter("has_night_map", false);
        mat.SetShaderParameter("sun_direction", Vector3.Forward);
        mat.SetShaderParameter("moon_direction", Vector3.Back);
        mat.SetShaderParameter("lunar_strength", 0.12f);
        using var moon = await Capture(port);
        mat.SetShaderParameter("lunar_strength", 0f);
        using var dark = await Capture(port);
        if (Center(moon).B < Center(dark).B + 0.06f)
            throw new InvalidOperationException("Missing lunar reflection on the night ocean.");
        mat.SetShaderParameter("has_cloud_map", true);
        using var rural = await Capture(port);
        mat.SetShaderParameter("has_night_map", true);
        using var urban = await Capture(port);
        mat.SetShaderParameter("has_cloud_map", false);
        using var clear = await Capture(port);
        // Attenuating the ground alone would leave less than a quarter of the signal.
        if (Center(urban).R < Center(rural).R + 0.06f || Center(urban).R < Center(clear).R * 0.65f)
            throw new InvalidOperationException("Missing scattering of city lights in the cloud deck.");

        mat.SetShaderParameter("has_night_map", false);
        mat.SetShaderParameter("show_atmosphere", true);
        using var aurora = await Capture(port);
        int curtains = 0;
        for (int y = 0; y < port.Size.Y; y += 2)
        for (int x = 0; x < port.Size.X; x += 2)
        {
            Color pixel = aurora.GetPixel(x, y);
            if (pixel.G > 0.12f && pixel.G > pixel.B * 1.15f && pixel.G > pixel.R * 1.5f)
                curtains++;
        }
        if (curtains is < 150 or > 12000)
            throw new InvalidOperationException($"Unexpected polar curtain coverage: {curtains}.");
        GD.Print($"Earth weather GPU: sun {Center(specular)}, moon {Center(moon)}, city {Center(urban)}, aurora {curtains}.");

        if (System.Environment.GetEnvironmentVariable("SPACETANGENT_WEATHER_MAPS") == "1")
        {
            var textures = EarthOrbitTextures.Load(maps) ?? throw new InvalidOperationException("Missing Earth maps.");
            mat.SetShaderParameter("day_map", textures.Day);
            mat.SetShaderParameter("night_map", textures.Night ?? throw new InvalidOperationException("Missing night lights."));
            mat.SetShaderParameter("cloud_map", maps.Clouds);
            mat.SetShaderParameter("has_cloud_map", true);
            mat.SetShaderParameter("has_night_map", true);
            port.Size = new(1280, 720);
            foreach (var (name, direction, distance) in new[] {
                ("poles", Vector3.Back, 3f),
                ("terminator", new Vector3(1, 0.6f, -0.15f).Normalized(), 2.85f),
                ("ocean", new Vector3(-0.88f, -0.45f, 0.12f).Normalized(), 2.5f),
                ("orbit", new Vector3(-0.75f, -0.55f, 0.38f).Normalized(), 1.08f) })
            {
                camera.Position = direction * distance;
                camera.LookAt(Vector3.Zero, Vector3.Up);
                if (name == "ocean") mat.SetShaderParameter("sun_direction", direction);
                using var frame = await Capture(port);
                if (frame.SavePng(Path.Combine(output, $"weather-{name}.png")) != Error.Ok)
                    throw new IOException("Weather capture failed.");
            }
        }
        port.QueueFree();

        static Color Center(Image image) => image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 2);
        static ImageTexture Solid(Color color)
        {
            using var image = Image.CreateEmpty(16, 8, false, Image.Format.Rgb8);
            image.Fill(color);
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        }
    }
}
