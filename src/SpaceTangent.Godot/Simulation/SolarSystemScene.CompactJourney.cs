// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using SpaceTangent.Application;
using SpaceTangent.Godot.UI;

namespace SpaceTangent.Godot.Simulation;

public partial class SolarSystemScene
{
    private BlackHoleExperience? _compactJourney;
    private VBoxContainer _compactJourneyOptions = null!;
    private OptionButton _compactObject = null!, _compactEmission = null!, _compactQuality = null!;
    private CheckButton _compactCorona = null!, _compactJets = null!;

    private void BuildCompactJourneyControls(VBoxContainer page)
    {
        _compactJourneyOptions=new(){Visible=false}; page.AddChild(_compactJourneyOptions);
        _compactObject=new(){Name="CompactJourneyObject"};
        foreach(string name in new[]{WorkspaceText.Choose("Sagittarius A*","Стрелец A*"),"M87*",WorkspaceText.Choose("Cygnus X-1","Лебедь X-1")}) _compactObject.AddItem(name);
        _compactObject.ItemSelected+=_=>InvalidateJourney(); _compactJourneyOptions.AddChild(_compactObject);
        _compactEmission=new(){Name="CompactJourneyEmission"};
        _compactEmission.AddItem(WorkspaceText.Choose("Physical thermal model","Физическая тепловая модель"));
        _compactEmission.AddItem(WorkspaceText.Choose("Illustrative visible plasma","Иллюстративная видимая плазма"));
        _compactEmission.Select(1); _compactJourneyOptions.AddChild(_compactEmission);
        _compactEmission.ItemSelected+=index=>
        {
            if(!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active,Session[_active].Sky with {CompactEmission=(CompactEmissionMode)index,CinematicBlackHoles=index==1}); Refresh();
        };
        _compactQuality=new(){Name="CompactJourneyQuality"};
        foreach(string quality in new[]{WorkspaceText.Choose("Fast · 50% 3D resolution","Быстро · 50% разрешения 3D"),
            WorkspaceText.Choose("Balanced · 75% 3D resolution","Баланс · 75% разрешения 3D"),WorkspaceText.Choose("Detailed · full 3D resolution","Подробно · полное разрешение 3D")}) _compactQuality.AddItem(quality);
        _compactQuality.Select(1); _compactJourneyOptions.AddChild(_compactQuality);
        _compactQuality.ItemSelected+=index=>
        {
            if(!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active,Session[_active].Sky with {CompactQuality=(CompactRenderQuality)index}); Refresh();
        };
        _compactCorona=new(){Name="CompactJourneyCorona",Text=WorkspaceText.Choose("Illustrative corona","Иллюстративная корона"),ButtonPressed=true};
        _compactJets=new(){Name="CompactJourneyJets",Text=WorkspaceText.Choose("Illustrative jets","Иллюстративные джеты"),ButtonPressed=true};
        _compactJourneyOptions.AddChild(_compactCorona); _compactJourneyOptions.AddChild(_compactJets);
        _compactCorona.Toggled+=enabled=>
        {
            if(!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active,Session[_active].Sky with {HideCompactCorona=!enabled}); Refresh();
        };
        _compactJets.Toggled+=enabled=>
        {
            if(!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active,Session[_active].Sky with {HideCompactJets=!enabled}); Refresh();
        };
    }

    private void UpdateCompactJourneyControls()
    {
        if(_compactJourneyOptions is null || Session is null) return;
        _compactJourneyOptions.Visible=_journeyChoice.Selected==6;
        var sky=Session[_active].Sky;
        var emission=sky.CompactEmission??CompactEmissionMode.Illustrative;
        _compactEmission.Select((int)emission);
        _compactQuality.Select((int)(sky.CompactQuality??CompactRenderQuality.Balanced));
        _compactCorona.SetPressedNoSignal(!sky.HideCompactCorona); _compactJets.SetPressedNoSignal(!sky.HideCompactJets);
        _compactCorona.Disabled=_compactJets.Disabled=emission==CompactEmissionMode.Physical;
    }
}
