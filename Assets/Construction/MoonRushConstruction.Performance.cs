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

    void CreatePerformanceControls(RectTransform dayBadge)
    {
        const float gap=8f, size=38f;
        var panelButton=Rect("Производительность",dayBadge,Vector2.one,TopLeft,
            new Vector2(gap,0f),new Vector2(size,size));
        HudButton(panelButton,()=>performancePanel.gameObject.SetActive(!performancePanel.gameObject.activeSelf));
        var icon=Rect("Спидометр",panelButton,Middle,Middle,Vector2.zero,new Vector2(26f,26f));
        var center=new Vector2(13f,10f);
        const int arcSegments=16;
        Vector2 previous=DialPoint(0f);
        for(int i=1;i<=arcSegments;i++)
        {
            Vector2 point=DialPoint((float)i/arcSegments);
            TravelLine(icon,previous,point,1.4f,UiMint);
            previous=point;
        }
        foreach(float mark in new[]{.12f,.50f,.88f})
            TravelLine(icon,Vector2.Lerp(center,DialPoint(mark),.72f),DialPoint(mark),1.25f,UiMint);
        TravelLine(icon,center,Vector2.Lerp(center,DialPoint(.74f),.77f),1.6f,UiMint);
        TravelLine(icon,new Vector2(6f,5f),new Vector2(20f,5f),1.3f,UiMint);

        Vector2 DialPoint(float t)
        {
            float angle=(200f-220f*t)*Mathf.Deg2Rad;
            return center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*10f;
        }

        performancePanel=Rect("Performance profiles",panelButton,new Vector2(0f,0f),TopLeft,
            new Vector2(0f,-gap),new Vector2(258f,146f));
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
