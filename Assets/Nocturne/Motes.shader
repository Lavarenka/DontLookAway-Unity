Shader "Nocturne/Motes"
{
 SubShader
 {
  Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
  Pass
  {
   Tags { "LightMode"="ForwardOnly" }
   Blend One One
   ZWrite Off Cull Off ZTest LEqual ColorMask RGB
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
   #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
   struct F { float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float bright:TEXCOORD1; };
   F Vert(float3 p:POSITION, float2 corner:TEXCOORD0,float2 seed:TEXCOORD1) {
     F o;
     float t=_Time.y*(.28+.23*seed.y)+seed.x;
     p+=float3(.115*sin(t),.18*cos(.62*t),.068*sin(t*1.17));
     float3 v=TransformWorldToView(TransformObjectToWorld(p));
     v.xy+=corner*(.0014+.0031*seed.y);
     o.pos=mul(UNITY_MATRIX_P,float4(v,1));
     o.uv=corner;
     o.bright=(.085+.073*sin(t*3.1))*smoothstep(.36,1.3,-v.z);
     return o;
   }
   float4 Frag(F i):SV_Target {
     float a=saturate(1.-dot(i.uv,i.uv));
     return float4(float3(.74,.86,1)*i.bright*a*a*GetCurrentExposureMultiplier(),0);
   }
   ENDHLSL
  }
 }
}
