using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class MoonRushConstruction
{
    const string PerformanceKey="moon-rush.performance";
    const float SimulationStep=.4f;
    static readonly (string label,int fps,float scale,float shadows,int cascades,int lamps)[] PerformanceProfiles=
    {
        ("Энергосбережение",30,.8f,65f,1,6),
        ("Сбалансированный",45,.9f,150f,2,12),
        ("Высокое качество",60,1f,380f,4,18)
    };

    int performanceMode;
    bool performancePaused,performanceFocused=true;
    RenderPipelineAsset previousPipeline;
    UniversalRenderPipelineAsset runtimePipeline;
    RectTransform performancePanel;
    readonly TextMeshProUGUI[] performanceLabels=new TextMeshProUGUI[3];
    float pendingSimulation;

    void InitializePerformance()
    {
        performanceMode=Mathf.Clamp(PlayerPrefs.GetInt(PerformanceKey,0),0,PerformanceProfiles.Length-1);
        previousPipeline=QualitySettings.renderPipeline;
        if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
        {
            runtimePipeline=Instantiate(pipeline);
            QualitySettings.renderPipeline=runtimePipeline;
        }
        Application.runInBackground=true;
        performanceFocused=Application.isFocused;
        ApplyPerformance();
    }

    void CreatePerformanceControls(Transform canvas)
    {
        var anchor=Vector2.zero;
        var panelButton=Rect("Performance settings",canvas,anchor,anchor,new Vector2(24f,24f),new Vector2(176f,38f));
        HudButton(panelButton,()=>performancePanel.gameObject.SetActive(!performancePanel.gameObject.activeSelf));
        Centered(panelButton,"Производительность",14,Light);
        performancePanel=Rect("Performance profiles",canvas,anchor,anchor,new Vector2(24f,68f),new Vector2(258f,146f));
        Round(Fill(performancePanel,HudSurface));
        for(int i=0;i<PerformanceProfiles.Length;i++)
        {
            int mode=i;
            var button=Rect("Performance profile",performancePanel,TopLeft,TopLeft,
                new Vector2(10f,-10f-i*44f),new Vector2(238f,38f));
            HudButton(button,()=>
            {
                performanceMode=mode;
                PlayerPrefs.SetInt(PerformanceKey,mode);
                PlayerPrefs.Save();
                ApplyPerformance();
            });
            var profile=PerformanceProfiles[i];
            performanceLabels[i]=Centered(button,$"{profile.label} · {profile.fps} FPS",14,Light);
        }
        ApplyPerformance();
        performancePanel.gameObject.SetActive(false);
    }

    void ApplyPerformance()
    {
        var profile=PerformanceProfiles[performanceMode];
        if(runtimePipeline!=null)
        {
            runtimePipeline.renderScale=profile.scale;
            runtimePipeline.shadowDistance=profile.shadows;
            runtimePipeline.shadowCascadeCount=profile.cascades;
            runtimePipeline.useSRPBatcher=true;
        }
        for(int i=0;i<performanceLabels.Length;i++)
            if(performanceLabels[i]!=null) performanceLabels[i].color=i==performanceMode?UiMint:Light;
        nextLightUpdate=0f;
        ApplyFrameLimit();
    }

    void ApplyFrameLimit()
    {
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=performancePaused || !performanceFocused?5:PerformanceProfiles[performanceMode].fps;
    }

    void OnApplicationFocus(bool focused)
    {
        performanceFocused=focused;
        ApplyFrameLimit();
    }

    void TickFixedSimulation()
    {
        pendingSimulation+=Time.deltaTime;
        // Leave excess work queued after a slow frame. Simulation time is never dropped here.
        for(int step=0;step<4 && pendingSimulation>=SimulationStep;step++)
        {
            pendingSimulation-=SimulationStep;
            UpdateIndustry(SimulationStep);
        }
    }

    void DisposePerformance()
    {
        if(runtimePipeline==null) return;
        if(QualitySettings.renderPipeline==runtimePipeline) QualitySettings.renderPipeline=previousPipeline;
        Destroy(runtimePipeline);
    }
}
