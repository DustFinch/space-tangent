// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Ephemerides;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseCompactJourneys(string directory)
    {
        string output=System.Environment.GetEnvironmentVariable("SPACETANGENT_JOURNEY_CAPTURE")??directory;
        Directory.CreateDirectory(output);
        var epoch=JulianInstant.FromJulianDate(2455754.35,TimeScale.Tdb);
        string path=Path.Combine(directory,"compact.stscene");
        ScenarioFile.Save(path,new([new(epoch,CameraMode.Solar,SolarSystemSample.EarthId,false),
            new(epoch.AddSeconds(3600),CameraMode.Satellites,Jason,false)],false,0,0,DeltaTModel.MorrisonStephenson2004));
        Require(_scene.LoadScenario(path),"The compact-object workspace must load with an independent Jason observer.");
        var other=Session[1]; var renderer=_scene.Renderer(0);
        RenderingServer.ViewportSetMeasureRenderTime(renderer.GetViewport().GetViewportRid(),true);
        await Click(Find<Button>("JourneysTab")); var choice=Find<OptionButton>("JourneyChoice");
        await Click(choice); await ChooseMenuItem(choice.GetPopup(),6);
        var objects=Find<OptionButton>("CompactJourneyObject");
        var emission=Find<OptionButton>("CompactJourneyEmission");
        var quality=Find<OptionButton>("CompactJourneyQuality");
        foreach(int objectIndex in new[]{0,1,2})
        {
            // The chapter list can change height after the last seek. Let the scroll
            // container finish layout before sending the next synthetic click.
            for (Node? node = objects.GetParent(); node != null; node = node.GetParent())
                if (node is ScrollContainer scroll) scroll.EnsureControlVisible(objects);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await Click(objects);
            await Until(() => objects.GetPopup().Visible, "Opening the compact object selector");
            await ChooseMenuItem(objects.GetPopup(),objectIndex);
            await Click(Find<Button>("StartJourney")); await Click(Find<Button>("PauseJourney"));
            var hole=Session.World.BlackHoles.Find(BlackHoleExperience.Featured[objectIndex])!;
            var story=BlackHoleExperience.FromSnapshot(Session.World,Session.World.Graph.Evaluate(epoch,Session.DeltaT),hole.Id);
            foreach(var chapter in story.Timeline.Chapters)
            {
                await Click(Find<Button>("JourneyChapter_"+chapter.Id));
                Require(renderer.GetViewport().Msaa3D == Viewport.Msaa.Disabled, "Lens rays must not pay for planet MSAA.");
                Require(renderer.CompactLensVisible && Session[0].Navigation==story.CameraAt(chapter.Seconds) &&
                    Session[0].Epoch==epoch && Session[1]==other,"Every compact chapter must keep its safe local camera, scientific clock and the independent observer.");
                using var image=await Capture(hole.Id.Value[11..]+"-"+chapter.Id+".png");
                if (objectIndex == 2 && chapter.Id is "bh-approach" or "bh-ring" or "bh-close")
                {
                    CheckBinaryLimb(image, chapter.Id);
                    if (System.Environment.GetEnvironmentVariable("SPACETANGENT_PROFILE_COMPACT") == "1")
                    {
                        await MeasureViews(output, "profile-" + chapter.Id);
                        RenderingServer.ViewportSetMeasureRenderTime(renderer.GetViewport().GetViewportRid(), true);
                    }
                }
            }
            await Click(Find<Button>("JourneyChapter_bh-ring"));
            await Until(()=>renderer.GalacticSkyVisible,"Publishing the real galactic background at the compact object",90);
            using var illustrative=await Capture(hole.Id.Value[11..]+"-illustrative.png");
            await Click(emission); await ChooseMenuItem(emission.GetPopup(),0);
            using var physical=await Capture(hole.Id.Value[11..]+"-physical.png");
            double modes=Changed(illustrative,physical);
            Require(modes>.002,$"Physical and explicitly illustrative emission must differ in actual pixels: {modes:F5}.");
            GD.Print($"Compact modes GPU {hole.Id.Value}: {modes:F5}.");
            Require(Find<CheckButton>("CompactJourneyJets").Disabled && Session[1]==other,"Illustrative plasma controls must be disabled in physical mode without affecting the other observer.");
            if(objectIndex==0) await LensGeometry();
            await Click(emission); await ChooseMenuItem(emission.GetPopup(),1);
            await Click(Find<Button>("JourneyChapter_bh-polar"));
            using(var on=await Capture(hole.Id.Value[11..]+"-plasma.png"))
            {
                await Click(Find<CheckButton>("CompactJourneyJets"));
                using var noJets=await Capture(hole.Id.Value[11..]+"-no-jets.png");
                await Click(Find<CheckButton>("CompactJourneyCorona"));
                using var noCorona=await Capture(hole.Id.Value[11..]+"-no-corona.png");
                double jets=Changed(on,noJets),corona=Changed(noJets,noCorona);
                Require(jets>.00001 && corona>.00001,$"Frozen plasma comparisons must show actual jets and corona: {jets:F6}/{corona:F6}.");
                GD.Print($"Compact plasma GPU {hole.Id.Value}: jets {jets:F6}, corona {corona:F6}.");
            }
            await Click(Find<CheckButton>("CompactJourneyJets")); await Click(Find<CheckButton>("CompactJourneyCorona"));
            await Click(Find<Button>("JourneyChapter_bh-ring"));
            var camera=Session[0].Navigation;
            var logicalSize=renderer.GetViewport().GetVisibleRect().Size;
            var direction=renderer.PointerDirection(logicalSize/2); var pick=renderer.PickObject(logicalSize/2);
            foreach(int index in new[]{0,2,1})
            {
                await Click(quality); await ChooseMenuItem(quality.GetPopup(),index);
                using var image=await Capture(hole.Id.Value[11..]+"-quality-"+index+".png");
                if (objectIndex == 2) CheckBinaryLimb(image, "quality-" + index);
                double scale=renderer.GetViewport().Scaling3DScale;
                GD.Print($"Compact quality state: requested={index}; scale={scale}; cameraSame={Session[0].Navigation==camera}; otherSame={Session[1]==other}; otherScale={_scene.Renderer(1).GetViewport().Scaling3DScale}; savedQuality={Session[0].Sky.CompactQuality}.");
                Require(Math.Abs(scale-CompactObjectAppearance.RenderScale((CompactRenderQuality)index))<1e-6 &&
                    Session[0].Navigation==camera && Session[1]==other && _scene.Renderer(1).GetViewport().Scaling3DScale==1,
                    "Quality must alter only this view's 3D sampling resolution, retaining camera geometry and the other observer.");
                Require(renderer.GetViewport().GetVisibleRect().Size==logicalSize && renderer.PointerDirection(logicalSize/2)==direction && renderer.PickObject(logicalSize/2)==pick,
                    "Quality must retain logical projection, pointer rays and object picking.");
                double gpu=RenderingServer.ViewportGetMeasuredRenderTimeGpu(renderer.GetViewport().GetViewportRid());
                GD.Print($"Compact quality {hole.Id.Value} {index}: 3D scale {scale:F2}, GPU {gpu:F3} ms.");
                if(gpu>0) Require(gpu<80,"The bounded compact renderer must stay within the acceptance machine's per-view GPU budget.");
            }
            if (objectIndex == 2)
            {
                renderer.CompactRayCheck = true;
                _scene.Seek(0,epoch);
                using var mask = await Capture("cyg-kerr-mask.png");
                var axis = hole.DiskAxis()!.Value;
                var xAxis = Vector3d.Cross(axis, new(0,0,1)); xAxis /= xAxis.Length;
                var local = new Basis3d(xAxis,Vector3d.Cross(axis,xAxis),axis).Transpose();
                var pose = camera!.Value.Placement!.Value;
                var eye = local.Transform(pose.OffsetKilometers) * (2/hole.SchwarzschildRadiusKilometers);
                var right = Vector3d.Cross(pose.Forward,pose.Up);
                var state = Session.World.Graph.Evaluate(epoch,Session.DeltaT);
                state.TryState(SimulationWorld.CygnusCompanionId,out var star);
                var donor = local.Transform(star.PositionKilometers-story.AnchorKilometers);
                double radius = SimulationWorld.CygnusCompanionRadiusKilometers;
                int matches=0, hit=0, shadow=0, count=0;
                for(int y=15;y<mask.GetHeight();y+=20)
                for(int x=15;x<mask.GetWidth();x+=20)
                {
                    double pixel=2*Math.Tan(55*Math.PI/360)/mask.GetHeight();
                    var dir = pose.Forward + right*((x+.5-mask.GetWidth()*.5)*pixel)
                        - pose.Up*((y+.5-mask.GetHeight()*.5)*pixel);
                    var ray=KerrLens.Trace(hole.Spin,eye,local.Transform(dir/dir.Length));
                    bool disc = !ray.Captured && Vector3d.Dot(ray.Direction,donor)>0 &&
                        Vector3d.Cross(ray.Direction,donor).Length < radius;
                    if(ray.Captured) shadow++;
                    if(disc) hit++;
                    var c=mask.GetPixel(x,y);
                    if ((c.R<.5)==ray.Captured && (c.G>.5)==disc) matches++;
                    count++;
                }
                GD.Print($"Kerr reference: {matches}/{count} matched, {hit} companion, {shadow} captured.");
                Require(hit>5 && shadow>10 && matches>0.97*count,"Kerr shadow and companion must match CPU control rays.");
                renderer.CompactRayCheck=false;
                _scene.Seek(0,epoch);
            }
            int captures=renderer.CompactSkyCaptures;
            using var paused=await Capture(hole.Id.Value[11..]+"-paused.png");
            await ToSignal(Tree.CreateTimer(.2),SceneTreeTimer.SignalName.Timeout);
            using var still=await Capture(hole.Id.Value[11..]+"-still.png");
            Require(Changed(paused,still)<.00001 && renderer.CompactSkyCaptures==captures,"Pause must freeze plasma motion without recapturing a static sky every frame.");
        }
        var progress=Find<HSlider>("JourneyProgress"); progress.Value=60;
        await Click(Find<Button>("PlayJourney")); double previous=progress.Value;
        await Until(()=>progress.Value>previous+.2,"Flying continuously around the compact object");
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.Tab);
        Require(Find<Button>("PlayJourney").Disabled && Session[1]==other,"Switching views must pause the bound compact tour.");
        await KeyPress(Key.Tab); await Click(Find<Button>("RestartJourney"));
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.Escape);
        if(!Find<Button>("JourneyChapter_bh-ring").IsVisibleInTree()) await Click(Find<Button>("JourneysTab"));
        await Click(Find<Button>("JourneyChapter_bh-ring"));
        var saved=Session.CaptureScenario(0); ScenarioFile.Save(path,saved);
        using(var workspace=_scene.GetViewport().GetTexture().GetImage()) workspace.SavePng(Path.Combine(output,"compact-workspace.png"));
        await Click(Find<Button>("AddOnsTab")); await Click(Find<Button>("ReloadAddOns"));
        await Until(()=>Find<Label>("WorkspaceStatus").Text.StartsWith(UI.WorkspaceText.Choose("Add-ons reloaded.", "Дополнения перечитаны."),StringComparison.Ordinal),"Reloading at the compact object",45);
        RequireScenario(saved,Session.CaptureScenario(0),"Reload of compact/Jason cameras, clocks, quality, emission and Delta-T");
        Require(_scene.LoadScenario(path),"The compact camera must reopen."); RequireScenario(saved,Session.CaptureScenario(0),"Compact scenario round trip");
        using(var restored=await Capture("compact-restored.png")) { }
        // Create and close a second actual lens to check native sky-face ownership, not only logical flags.
        var second=_scene.Renderer(1);
        Session.OpenJourneyCamera(1,other.Epoch,new BlackHoleExperience(Session.World.BlackHoles.Find(BlackHoleExperience.Featured[0])!,Session.World.StellarOrigin).CameraAt(55),55);
        Session.SetSkyLayers(1,Session[1].Sky with {Stars=true,DeepSky=true,CompactEmission=CompactEmissionMode.Illustrative,CompactQuality=CompactRenderQuality.Fast});
        _scene.Seek(1,other.Epoch);
        for(int i=0;i<6;i++) await ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
        var faces=second.GetChildren().OfType<SubViewport>().ToArray();
        Require(second.CompactLensVisible && faces.Length==6,"The second observer must own exactly six bounded sky faces.");
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus(); await KeyPress(Key.U,ctrl:true);
        for(int i=0;i<6;i++) await ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
        Require(Session.ViewCount==1 && !second.CompactLensVisible && faces.All(face=>!GodotObject.IsInstanceValid(face)),"Closing the observer must retire its lens and all native face viewports.");
        var earth=Session.World.Ephemeris.Sample(epoch).Earth.PositionKilometers;
        Session.OpenJourneyCamera(0,epoch,new(earth,40_000,0,.2,SolarSystemSample.EarthId,false),55); _scene.Seek(0,epoch);
        Require(renderer.GetViewport().Scaling3DScale==1 && !renderer.CompactLensVisible,"Ordinary planetary navigation must restore full 3D resolution despite saved compact preferences.");
        GD.Print("UI: three compact objects, all safe camera chapters, physical/illustrative plasma, frozen jets/corona, real lens/depth geometry, per-view resolution, transport, bounded sky captures and reload/scene cameras/epochs/Delta-T passed.");

        async Task LensGeometry()
        {
            var camera=renderer.NavigationCameraNode; float distance=camera.Position.Length();
            using var pattern=Image.CreateEmpty(64,64,false,Image.Format.Rgb8);
            for(int y=0;y<64;y++) for(int x=0;x<64;x++) pattern.SetPixel(x,y,(x/8+y/8)%2==0?new(.2f,.9f,.6f):new(.03f,.05f,.12f));
            using var texture=ImageTexture.CreateFromImage(pattern);
            using var geometry=new QuadMesh{Size=new(distance*4,distance*4)};
            using var material=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoTexture=texture,CullMode=BaseMaterial3D.CullModeEnum.Disabled};
            var screen=new MeshInstance3D{Mesh=geometry,MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off}; renderer.AddChild(screen);
            try
            {
                screen.Transform=new(camera.Basis,camera.Position-camera.Basis.Z*distance*3);
                using var lensed=await Capture("calibration-lensed.png");
                renderer.CompactLensAllowed=false; _scene.Seek(0,epoch);
                using var straight=await Capture("calibration-straight.png");
                var middle=lensed.GetSize()/2; double bent=0; int count=0;
                double u=1/12d,angle=Math.Asin(SchwarzschildLens.CriticalImpactParameter*u*Math.Sqrt(1-u));
                double radius=Math.Tan(angle)/Math.Tan(55*Math.PI/360)*lensed.GetHeight()/2;
                for(int y=0;y<lensed.GetHeight();y+=2) for(int x=0;x<lensed.GetWidth();x+=2)
                {double r=Math.Sqrt((x-middle.X)*(x-middle.X)+(y-middle.Y)*(y-middle.Y)); if(r>radius*1.3 && r<radius*2.2){bent+=Math.Abs(lensed.GetPixel(x,y).Luminance-straight.GetPixel(x,y).Luminance);count++;}}
                Require(count>0 && bent/count>.01 && lensed.GetPixel(middle.X,middle.Y).Luminance<.03,
                    "The actual lens must distort background geometry outside its shadow and retain a dark horizon image.");
                GD.Print($"Compact lens GPU: geometry distortion outside shadow {bent/count:F5}, predicted shadow radius {radius:F1} px.");
            }
            finally {renderer.CompactLensAllowed=true; renderer.RemoveChild(screen); screen.Free(); _scene.Seek(0,epoch);}
        }
        async Task<Image> Capture(string filename)
        {
            for(int i=0;i<8;i++) await ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var image=renderer.GetViewport().GetTexture().GetImage();
            Require(image.SavePng(Path.Combine(output,filename))==Error.Ok,"The compact-object capture must save."); return image;
        }
        // The bright binary limb used to be dotted with isolated dark pixels.
        // Look for either polarity, but exclude a real edge with similar neighbours.
        static void CheckBinaryLimb(Image image, string label)
        {
            int width = image.GetWidth(), height = image.GetHeight();
            var data = image.GetData();
            int channels = image.GetFormat() switch
            {
                Image.Format.Rgb8 => 3,
                Image.Format.Rgba8 => 4,
                _ => throw new InvalidOperationException("Expected an 8-bit colour capture.")
            };
            int Sum(int i) => data[i] + data[i + 1] + data[i + 2];
            int stride = width * channels, isolated = 0;
            for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                int i = y * stride + x * channels;
                int center = Sum(i), left = Sum(i - channels), right = Sum(i + channels);
                int up = Sum(i - stride), down = Sum(i + stride);
                if (center - Math.Max(Math.Max(left, right), Math.Max(up, down)) > 3 * 64 ||
                    Math.Min(Math.Min(left, right), Math.Min(up, down)) - center > 3 * 64)
                    isolated++;
            }
            GD.Print($"Binary limb {label}: {isolated} isolated contrast spikes.");
            Require(isolated == 0, "The companion image must not produce isolated high-contrast pixels.");
        }

        static double Changed(Image a,Image b)
        {
            double sum=0;int count=0;
            for(int y=0;y<a.GetHeight();y+=3) for(int x=0;x<a.GetWidth();x+=3){sum+=Math.Abs(a.GetPixel(x,y).Luminance-b.GetPixel(x,y).Luminance);count++;}
            return sum/count;
        }
    }
}
