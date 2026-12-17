// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Core.Time;
using SpaceTangent.Core.Observing;
using SpaceTangent.Contracts;
using SpaceTangent.Godot.Simulation;

namespace SpaceTangent.Godot.Tests;

public partial class WorkspaceInputSmoke
{
    private async Task ExerciseUiFailures(string directory, string settings, string bookmarks)
    {
        var before = Session.CaptureScenario(0);
        var status = Find<Label>("WorkspaceStatus");
        await Click(Find<Button>("BookmarksTab"));
        await Click(Find<Button>("StoreBookmark"));
        Require(status.Text.StartsWith(UI.WorkspaceText.Choose("Could not save bookmark.", "Не удалось сохранить закладку."), StringComparison.Ordinal), "An empty bookmark name must show its refusal.");
        await FillField("BookmarkName", "Recovery witness"); await Click(Find<Button>("StoreBookmark"));
        Require(new ObserverBookmarkFile(bookmarks).Load().Count == 1, "A valid bookmark must still save after refusal.");
        var delete = Find<Button>("RestoreBookmark").GetParent().GetChildren().OfType<Button>().Single(button => button.Text == UI.WorkspaceText.Choose("Delete", "Удалить"));
        await Click(delete);
        Require(new ObserverBookmarkFile(bookmarks).Load().Count == 0 && delete.Disabled, "Deleting the last bookmark must disable its controls.");
        await Click(Find<Button>("StoreBookmark"));
        File.Delete(bookmarks); Directory.CreateDirectory(bookmarks);
        await Click(Find<Button>("StoreBookmark"));
        Require(status.Text.StartsWith(UI.WorkspaceText.Choose("Could not save bookmark.", "Не удалось сохранить закладку."), StringComparison.Ordinal), "An unwritable bookmark destination must report failure.");
        await Click(delete);
        Require(status.Text.StartsWith(UI.WorkspaceText.Choose("Could not delete bookmark.", "Не удалось удалить закладку."), StringComparison.Ordinal), "A failed delete must keep the in-memory bookmark.");
        Directory.Delete(bookmarks); await Click(delete);
        Require(delete.Disabled && status.Text == UI.WorkspaceText.Choose("Bookmark deleted.", "Закладка удалена."), "Delete must recover when the destination becomes writable.");

        string invalid = Path.Combine(directory, "invalid.stscene"); File.WriteAllText(invalid, "{broken");
        Require(!_scene.LoadScenario(invalid) && status.Text.StartsWith(UI.WorkspaceText.Choose("Could not open scenario.", "Не удалось открыть сцену."), StringComparison.Ordinal),
            "A malformed scenario must show its error.");
        Require(!_scene.SaveScenario(directory) && status.Text.StartsWith(UI.WorkspaceText.Choose("Could not save scenario.", "Не удалось сохранить сцену."), StringComparison.Ordinal),
            "A directory cannot be overwritten by a scenario.");
        Require(_scene.RunScript(invalid) is null && status.Text.StartsWith(UI.WorkspaceText.Choose("Could not open script.", "Не удалось открыть скрипт."), StringComparison.Ordinal),
            "Invalid Lua must not leave a running foreground script.");
        Require(!_scene.StartReplay(invalid) && !_scene.Replaying, "Invalid replay must close its partially opened file.");
        Require(await _scene.StopRecording() is null, "Stopping an inactive recording is a no-op.");
        foreach (string path in new[] { "", "bad\0capture.png" })
            Require(!_scene.QueueScreenshot(path) && status.Text.StartsWith(UI.WorkspaceText.Choose("Could not prepare screenshot.", "Не удалось подготовить снимок."), StringComparison.Ordinal),
                "A malformed screenshot path must report its refusal before capture.");
        const string captureVariable = "SPACETANGENT_CAPTURE_OUTPUT";
        string? previousCaptureDirectory = System.Environment.GetEnvironmentVariable(captureVariable);
        try
        {
            string blockedCaptureDirectory = Path.Combine(directory, "blocked-capture-directory");
            File.WriteAllText(blockedCaptureDirectory, "This file cannot be used as a directory.");
            System.Environment.SetEnvironmentVariable(captureVariable, blockedCaptureDirectory);
            Require(!_scene.QueueScreenshot() && status.Text.StartsWith(UI.WorkspaceText.Choose("Could not prepare screenshot.", "Не удалось подготовить снимок."), StringComparison.Ordinal),
                "An unusable configured capture directory must report its refusal.");
        }
        finally { System.Environment.SetEnvironmentVariable(captureVariable, previousCaptureDirectory); }
        string recoveredCapture = Path.Combine(directory, "capture-recovery.png");
        Require(_scene.QueueScreenshot(recoveredCapture), "A valid screenshot must queue after malformed paths.");
        Require(!_scene.QueueScreenshot("bad\0replacement.png"), "An invalid replacement must preserve the queued capture.");
        await Until(() => File.Exists(recoveredCapture), "Saving a screenshot after malformed paths");
        using (var image = Image.LoadFromFile(recoveredCapture))
            Require(image is not null && image.GetWidth() > 0 && image.GetHeight() > 0,
                "Recovery must save a decodable rendered PNG.");
        RequireScenario(before, Session.CaptureScenario(0), "Failed input and filesystem operations");
        await ExerciseFileDialogActions(directory);
        await ExerciseTourAndPluginRecovery(directory);
        await ExerciseTimeAndOfflineControls(directory);
        await ExerciseOptionalResourceRecovery(directory);

        if (File.Exists(settings)) File.Delete(settings);
        Directory.CreateDirectory(settings);
        _scene.SetDeltaT(DeltaTModel.MorrisonStephenson2004);
        Require(Session.DeltaT == DeltaTModel.MorrisonStephenson2004 && status.Text.StartsWith(UI.WorkspaceText.Choose("Could not save ΔT.", "Не удалось сохранить ΔT."), StringComparison.Ordinal),
            "An unwritable preference file must report failure while retaining the selected in-memory Delta T.");
        Directory.Delete(settings);
        _scene.SetDeltaT(DeltaTModel.EspenakMeeus2006);
        Require(File.Exists(settings), "Saving Delta T must recover after removing the blocked destination.");

        string? startup = System.Environment.GetEnvironmentVariable("SPACETANGENT_STARTUP_WORKSPACE");
        try
        {
            System.Environment.SetEnvironmentVariable("SPACETANGENT_STARTUP_WORKSPACE", directory);
            Require(!_scene.SaveStartupWorkspace(), "Saving the startup scene to a directory must fail.");
            Find<MenuButton>("ScenarioMenu").GetPopup().EmitSignal(PopupMenu.SignalName.IdPressed, 4L);
            Require(status.Text.StartsWith(UI.WorkspaceText.Choose("Could not clear startup views.",
                "Не удалось удалить сохранённые для запуска виды."), StringComparison.Ordinal),
                "A blocked startup path must report a clear failure.");
        }
        finally { System.Environment.SetEnvironmentVariable("SPACETANGENT_STARTUP_WORKSPACE", startup); }
        GD.Print("UI failure recovery: bookmarks, malformed scenes/scripts/replay, capture paths, Delta T and startup persistence.");
    }

    private async Task ExerciseTourAndPluginRecovery(string directory)
    {
        var status=Find<Label>("WorkspaceStatus");
        var source=Find<FileDialog>("ConvertTourSource"); var target=Find<FileDialog>("ConvertedTourTarget");
        string input=Path.Combine(directory,"tour.cel"); string output=Path.Combine(directory,"tour.lua");
        File.WriteAllText(input,"{ print { text \"Local tour\" } }");
        source.EmitSignal(FileDialog.SignalName.FileSelected,input); Require(target.Visible,"Conversion must open its destination dialog."); target.Hide();
        target.EmitSignal(FileDialog.SignalName.FileSelected,output);
        Require(File.Exists(output)&&status.Text==UI.WorkspaceText.Choose("Tour saved as Lua.", "Тур сохранён как сценарий Lua."),"The converted Lua file must be written.");
        source.EmitSignal(FileDialog.SignalName.FileSelected,input); target.Hide();
        target.EmitSignal(FileDialog.SignalName.FileSelected,directory);
        Require(status.Text.StartsWith(UI.WorkspaceText.Choose("Could not save tour.", "Не удалось сохранить тур."),StringComparison.Ordinal),"A failed conversion write must show its diagnostic.");
        File.WriteAllText(input,"{ preloadtex {} }");
        source.EmitSignal(FileDialog.SignalName.FileSelected,input); target.Hide(); target.EmitSignal(FileDialog.SignalName.FileSelected,output);
        Require(status.Text.Contains(UI.WorkspaceText.Choose("conversion notes", "Примечаний о преобразовании"),StringComparison.Ordinal),"Unapplied options must be reported beside the saved tour.");
        source.EmitSignal(FileDialog.SignalName.FileSelected,input); target.Hide(); target.EmitSignal(FileDialog.SignalName.Canceled);
        byte[] saved=File.ReadAllBytes(output); target.EmitSignal(FileDialog.SignalName.FileSelected,output);
        Require(saved.SequenceEqual(File.ReadAllBytes(output)),"Cancelled conversion must discard the pending writer.");
        File.WriteAllText(input,"{broken"); source.EmitSignal(FileDialog.SignalName.FileSelected,input);
        Require(status.Text.StartsWith(UI.WorkspaceText.Choose("Could not convert tour.", "Не удалось преобразовать тур."),StringComparison.Ordinal),"Malformed tours must not open a destination.");

        var paths=new List<string>();
        for(int index=0;index<9;index++)
        {
            string root=Path.Combine(directory,"plugin-"+index); Directory.CreateDirectory(root);
            string manifest=Path.Combine(root,"plugin.json"); paths.Add(manifest);
            File.WriteAllText(manifest,$$"""{"format":1,"api":1,"id":"witness-{{index}}","name":"Witness {{index}}","version":"1","main":"main.lua"}""");
            File.WriteAllText(Path.Combine(root,"main.lua"),"return 1");
            if(index<8) Require(_scene.OpenPlugin(manifest)is not null,"A valid plugin below the eight-plugin bound must load.");
        }
        Require(_scene.OpenPlugin(paths[8])is null&&status.Text.Contains(UI.WorkspaceText.Choose("eight plugins", "восьми плагинов"),StringComparison.Ordinal),"The ninth concurrent plugin must be refused visibly.");
        var popup=Find<MenuButton>("ScriptMenu").GetPopup();
        int first=Enumerable.Range(0,popup.ItemCount).Single(index=>popup.GetItemText(index)==UI.WorkspaceText.Choose("Disable Witness 0", "Отключить Witness 0"));
        popup.EmitSignal(PopupMenu.SignalName.IdPressed,(long)popup.GetItemId(first));
        Require(_scene.OpenPlugin(paths[0])is null&&status.Text.StartsWith(UI.WorkspaceText.Choose("Plugin disabled", "Плагин отключён"),StringComparison.Ordinal),"A disabled plugin must remain disabled on an ordinary reopen.");
        Require(_scene.OpenPlugin(paths[0],reenable:true)is not null,"Explicit reenabling must persist and restart the plugin.");
        await ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
        for(int index=0;index<8;index++)
        {
            int item=Enumerable.Range(0,popup.ItemCount).Single(row=>popup.GetItemText(row)==UI.WorkspaceText.Choose("Disable Witness ", "Отключить Witness ")+index);
            popup.EmitSignal(PopupMenu.SignalName.IdPressed,(long)popup.GetItemId(item));
        }
        Require(_scene.OpenPlugin(paths[0],reenable:true)is not null,"Start one fresh plugin before importing its disabled preference.");
        string imported=Path.Combine(directory,"imported-observer-settings.json");
        string? savedSites=System.Environment.GetEnvironmentVariable("SPACETANGENT_SAVED_EARTH_PLACES");
        if(Session.ViewCount==1) _scene.ToggleSplit();
        var other=Session[1];
        try
        {
            System.Environment.SetEnvironmentVariable("SPACETANGENT_SAVED_EARTH_PLACES",Path.Combine(directory,"imported-sites.tsv"));
            File.WriteAllText(imported,"""{"DisabledPlugins":"witness-0","DeltaT":"MorrisonStephenson2004"}""");
            await _scene.ImportStartupSettings(imported);
            Require(new LocalAddonSettingsFile().Load().DisabledPlugins.Contains("witness-0")&&_scene.OpenPlugin(paths[0])is null,
                "Imported plugin preferences must disable an already running plugin and remain persistent.");
            Require(Session.DeltaT==DeltaTModel.MorrisonStephenson2004&&Session[1]==other,
                "Importing observer settings must preserve the other camera.");
        }
        finally {System.Environment.SetEnvironmentVariable("SPACETANGENT_SAVED_EARTH_PLACES",savedSites);}
        try
        {
            System.Environment.SetEnvironmentVariable("SPACETANGENT_SAVED_EARTH_PLACES",Path.Combine(directory,"imported-sites.tsv"));
            File.WriteAllText(imported,"""{"DeltaT":"MorrisonStephenson2004","SavedSites":"Imported Observatory\t51.5\t-0.125\t30\t0\tEurope/London\n"}""");
            await _scene.ImportStartupSettings(imported);
            Require(Session[1]==other&&Session.World.EarthPlaces.Places.Any(place=>place.Name=="Imported Observatory"),
                "Merging saved sites must republish their catalogue and preserve the independent camera.");
        }
        finally {System.Environment.SetEnvironmentVariable("SPACETANGENT_SAVED_EARTH_PLACES",savedSites);}
        GD.Print("UI: tour conversion save/failure/cancel and eight-plugin capacity with persistent disable and reenable.");
    }

    private async Task ExerciseTimeAndOfflineControls(string directory)
    {
        string saved=Path.Combine(directory,"before-time-errors.stscene"); ScenarioFile.Save(saved,Session.CaptureScenario(0));
        var status=Find<Label>("WorkspaceStatus");
        try
        {
            await Click(Find<Button>("TimeTab"));
            var date=Find<LineEdit>("UtcDate"); var clock=Find<LineEdit>("UtcTime");
            var before=Session[0];
            foreach(var pair in new[]{("bad","12:00:00"),("2024-01-01","25:00:00")})
            {
                await FillField("UtcDate",pair.Item1); await FillField("UtcTime",pair.Item2); await KeyPress(Key.Enter);
                Require(Session[0]==before&&status.Text.StartsWith(UI.WorkspaceText.Choose("Enter a date", "Введите дату"),StringComparison.Ordinal),"Malformed calendar input changed the clock.");
            }
            await FillField("UtcDate","1950-01-01"); await FillField("UtcTime","12:00:00"); await KeyPress(Key.Enter);
            Require(HistoricalDate.TryParse("1950-01-01",out var historical,out _),"The historical date fixture is invalid.");
            var expected=EarthCivilTime.FromModeledUt1(historical,12*3600*JulianInstant.NanosecondsPerSecond,Session.DeltaT);
            Require(Session[0].Epoch==expected,"Pre-UTC input must use the selected modeled UT1 conversion.");
            before=Session[0];
            await FillField("UtcTime","12:00:60"); await KeyPress(Key.Enter);
            Require(Session[0]==before&&status.Text.Contains(UI.WorkspaceText.Choose("outside", "за пределами"),StringComparison.Ordinal),"A leap second cannot be interpreted in modeled UT1.");
            var epoch=Find<LineEdit>("TimePanelEpoch"); epoch.Text="not-a-date"; epoch.EmitSignal(LineEdit.SignalName.TextSubmitted,epoch.Text);
            Require(Session[0]==before&&status.Text.StartsWith(UI.WorkspaceText.Choose("Could not set the epoch.", "Не удалось задать эпоху."),StringComparison.Ordinal),"Invalid TDB input must preserve the existing epoch.");
            var now=date.GetParent().GetParent().FindChildren("*","Button",recursive:true,owned:false).OfType<Button>().Single(button=>button.Text==UI.WorkspaceText.Choose("Now", "Сейчас"));
            var low=DateTime.UtcNow.AddSeconds(-3); await Click(now); var high=DateTime.UtcNow.AddSeconds(3);
            var utc=TimeConversion.ToUtc(Session[0].Epoch);
            Require(utc.Date.ToDateTime(new TimeOnly(utc.Hour,utc.Minute,(int)utc.Second))>=low&&
                utc.Date.ToDateTime(new TimeOnly(utc.Hour,utc.Minute,(int)utc.Second))<=high,"Now must set the active observer to the current UTC.");
            await Click(Find<SubViewportContainer>("ViewCanvas0"));
            bool places=Session[0].Sky.SurfacePlaces;
            await KeyPress(Key.L,ctrl:true); Require(Session[0].Sky.SurfacePlaces!=places,"Ctrl+L must toggle surface labels.");
            await KeyPress(Key.L,ctrl:true); Require(Session[0].Sky.SurfacePlaces==places,"A second Ctrl+L must restore the layer.");

            var offline=Find<CheckButton>("HipsOffline");
            // The automation forces network access off. Verify the preference handler cannot defeat that process policy.
            offline.EmitSignal(BaseButton.SignalName.Toggled,false);
            Require(_scene.SurveysOffline&&!new LocalAddonSettingsFile().Load().HipsOffline,"The offline preference and forced process policy must remain distinct.");
            string settings=System.Environment.GetEnvironmentVariable("SPACETANGENT_ADDONS_SETTINGS_PATH")!;
            File.Delete(settings); Directory.CreateDirectory(settings);
            offline.EmitSignal(BaseButton.SignalName.Toggled,true);
            Require(_scene.SurveysOffline&&Directory.Exists(settings),"A failed preference write must preserve forced offline mode.");
            Directory.Delete(settings); offline.EmitSignal(BaseButton.SignalName.Toggled,true);
            Require(new LocalAddonSettingsFile().Load().HipsOffline,"Offline persistence must recover after the destination is unblocked.");
        }
        finally {Require(_scene.LoadScenario(saved),"Could not restore the observers after clock controls.");}
        GD.Print("UI: rejected malformed dates, modeled 1950 UT1, Now, TDB refusal, surface-label shortcut and forced-offline preference recovery.");
    }
}
