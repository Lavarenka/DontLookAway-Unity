Shader "Arrival/Autumn shower"
{
    Properties { _WetMap ("Puddles", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Rain"
            Tags { "LightMode"="ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/SpaceTransforms.hlsl"

            TEXTURE2D(_WetMap);
            SAMPLER(sampler_WetMap);
            float _Fork;
            float4 _Squall; // clock, lateral velocity, flash, car z
            struct In { float3 seed:POSITION; float2 corner:TEXCOORD0; float2 style:TEXCOORD1; };
            struct Out {float4 position:SV_POSITION;float2 uv:TEXCOORD0;float4 data:TEXCOORD1;};
            float sheltered(float3 p)
            {
                bool roof = abs(p.x-1.4)<2.02 && p.z>-.18 && p.z<3.1;
                bool car = abs(p.x-1.4)<1.04 && abs(p.z-_Squall.w)<2.28;
                bool well = abs(p.x+3.5)<1.14 && abs(p.z+3.55)<.97;
                return (roof && p.y<3.48)||(car && p.y<1.72)||(well&&p.y<2.86);
            }
            Out vert(In v)
            {
                Out o;
                float t=_Squall.x;
                float3 cam=_WorldSpaceCameraPos.xyz;
                float3 p=v.seed;
                float opacity=1;
                float phase=0;
                float kind=v.style.x;
                float f=v.style.y;
                if(kind<.5)
                {
                    float travel=t*(8+f*4);
                    p.y=frac((p.y-travel)/11)*11;
                    p.x+=t*1.26+_Squall.y*(1-p.y/11);
                    p.z+=t*.36;
                    p.xz=cam.xz+frac((p.xz-cam.xz)/27+.5)*27-13.5;
                    float d=distance(cam,p);
                    opacity=smoothstep(.84,2.5,d)*(1-smoothstep(7.4,13.2,d))*(1-sheltered(p));
                    float3 wind=float3(-.11-_Squall.y*.084,1,-.035);
                    float3 side=normalize(cross(p-cam,wind));
                    p+=wind*v.corner.y*(.058+.085*f)+side*v.corner.x*(.0027+.00061*d);
                }
                else if(kind<1.5)
                {
                    phase=frac(v.seed.y+t*(1.17+f*.7));
                    p.xz=cam.xz+frac((p.xz-cam.xz)/14+.5)*14-7;
                    p.y=.016;
                    float d=distance(cam,p);
                    opacity=(1-smoothstep(3.5,7,d))*(1-sheltered(p));
                    float wet=SAMPLE_TEXTURE2D_LOD(_WetMap,sampler_WetMap,(p.xz+float2(24,76))/float2(48,96),0).b;
                    opacity*=lerp(.16,1.25,wet);
                    p.xz+=v.corner*(.028+.092*phase);
                }
                else
                {
                    float s=sin(_Fork), c=cos(_Fork);
                    p.xz=mul(float2x2(c,s,-s,c),p.xz);
                    opacity=_Squall.z;
                }
                o.position=TransformWorldToHClip(GetCameraRelativePositionWS(p));
                o.uv=v.corner;
                o.data=float4(opacity,phase,kind,f);
                return o;
            }
            float4 frag(Out i):SV_Target
            {
                float a=i.data.x;
                if(i.data.z<.5)
                    a*=saturate(1-abs(i.uv.x))*saturate(1-abs(i.uv.y))*(.105+.24*i.data.w);
                else if(i.data.z<1.5)
                    a*=(1-i.data.y)*(.6*exp(-80*abs(dot(i.uv,i.uv)-.53))+.4*saturate(1-6*length(i.uv)-i.data.y*2));
                else return float4(3,4,6,a);
                return float4(float3(.42,.57,.73)*(.66+_Squall.z*1.35),a);
            }
            ENDHLSL
        }
    }
}