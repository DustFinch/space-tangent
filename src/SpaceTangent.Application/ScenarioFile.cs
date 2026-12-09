// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Application;

public sealed record SimulationScenario(IReadOnlyList<ObserverView> Views, bool Synchronized, int ClockOwner,
    int ActiveView, DeltaTModel DeltaT)
{
    public ViewSplit SplitLayout { get; init; }
    public ObserverLayout? Layout { get; init; }
    public bool NightMode { get; init; }
}

/// <summary>Persists observer settings with exact TDB epochs and stable catalog IDs.</summary>
public static class ScenarioFile
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    // The signature distinguishes this format from retired development scenes that also used version 1.
    private const string FormatId = "spacetangent.scenario";
    private const int CurrentVersion = 1;
    internal const int MaximumBytes = 256 * 1024;
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = ObserverLayout.MaximumViews + 8,
        WriteIndented = true,
        Converters =
        {
            new ObjectIdConverter(),
            new JsonStringEnumConverter<CameraMode>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<ViewSplit>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<NavigationFrame>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<BodyReferenceMarks>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<SkyCultureNames>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<CameraSensorPreset>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<DeltaTModel>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    };

    private sealed class ObjectIdConverter : JsonConverter<ObjectId>
    {
        public override ObjectId Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String) throw new JsonException("Expected an object ID string.");
            try { return new(reader.GetString()!); }
            catch (ArgumentException error) { throw new JsonException("Invalid object ID.", error); }
        }
        public override void Write(Utf8JsonWriter writer, ObjectId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    internal static byte[] Encode(SimulationScenario scenario)
    {
        ObserverLayout.Restore(scenario.Layout, scenario.Views.Count, scenario.SplitLayout);
        if (scenario.Views.Any(view => view.Epoch.Scale != TimeScale.Tdb))
            throw new InvalidDataException("A scenario needs TDB views.");
        if (scenario.Views.Any(view => view.Navigation is { } pose && !pose.IsValid()))
            throw new InvalidDataException("The scenario has an invalid camera pose.");
        if (scenario.Views.Any(view => view.EarthObserver is { } earth && !earth.IsValid()))
            throw new InvalidDataException("The scenario has an invalid Earth observer camera.");
        if (scenario.Views.Any(view => !view.Places.IsValid()) ||
            scenario.Views.Where(view => view.Places.HasIdentity).Select(view => view.Places.ViewKey).Distinct().Count() !=
            scenario.Views.Count(view => view.Places.HasIdentity))
            throw new InvalidDataException("The scenario has invalid or duplicate observing place identities.");
        if (!Enum.IsDefined(scenario.SplitLayout) ||
            scenario.Views.Any(view => (view.FieldOfViewDegrees is { } field && !ObserverView.ValidFieldOfView(field)) ||
                (view.PlaybackRate is { } rate && !ObserverView.ValidPlaybackRate(rate))))
            throw new InvalidDataException("The scenario has an invalid layout or field of view.");
        if (scenario.Views.Any(view => (view.ReferenceMarks & ~BodyReferenceMarks.All) != 0))
            throw new InvalidDataException("The scenario has unsupported reference marks.");
        if (scenario.Views.Any(view => view.Optics is { } optical && !optical.IsValid()))
            throw new InvalidDataException("The scenario has an invalid optics profile.");
        if (scenario.Views.Any(view => !view.Sky.IsValid()))
            throw new InvalidDataException("The scenario has invalid sky layer settings.");
        if (scenario.Views.Any(view => view.AutoOrbit is { } orbit && !orbit.IsValid()))
            throw new InvalidDataException("The scenario has an invalid camera orbit period.");
        if (scenario.Views.Any(view => view.MouseSensitivity is { } sensitivity && !ObserverView.ValidMouseSensitivity(sensitivity)))
            throw new InvalidDataException("The scenario has an invalid camera sensitivity.");
        if (scenario.Views.Any(view => view.LightTimeOffsetNanoseconds is { } offset && (offset < 0 || !view.LightTimeDelayed)))
            throw new InvalidDataException("The scenario has an invalid light-time offset.");
        var document = new Document
        {
            Format = FormatId,
            Version = CurrentVersion,
            Synchronized = scenario.Synchronized,
            NightMode = scenario.NightMode,
            ClockOwner = scenario.ClockOwner,
            ActiveView = scenario.ActiveView,
            SplitLayout = scenario.SplitLayout,
            Layout = scenario.Layout,
            DeltaT = scenario.DeltaT,
            Views = scenario.Views.Select(view => new View
            {
                DayTdb = view.Epoch.Day,
                NanosecondsOfDay = view.Epoch.NanosecondsOfDay,
                Camera = view.Mode,
                Selection = view.Selection?.Value,
                ScriptAimTarget = view.ScriptAimTarget?.Value,
                Playing = view.Playing,
                Terrain = view.Terrain,
                FieldOfViewDegrees = view.FieldOfViewDegrees,
                AutoOrbit = view.AutoOrbit,
                MouseSensitivity = view.MouseSensitivity,
                CameraInertia = view.CameraInertia,
                PlaybackRate = view.PlaybackRate,
                Navigation = view.Navigation is { } pose ? Camera.From(pose) : null,
                EarthObserver = view.EarthObserver,
                PlaceMemory = view.Places.HasIdentity ? new PlaceMemoryData(view.Places.ViewKey.ToString("N"), view.Places.Locations.ToArray()) : null,
                Sky = view.Sky.Visible || view.Sky.HasCultureSettings || view.Sky.HasSurveySettings || view.Sky.HasMeteorSettings || view.Sky.MinorBodyLabels || view.Sky.HideSatellites || view.Sky.HasBodyLayerSettings || view.Sky.CinematicBlackHoles || view.Sky.HasDeepSkyPreferences || view.Sky.HideClouds || view.Sky.HideAtmospheres || view.Sky.HideTerrain || view.Sky.PointerCoordinates || view.Sky.ZodiacalLight || view.Sky.Starlink.HasValue || view.Sky.SmallBodies.HasValue ? view.Sky : null,
                ReferenceMarks = view.ReferenceMarks,
                Optics = view.Optics,
                LightTimeDelayed = view.LightTimeDelayed,
                LightTimeOffsetNanoseconds = view.LightTimeOffsetNanoseconds
            }).ToArray()
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(document, Json);
        if (bytes.Length > MaximumBytes)
            throw new InvalidDataException("The scenario is too large.");
        return bytes;
    }

    public static void Save(string path, SimulationScenario scenario)
    {
        byte[] bytes = Encode(scenario);
        string destination = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, ".scene-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
            created = false;
        }
        finally
        {
            if (created)
                File.Delete(temporary);
        }
    }

    public static SimulationScenario Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        if (stream.Length is <= 0 or > MaximumBytes)
            throw new InvalidDataException("The scenario file has an invalid size.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
            throw new InvalidDataException("The scenario changed while it was being read.");
        return Decode(bytes);
    }

    internal static SimulationScenario Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is <= 0 or > MaximumBytes)
            throw new InvalidDataException("The scenario has an invalid size.");
        // JsonDocument may defer invalid UTF-8 property names until access and throw InvalidOperationException.
        // Treat malformed encoding as input data, before traversing or applying any part of the document.
        try { _ = StrictUtf8.GetCharCount(bytes); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("The scenario is not valid UTF-8.", error); }
        using (var syntax = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions { MaxDepth = Json.MaxDepth }))
        {
            UniqueFields(syntax.RootElement);
            if (syntax.RootElement.ValueKind != JsonValueKind.Object ||
                !syntax.RootElement.TryGetProperty("format", out var format) ||
                format.ValueKind != JsonValueKind.String || format.GetString() != FormatId)
                throw new InvalidDataException("Unsupported scenario format.");
        }
        Document document = JsonSerializer.Deserialize<Document>(bytes, Json)
            ?? throw new InvalidDataException("The scenario is empty.");
        if (document.Version != CurrentVersion)
            throw new InvalidDataException($"Unsupported scenario version {document.Version}.");
        if (!Enum.IsDefined(document.SplitLayout))
            throw new InvalidDataException("The scenario has an invalid layout.");
        if (document.Views is null || document.Views.Any(view => view is null))
            throw new InvalidDataException("The scenario has missing views.");
        ObserverLayout layout = ObserverLayout.Restore(document.Layout, document.Views.Length, document.SplitLayout);

        var views = new ObserverView[document.Views.Length];
        for (int i = 0; i < views.Length; i++)
        {
            View data = document.Views[i];
            ObserverPlaceMemory memory = data.PlaceMemory?.ToMemory() ?? default;
            if (data.DayTdb is < 0 or > JulianInstant.MaximumDay || data.NanosecondsOfDay is < 0 or >= JulianInstant.NanosecondsPerDay)
                throw new InvalidDataException("The scenario has an invalid epoch.");
            var epoch = new JulianInstant(data.DayTdb, data.NanosecondsOfDay, TimeScale.Tdb);
            ObjectId? selection = data.Selection is { } id ? Id(id) : null;
            NavigationCamera? navigation = data.Navigation?.ToPose();
            if (navigation is { } pose && !pose.IsValid())
                throw new InvalidDataException("The scenario has an invalid camera pose.");
            if (data.EarthObserver is { } earth && !earth.IsValid())
                throw new InvalidDataException("The scenario has an invalid Earth observer camera.");
            if (data.Sky is { } sky && !sky.IsValid())
                throw new InvalidDataException("The scenario has invalid sky layer settings.");
            if (data.FieldOfViewDegrees is { } field && !ObserverView.ValidFieldOfView(field))
                throw new InvalidDataException("The scenario has an invalid field of view.");
            if (data.PlaybackRate is { } rate && !ObserverView.ValidPlaybackRate(rate))
                throw new InvalidDataException("The scenario has an invalid playback rate.");
            if ((data.ReferenceMarks & ~BodyReferenceMarks.All) != 0)
                throw new InvalidDataException("The scenario has unsupported reference marks.");
            if (data.Optics is { } optical && !optical.IsValid())
                throw new InvalidDataException("The scenario has an invalid optics profile.");
            if (data.LightTimeOffsetNanoseconds is { } offset && (offset < 0 || !data.LightTimeDelayed))
                throw new InvalidDataException("The scenario has an invalid light-time offset.");
            if (data.AutoOrbit is { } orbit && !orbit.IsValid())
                throw new InvalidDataException("The scenario has an invalid camera orbit period.");
            if (data.MouseSensitivity is { } sensitivity && !ObserverView.ValidMouseSensitivity(sensitivity))
                throw new InvalidDataException("The scenario has an invalid camera sensitivity.");
            views[i] = new(epoch, data.Camera, selection, data.Playing)
            {
                Terrain = data.Terrain,
                FieldOfViewDegrees = data.FieldOfViewDegrees,
                AutoOrbit = data.AutoOrbit,
                MouseSensitivity = data.MouseSensitivity,
                CameraInertia = data.CameraInertia,
                PlaybackRate = data.PlaybackRate,
                Navigation = navigation,
                ScriptAimTarget = data.ScriptAimTarget is { } aim ? Id(aim) : null,
                EarthObserver = data.EarthObserver,
                Places = memory,
                Sky = data.Sky ?? default,
                ReferenceMarks = data.ReferenceMarks,
                Optics = data.Optics,
                LightTimeDelayed = data.LightTimeDelayed,
                LightTimeOffsetNanoseconds = data.LightTimeOffsetNanoseconds
            };
        }
        if (views.Where(view => view.Places.HasIdentity).Select(view => view.Places.ViewKey).Distinct().Count() !=
            views.Count(view => view.Places.HasIdentity))
            throw new InvalidDataException("The scenario has duplicate observing place identities.");
        return new(Array.AsReadOnly(views), document.Synchronized, document.ClockOwner, document.ActiveView, document.DeltaT)
            { SplitLayout = document.SplitLayout, Layout = layout.IsDefault ? null : layout, NightMode = document.NightMode };
    }

    // Identifiers come from the document, so an invalid one is invalid data rather than a caller defect.
    private static ObjectId Id(string value)
    {
        try { return new(value); }
        catch (ArgumentException error) { throw new InvalidDataException("The scenario has an invalid object ID.", error); }
    }

    internal static void UniqueFields(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty field in value.EnumerateObject())
            {
                if (!names.Add(field.Name))
                    throw new InvalidDataException($"Duplicate scenario field {field.Name}.");
                UniqueFields(field.Value);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (JsonElement item in value.EnumerateArray())
                UniqueFields(item);
    }

    private sealed class Document
    {
        public required string Format { get; init; }
        public required int Version { get; init; }
        public required bool Synchronized { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool NightMode { get; init; }
        public required int ClockOwner { get; init; }
        public required int ActiveView { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public ViewSplit SplitLayout { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ObserverLayout? Layout { get; init; }
        public required DeltaTModel DeltaT { get; init; }
        public required View[] Views { get; init; }
    }

    private sealed class View
    {
        public required long DayTdb { get; init; }
        public required long NanosecondsOfDay { get; init; }
        public required CameraMode Camera { get; init; }
        public required string? Selection { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ScriptAimTarget { get; init; }
        public required bool Playing { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public LunarTerrainCamera? Terrain { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? FieldOfViewDegrees { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CameraAutoOrbit? AutoOrbit { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? MouseSensitivity { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool CameraInertia { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? PlaybackRate { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Camera? Navigation { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public EarthObserverCamera? EarthObserver { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PlaceMemoryData? PlaceMemory { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SkyLayerSettings? Sky { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public BodyReferenceMarks ReferenceMarks { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ObserverOptics? Optics { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool LightTimeDelayed { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? LightTimeOffsetNanoseconds { get; init; }
    }

    private sealed record PlaceMemoryData(string Key, EarthObserverCamera[] Locations)
    {
        public ObserverPlaceMemory ToMemory()
        {
            if (!Guid.TryParseExact(Key, "N", out Guid key) || Locations is null)
                throw new InvalidDataException("The observing place memory is invalid.");
            return ObserverPlaceMemory.FromSaved(key, Locations);
        }
    }

    private sealed record Camera(double AnchorX, double AnchorY, double AnchorZ, double RangeKilometers,
        double AzimuthRadians, double ElevationRadians, string? Target, bool Tracking)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Placement? ObserverPlacement { get; init; }

        internal static Camera From(NavigationCamera pose) => new(pose.AnchorKilometers.X, pose.AnchorKilometers.Y,
            pose.AnchorKilometers.Z, pose.RangeKilometers, pose.AzimuthRadians, pose.ElevationRadians,
            pose.Target?.Value, pose.Tracking)
        {
            ObserverPlacement = pose.Placement is { } placement ? Placement.From(placement) : null
        };

        internal NavigationCamera ToPose() => new(new(AnchorX, AnchorY, AnchorZ), RangeKilometers,
            AzimuthRadians, ElevationRadians, Target is { } id ? Id(id) : null, Tracking)
        {
            Placement = ObserverPlacement?.ToPlacement()
        };
    }

    private sealed record Placement(Components Offset, Components Forward, Components Up, bool BodyFixed)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public NavigationFrame Frame { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Reference { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CatalogueFrameData? CatalogueFrame { get; init; }

        internal static Placement From(NavigationPlacement pose) =>
            new(Components.From(pose.OffsetKilometers), Components.From(pose.Forward), Components.From(pose.Up), pose.BodyFixed)
            {
                Frame = pose.Frame, Reference = pose.Reference?.Value,
                CatalogueFrame = pose.CatalogueFrame is { } frame
                    ? new(frame.SelectionEpoch.Day, frame.SelectionEpoch.NanosecondsOfDay, frame.Orbit) : null
            };

        internal NavigationPlacement ToPlacement() => new(Offset.ToVector(), Forward.ToVector(), Up.ToVector(), BodyFixed)
            {
                Frame = Frame, Reference = Reference is { } id ? Id(id) : null,
                CatalogueFrame = CatalogueFrame is { } frame
                    ? new(new(frame.Day, frame.NanosecondsOfDay, TimeScale.Tdb), frame.Orbit) : null
            };
    }

    private sealed record CatalogueFrameData(long Day, long NanosecondsOfDay, bool Orbit);

    private readonly record struct Components(double X, double Y, double Z)
    {
        internal static Components From(Vector3d vector) => new(vector.X, vector.Y, vector.Z);
        internal Vector3d ToVector() => new(X, Y, Z);
    }
}
