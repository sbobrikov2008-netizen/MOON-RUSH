Shader "MOON RUSH/Orbital Globe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Surface map", 2D) = "white" {}
        _Spin ("Longitude", Float) = 0
        _Earth ("Atmosphere", Float) = 0
        _Hover ("Hover", Float) = 0
        _Solar ("Solar emission", Float) = 0
        _LightDir ("Direction to sun", Vector) = (-.7,.48,.58,0)
        _ClipRect ("UI clip", Vector) = (-32767, -32767, 32767, 32767)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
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

            sampler2D _MainTex;
            float _Spin, _Earth, _Hover, _Solar;
            float4 _LightDir;
            float4 _ClipRect;

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Interpolated
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                fixed4 color : COLOR;
            };

            Interpolated Vertex(Input v)
            {
                Interpolated o;
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.local=v.vertex.xy;
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }

            fixed4 Fragment(Interpolated v) : SV_Target
            {
                float2 p=(v.uv*2-1)/.75;
                float r=length(p);
                float z=sqrt(max(.00001,1-dot(p,p)));
                float3 normal=normalize(float3(p,z));
                float3 sun=normalize(_LightDir.xyz);
                float2 uv=float2(frac(atan2(normal.x,normal.z)/6.2831853+.5+_Spin),
                    .5+asin(clamp(normal.y,-1,1))/3.1415927);
                float3 albedo=tex2D(_MainTex,uv).rgb;
                float bright=saturate(dot(normal,sun));
                float soft=smoothstep(-.13,.88,dot(normal,sun));
                float3 diffuse=albedo*lerp(.085+.915*soft,1.25,_Solar);
                float fresnel=pow(1-z,3.8)*bright;
                diffuse+=_Earth*fresnel*float3(.08,.29,.61);
                float screenWidth=max(.003,fwidth(r));
                float body=1-smoothstep(1-screenWidth,1+screenWidth,r);
                float margin=1-smoothstep(1.12,1.32,r);
                float atmosphere=exp(-max(0,r-1)*23)*(.29*_Earth+.59*_Solar);
                float rim=exp(-pow((r-1.044)*51,2))*.65*_Hover;
                float halo=(atmosphere+rim)*(1-body)*margin;
                float alpha=saturate(body+halo);
                float3 color=(diffuse*body+lerp(float3(.16,.66,.96),float3(1,.50,.12),_Solar)*halo)/max(.0001,alpha);
                #ifdef UNITY_UI_CLIP_RECT
                    alpha*=UnityGet2DClipping(v.local,_ClipRect);
                #endif
                return fixed4(color,alpha)*v.color;
            }
            ENDCG
        }
    }
}
