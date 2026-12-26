// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseNebulaJourneys(string directory)
    {
        string output = System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE") ?? directory;
        Directory.CreateDirectory(output);
        var epoch = JulianInstant.FromJulianDate(2455754.35, TimeScale.Tdb);
        string path=Path.Combine(directory,"nebula.stscene");
        ScenarioFile.Save(path,new([new(epoch,CameraMode.Solar,SolarSystemSample.EarthId,false),
            new(epoch.AddSeconds(3600),CameraMode.Satellites,Jason,false)],false,0,0,DeltaTModel.MorrisonStephenson2004));
        Require(_scene.LoadScenario(path),"The nebula workspace must open with an independent Jason observer.");
        var other=Session[1]; var renderer=_scene.Renderer(0);
        RenderingServer.ViewportSetMeasureRenderTime(renderer.GetViewport().GetViewportRid(),true);
        await Click(Find<Button>("JourneysTab")); var choice=Find<OptionButton>("JourneyChoice");
        Session.SetSkyLayers(0, new(true,false,false,false) { DeepSky=true, GalaxyQuality=GalacticVolumeQuality.Detailed });
        foreach (string key in new[] { "m42","b33","m16","m1","ngc-7293","ngc-2237","m57","m27" })
        {
            var id = new ObjectId("dso/"+key);
            var story = new NebulaExperience(Session.World.DeepSky.Find(id)!,Session.World.StellarOrigin);
            var camera = story.CameraAt(story.PortraitSeconds);
            Session.OpenJourneyCamera(0,epoch,camera,story.FieldOfViewAt(story.PortraitSeconds));
            _scene.Seek(0,epoch);
            using var front = await Capture(key+"-portrait.png");
            Require(renderer.NebulaVolumeVisible(id), "Expected a nebula field for " + key);
            if (key == "m1")
            {
                renderer.NebulaSeconds = 0.5;
                using var faint = await Capture("crab-faint.png");
                renderer.NebulaSeconds = 0;
                using var again = await Capture("crab-bright.png");
                Require(Changed(front, faint) > 0.000001 && Changed(front, again) < 0.000001,
                    "The pulse must follow the seekable presentation clock, independent of frame time.");
            }
            ScenarioFile.Save(Path.Combine(output,key+".stscene"),new([Session[0]],false,0,0,Session.DeltaT));
        }
        Session.SetSkyLayers(0, default);
        foreach (int selected in new[]{7,8,9,10,11,12,4,5})
        {
            var id=NebulaExperience.Featured[selected < 6 ? selected-4 : selected-5];
            var story=new NebulaExperience(Session.World.DeepSky.Find(id)!,Session.World.StellarOrigin);
            await Click(choice); await ChooseMenuItem(choice.GetPopup(),selected);
            await Click(Find<Button>("StartJourney")); await Click(Find<Button>("PauseJourney"));
            var frames=new Dictionary<string,Image>();
            try
            {
                foreach (var chapter in story.Timeline.Chapters)
                {
                    await Click(Find<Button>("JourneyChapter_"+chapter.Id));
                    Require(renderer.NebulaVolumeVisible(id) && Session[0].Navigation==story.CameraAt(chapter.Seconds) &&
                        Session[0].Epoch==epoch && Session[1]==other,"Every chapter must show the same three-dimensional cloud while preserving both physical clocks and the independent camera.");
                    frames.Add(chapter.Id,await Capture(id.Value[4..]+"-"+chapter.Id+".png"));
                }
                double side=Changed(frames["pn-front"],frames["pn-side"]);
                double inside=Changed(frames["pn-front"],frames[story.Timeline.At(82).Chapter.Id]);
                Require(side>.002 && inside>.002,$"Different directions and an inside view must change volume pixels: {side:F5}/{inside:F5}.");
                var (red,cyan)=Colors(frames["pn-front"]);
                if (selected is 4 or 5) Require(red>30 && cyan>30,$"The cloud must contain both coloured emission layers: red={red}, cyan={cyan}.");
                GD.Print($"Nebula GPU {id.Value}: side {side:F5}, inside {inside:F5}, red/cyan samples {red}/{cyan}.");
            }
            finally { foreach(var frame in frames.Values) frame.Dispose(); }
            double left=40,right=60;
            for(int step=0;step<40;step++)
            {
                double middle=(left+right)*.5;
                if(story.CameraAt(middle).Placement!.Value.OffsetKilometers.Length>story.Model.Source.RadiusKilometers) left=middle; else right=middle;
            }
            // Hold orientation and render scale constant: isolate crossing the density boundary from tour rotation.
            var boundaryPose=story.CameraAt((left+right)*.5);
            var placement=boundaryPose.Placement!.Value;
            var outward=placement.OffsetKilometers/placement.OffsetKilometers.Length;
            Boundary(1.0001);
            Require(Session[0].Navigation!.Value.Placement!.Value.OffsetKilometers.Length>story.Model.Source.RadiusKilometers,"The first boundary capture must actually be outside the cloud.");
            using(var outside=await Capture(id.Value[4..]+"-boundary-outside.png"))
            {
                Boundary(.9999);
                Require(Session[0].Navigation!.Value.Placement!.Value.OffsetKilometers.Length<story.Model.Source.RadiusKilometers,"The second boundary capture must actually be inside the cloud.");
                using var inside=await Capture(id.Value[4..]+"-boundary-inside.png");
                double boundary=Changed(outside,inside);
                Require(boundary<.002,$"Entering the volume must not reveal a flat edge or pop: {boundary:F6}.");
                GD.Print($"Nebula boundary GPU {id.Value}: {boundary:F6}.");
            }
            void Boundary(double radius)
            {
                Session.OpenJourneyCamera(0,epoch,boundaryPose with {RangeKilometers=story.Model.Source.RadiusKilometers,
                    Placement=placement with {OffsetKilometers=outward*(story.Model.Source.RadiusKilometers*radius)}},65);
                _scene.Seek(0,epoch);
            }
            await Click(Find<Button>("JourneySpace"));
            var navigation=Session[0].Navigation;
            await Click(Find<Button>("LayersTab")); await Click(Find<CheckButton>("DeepSkyLayer"));
            Require(!renderer.NebulaVolumeVisible(id) && Session[0].Navigation==navigation,"The deep-sky layer must hide a selected cloud without moving its camera.");
            await Click(Find<CheckButton>("DeepSkyLayer")); await Click(Find<Button>("JourneysTab"));
            Require(renderer.NebulaVolumeVisible(id),"Restoring the layer must restore the cloud.");
            if(selected==4) await Occlusion(story.Model.Source.RadiusKilometers);
            var quality=Find<OptionButton>("JourneyQuality");
            foreach(int index in new[]{0,2,1})
            {
                await Click(quality);
                // Allow the popup to finish placing itself before the first navigation key.
                await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
                await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
                await ChooseMenuItem(quality.GetPopup(),index);
                Require(quality.Selected == index, "The requested volume quality must actually be selected.");
                using var frame=await Capture(id.Value[4..]+"-quality-"+index+".png");
                double gpu=RenderingServer.ViewportGetMeasuredRenderTimeGpu(renderer.GetViewport().GetViewportRid());
                GD.Print($"Nebula {id.Value} quality {index}: GPU {gpu:F3} ms.");
                if(gpu>0) Require(gpu<80,"The bounded cloud renderer must fit the acceptance machine's GPU budget.");
            }
        }
        var progress=Find<HSlider>("JourneyProgress"); progress.Value=55;
        await Click(Find<Button>("PlayJourney")); double previous=progress.Value;
        await Until(()=>progress.Value>previous+.2,"Flying continuously into the nebula");
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.Tab);
        Require(Find<Button>("PlayJourney").Disabled && Session[1]==other,"Changing observers must pause the bound nebula tour.");
        await KeyPress(Key.Tab); await Click(Find<Button>("RestartJourney"));
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.Escape);
        Require(!Find<Button>("PlayJourney").Disabled,"Escape must retain a resumable nebula tour.");
        if(!Find<Button>("JourneyChapter_pn-inside").IsVisibleInTree()) await Click(Find<Button>("JourneysTab"));
        await Click(Find<Button>("JourneyChapter_pn-inside"));
        var saved=Session.CaptureScenario(0); ScenarioFile.Save(path,saved);
        using(var workspace=_scene.GetViewport().GetTexture().GetImage()) workspace.SavePng(Path.Combine(output,"nebula-workspace.png"));
        await Click(Find<Button>("AddOnsTab")); await Click(Find<Button>("ReloadAddOns"));
        await Until(()=>Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."),StringComparison.Ordinal),"Reloading inside a nebula",45);
        RequireScenario(saved,Session.CaptureScenario(0),"Reload retains independent inside-nebula and Jason cameras/epochs/Delta-T");
        Require(_scene.LoadScenario(path),"The inside-nebula camera must reopen.");
        RequireScenario(saved,Session.CaptureScenario(0),"Saved nebula camera and quality");
        using(var restored=await Capture("nebula-restored.png")) { }
        Require(renderer.NebulaVolumeVisible(new("dso/m27")),"The volume must remain navigable without prepared playback.");
        await ImportedShell();
        GD.Print("UI: Eight nebula volumes, multiple directions/inside views, foreground and embedded occlusion, bounded quality, continuous playback, observer binding and reload/scene cameras/epochs/Delta-T passed.");

        async Task ImportedShell()
        {
            const string variable="SPACETANGENT_DSC_ROOT";
            string? original=System.Environment.GetEnvironmentVariable(variable);
            string root=Path.Combine(directory,"authored-shell"); Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root,"shell.dsc"),"""
                Nebula "M 57:Authored Shell" { RA 18.8931 Dec 33.0287 Distance 2500 Radius 1 Type "PlanetaryShell" Angle 25 Axis [0 1 0] }
                Nebula "Shell Witness 1" { RA 18.8932 Dec 33.0287 Distance 2500 Radius 1 Type "Planetary" }
                Nebula "Shell Witness 2" { RA 18.8933 Dec 33.0287 Distance 2500 Radius 1 Type "Planetary" }
                Nebula "Shell Witness 3" { RA 18.8934 Dec 33.0287 Distance 2500 Radius 1 Type "Planetary" }
                Nebula "Shell Witness 4" { RA 18.8935 Dec 33.0287 Distance 2500 Radius 1 Type "Planetary" }
                """);
            try
            {
                System.Environment.SetEnvironmentVariable(variable,root);
                Require(await _scene.ReloadAddOns(),"The authored shell-profile DSC must load through the real importer.");
                var body=Session.World.DeepSky.Find(new("dso/m57"))!;
                Require(PlanetaryNebulaModel.For(body)?.Shape==PlanetaryNebulaShape.Shell,"An imported planetary hint must override the default ring shape.");
                await Click(Find<Button>("JourneysTab")); await Click(choice); await ChooseMenuItem(choice.GetPopup(),4);
                await Click(Find<Button>("StartJourney")); await Click(Find<Button>("PauseJourney"));
                using(var shell=await Capture("authored-shell.png")) { }
                Require(renderer.NebulaVolumeVisible(body.Id),"The imported generic shell must render as a volume.");
                var ids=Session.World.DeepSky.Objects.Where(item=>item.Name.StartsWith("Shell Witness",StringComparison.Ordinal)).Select(item=>item.Id).Append(body.Id).ToArray();
                Require(ids.Count(renderer.NebulaVolumeVisible)==4,"A dense catalogue must stay within the four-volume pool while keeping the selected nebula.");
                GD.Print("Nebula GPU: authored DSC shell/orientation override, generic planetary profile and four-volume cap passed.");
            }
            finally
            {
                System.Environment.SetEnvironmentVariable(variable,original);
                Require(await _scene.ReloadAddOns() && _scene.LoadScenario(path),"The original catalogue and independent cameras must return after authored-shell acceptance.");
            }
        }

        async Task Occlusion(double radiusKilometers)
        {
            var camera=renderer.NavigationCameraNode;
            double units=Session[0].Navigation!.Value.RangeKilometers/48;
            float radius=(float)(radiusKilometers/units);
            float distance=camera.Position.Length();
            using var geometry=new SphereMesh{Radius=1,Height=2,RadialSegments=32,Rings=16};
            using var material=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoColor=new(0,1,0)};
            var marker=new MeshInstance3D{Mesh=geometry,MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off}; renderer.AddChild(marker);
            try
            {
                double[] red=new double[3];
                foreach(var (factor,index) in new[]{(.5f,0),(1.01f,1),(1.4f,2)})
                {
                    marker.Position=camera.Position-camera.Basis.Z*distance*factor+camera.Basis.X*radius*.53f*factor;
                    marker.Scale=Vector3.One*radius*.075f*factor;
                    using var frame=await Capture("depth-"+index+".png");
                    var point=camera.UnprojectPosition(marker.Position);
                    var colour=frame.GetPixel((int)point.X,(int)point.Y); red[index]=colour.R;
                    if(index==0) Require(colour.G>.9 && colour.R<.03 && colour.B<.03,"An opaque foreground object must hide the cloud completely.");
                }
                Require(red[1]>.02 && red[2]>red[1]+.005,$"An embedded object must receive only the gas in front, not the complete column: {red[1]:F4}/{red[2]:F4}.");
                GD.Print($"Nebula depth GPU: front/embedded/behind red={red[0]:F4}/{red[1]:F4}/{red[2]:F4}.");
            }
            finally { renderer.RemoveChild(marker); marker.Free(); }
        }
        async Task<Image> Capture(string filename)
        {
            for(int i=0;i<6;i++) await ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var frame=renderer.GetViewport().GetTexture().GetImage();
            Require(frame.SavePng(Path.Combine(output,filename))==Error.Ok,"The cloud capture must save.");return frame;
        }
        static double Changed(Image a,Image b)
        {
            double sum=0;int count=0;
            for(int y=0;y<a.GetHeight();y+=3) for(int x=0;x<a.GetWidth();x+=3){sum+=Math.Abs(a.GetPixel(x,y).Luminance-b.GetPixel(x,y).Luminance);count++;}
            return sum/count;
        }
        static (int Red,int Cyan) Colors(Image frame)
        {
            int red=0,cyan=0;
            for(int y=0;y<frame.GetHeight();y+=3) for(int x=0;x<frame.GetWidth();x+=3)
            {var p=frame.GetPixel(x,y); if(p.R>p.G*1.3 && p.R>.1) red++; if(p.G>p.R*1.3 && p.B>p.R*1.3 && p.G>.1) cyan++;}
            return(red,cyan);
        }
    }
}
