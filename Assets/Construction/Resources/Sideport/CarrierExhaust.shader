Shader "MOON RUSH/Carrier Exhaust"
{
    Properties
    {
        _Drive ("Throttle", Float) = 0
        _Seed ("Phase", Float) = 0
        _Vacuum ("Vacuum", Float) = 0
        _ClipRect ("UI clip", Vector) = (-32767,-32767,32767,32767)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            float _Drive,_Seed,_Vacuum;
            float4 _ClipRect;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 local:TEXCOORD1; fixed4 color:COLOR; };
            V Vertex(appdata_full v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.local=v.vertex.xy;
                o.color=v.color;
                return o;
            }
            fixed4 Fragment(V v):SV_Target
            {
                float axial=1-v.uv.y;
                float t=_Time.y;
                float turbulence=sin(axial*43-t*48+_Seed)*.052+sin(axial*83-t*63+_Seed)*.023;
                float width=lerp(.62+.16*sin(axial*3.14),.29+axial*.62,_Vacuum);
                width*=1-.75*smoothstep(.57,1,axial);
                float cross=abs((v.uv.x*2-1)+turbulence*axial)/max(.035,width);
                float edge=1-smoothstep(.49,1.06,cross);
                float taper=(1-smoothstep(.35,1,axial))*lerp(.64,1,smoothstep(0,.045,axial));
                float shock=.7+.3*sin(axial*72-t*28+_Seed);
                float core=(1-smoothstep(.10,.57,cross))*(1-axial*.7);
                float3 rim=lerp(float3(.98,.22,.035),float3(.89,.12,.025),axial);
                float3 flame=lerp(rim,float3(1,.97,.78),saturate(core*1.63+shock*.14));
                float shimmer=.10*(1-smoothstep(.96,1.31,cross))*smoothstep(.3,.96,cross)*(1-_Vacuum);
                float alpha=saturate((edge*taper*(.79+.21*shock)+shimmer*taper)*_Drive);
                #ifdef UNITY_UI_CLIP_RECT
                    alpha*=UnityGet2DClipping(v.local,_ClipRect);
                #endif
                return fixed4(flame,alpha)*v.color;
            }
            ENDCG
        }
    }
}
