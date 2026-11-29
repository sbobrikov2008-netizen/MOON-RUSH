using UnityEngine;

internal sealed partial class LunarColonyOperations
{
    ParticleSystem landingDust;
    Material dustMaterial;
    float nextDust;

    void TickTouchdownDust(Vector3 deck,bool descending,float height)
    {
        if(!descending || height>4.6f || Time.time<nextDust) return;
        nextDust=Time.time+.075f;
        if(!EnsureDust()) return;
        for(int i=0;i<3;i++)
        {
            float bearing=Time.time*8.5f+i*2.0944f;
            Vector3 radial=new Vector3(Mathf.Cos(bearing),0,Mathf.Sin(bearing));
            float spread=2.5f+i*.75f;
            var emission=new ParticleSystem.EmitParams
            {
                position=deck+radial*2.2f+Vector3.up*(.11f+.09f*i),
                velocity=radial*spread+Vector3.up*.08f,
                startLifetime=1.10f+i*.13f,
                startSize=1.8f+i*.46f,
                startColor=new Color(.31f,.32f,.34f,.33f)
            };
            landingDust.Emit(emission,1);
        }
    }
    bool EnsureDust()
    {
        if(landingDust==null)
        {
            var shader=Resources.Load<Shader>("Sideport/LandingDust");
            if(shader==null || !shader.isSupported) return false;
            var emitter=new GameObject("Pooled lunar touchdown dust");
            emitter.transform.SetParent(transform,false);
            landingDust=emitter.AddComponent<ParticleSystem>();
            landingDust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var properties=landingDust.main;
            properties.playOnAwake=false;
            properties.loop=true;
            properties.simulationSpace=ParticleSystemSimulationSpace.World;
            properties.maxParticles=88;
            properties.startSpeed=new ParticleSystem.MinMaxCurve(0f);
            var emission=landingDust.emission;
            emission.enabled=false;
            var color=landingDust.colorOverLifetime;
            color.enabled=true;
            var alpha=new Gradient();
            alpha.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.05f,0),new GradientAlphaKey(.7f,.19f),new GradientAlphaKey(0,1)});
            color.color=new ParticleSystem.MinMaxGradient(alpha);
            dustMaterial=new Material(shader);
            var renderer=emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=dustMaterial;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            landingDust.Play();
        }
        return true;
    }

    void EmitImpactDust(Vector3 center)
    {
        if(!EnsureDust()) return;
        for(int i=0;i<60;i++)
        {
            float a=i*2.399963f, size=1.8f+(i%9)*.38f;
            var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            landingDust.Emit(new ParticleSystem.EmitParams
            {
                position=center+radial*(.6f+i%4*.35f)+Vector3.up*.23f,
                velocity=radial*(3.5f+i%12*.63f),
                startLifetime=1.15f+i%7*.20f, startSize=size,
                startColor=new Color(.49f,.46f,.41f,.44f)
            },1);
        }
    }
}
