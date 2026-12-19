Shader "Nocturne/Rain"
{
 Properties { _Forest("Forest",2D)="white"{} _Gain("Luminance",Float)=.62 }
 SubShader
 {
  Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Geometry+15" "RenderType"="Opaque" }
  Pass
  {
   Tags {"LightMode"="DepthForwardOnly"}
   ZWrite On Cull Back ColorMask 0
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
   float4 Vert(float3 p:POSITION):SV_POSITION { return TransformObjectToHClip(p); }
   float4 Frag():SV_Target {return 0;}
   ENDHLSL
  }
  Pass
  {
   Tags {"LightMode"="ForwardOnly"}
   ZWrite On Cull Back
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
   TEXTURE2D(_Forest);
   SAMPLER(sampler_Forest);
   CBUFFER_START(UnityPerMaterial)
   float _Gain;
   CBUFFER_END
   struct F { float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 dir:TEXCOORD1; };
   F Vert(float3 p:POSITION) {
     F o;
     float3 r=TransformObjectToWorld(p);
     o.w=GetAbsolutePositionWS(r);o.dir=-GetWorldSpaceViewDir(r);
     o.pos=TransformWorldToHClip(r);
     return o;
   }
   float hash(float2 p) { float3 q=frac(p.xyx*float3(.1031,.103,.0973));q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z); }
   float3 water(float2 p, float move, float t)
   {
      float seed=hash(float2(floor(p.x),9));
      p.y+=move*(t*(.5+seed)+.21*sin(t*2+seed*12));
      float2 cell=floor(p),q=frac(p)-.5;
      float s=hash(cell);
      q-=.31*float2(s-.5,hash(cell+5)-.5);
      q.x+=move*.047*sin(16*q.y+s*6);
      q.y*=1-move*.58;
      float2 n=q/(.046+s*s*.17);
      float d=dot(n,n);
      return float3(n*(1-smoothstep(.46,1.,d)), (1-smoothstep(.6,1,d))*(.09+.52*pow(saturate(-n.y),2)));
   }
   float4 Frag(F i):SV_Target {
     float3 ray=normalize(i.dir);
     float2 p=i.w.zy;
     float t=_Time.y;
     float3 drops=water(p*33,0,t)+water(p*69+11,0,t)+water(p*16,1,t*1.3);
     float column=floor(p.x*17.0);
     float seed=hash(float2(column,1));
     float run=frac(p.y*1.62+t*(.21+.23*seed)+9*seed);
     float track=frac(p.x*17)-.2-.6*seed+.034*sin(23*p.y+seed*52)+.009*sin(61*p.y);
     float trail=(1.-smoothstep(.01,.049,abs(track)))*(1.-smoothstep(.025,.82,run))*smoothstep(.41,.84,seed);
     drops.x+=.43*trail*sign(track);
     drops.z+=trail*.19;
     float film=hash(floor(p*float2(420,13)))*.05;
     float2 uv=float2(.448+atan2(ray.z,ray.x)*.127,.581+asin(ray.y)*.234);
     float mist=pow(saturate(dot(ray,normalize(float3(1,.2,-.1)))),7);
     float3 forest=SAMPLE_TEXTURE2D_LOD(_Forest,sampler_Forest,uv+drops.xy*.032,.72+film*7).rgb;
     float lum=dot(forest,float3(.27,.55,.18));
     float edge=smoothstep(.0,.23,min(1.35-abs(p.x-1.35),.96-abs(p.y-1.78)));
     float3 tint=float3(.31,.59,.83)*(.045+1.23*lum+mist*.085+film*.52+drops.z*.65)*(.64+.36*edge);
     float3 blur=normalize(float3(1.,.1,.06));
     tint+=float3(.68,.86,1.)*pow(saturate(dot(ray,blur)),75.)*.25;
     return float4(tint*_Gain*GetCurrentExposureMultiplier(),1);
   }
   ENDHLSL
  }
 }
}
