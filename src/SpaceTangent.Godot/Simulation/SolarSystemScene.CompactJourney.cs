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
        foreach(string name in new[]{WorkspaceText.T("CompactJourney.SagittariusA"),"M87*",WorkspaceText.T("CompactJourney.CygnusX1")}) _compactObject.AddItem(name);
        _compactObject.ItemSelected+=_=>InvalidateJourney(); _compactJourneyOptions.AddChild(_compactObject);
        _compactEmission=new(){Name="CompactJourneyEmission"};
        _compactEmission.AddItem(WorkspaceText.T("CompactJourney.PhysicalThermalModel"));
        _compactEmission.AddItem(WorkspaceText.T("CompactJourney.IllustrativeVisiblePlasma"));
        _compactEmission.Select(1); _compactJourneyOptions.AddChild(_compactEmission);
        _compactEmission.ItemSelected+=index=>
        {
            if(!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active,Session[_active].Sky with {CompactEmission=(CompactEmissionMode)index,CinematicBlackHoles=index==1}); Refresh();
        };
        _compactQuality=new(){Name="CompactJourneyQuality"};
        foreach(string quality in new[]{WorkspaceText.T("CompactJourney.Fast503dResolution"),
            WorkspaceText.T("CompactJourney.Balanced753dResolution"),WorkspaceText.T("CompactJourney.DetailedFull3dResolution")}) _compactQuality.AddItem(quality);
        _compactQuality.Select(1); _compactJourneyOptions.AddChild(_compactQuality);
        _compactQuality.ItemSelected+=index=>
        {
            if(!CanStartSceneWork) return;
            Session!.SetSkyLayers(_active,Session[_active].Sky with {CompactQuality=(CompactRenderQuality)index}); Refresh();
        };
        _compactCorona=new(){Name="CompactJourneyCorona",Text=WorkspaceText.T("CompactJourney.IllustrativeCorona"),ButtonPressed=true};
        _compactJets=new(){Name="CompactJourneyJets",Text=WorkspaceText.T("CompactJourney.IllustrativeJets"),ButtonPressed=true};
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
