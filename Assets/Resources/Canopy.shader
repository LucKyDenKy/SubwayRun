Shader "SubwayRun/Canopy" {
 Properties { _Leaves("Leaves",2D)="white"{} }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
  Pass {
   Cull Off
   AlphaToMask On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
   struct Sprig { float4 pos:SV_POSITION; float3 color:COLOR; float3 uvFog:TEXCOORD0; float3 world:TEXCOORD1; };
   Sprig vert(float3 p:POSITION,float4 tint:COLOR,uint id:SV_VertexID){
      Sprig o;
      float3 world=TransformObjectToWorld(p);
      o.world=world;
      o.pos=TransformWorldToHClip(world);
      o.color=tint.rgb;
      // Each sprig has four independent vertices, in perimeter order.
      uint corner=id%4;
      float d=distance(world,_WorldSpaceCameraPos);
      o.uvFog=float3(corner==1||corner==2,corner>=2,1-exp(-.0012*d-.000011*d*d));
      return o;
   }
   half4 frag(Sprig i):SV_Target{
      half4 sampleColor=SAMPLE_TEXTURE2D(_Leaves,sampler_Leaves,i.uvFog.xy);
      half alpha=saturate((sampleColor.a-.18)*3);
      clip(alpha-.01);
      Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
      float3 V=normalize(_WorldSpaceCameraPos-i.world);
      float through=pow(saturate(dot(-V,sun.direction)),3);
      float d=distance(i.world,_WorldSpaceCameraPos);
      float shade=lerp(sun.shadowAttenuation,.85,smoothstep(65,83,d));
      float3 irradiance=float3(.42,.526,.55)+float3(1.08,.816,.397)*shade*(1+through);
      float3 leaf=i.color*(.15+1.42*sampleColor.r)*irradiance;
      return half4(lerp(leaf,float3(.60,.773,1.006),i.uvFog.z),alpha);
   }
   ENDHLSL
  }
  Pass {
   Name "Canopy shadows"
   Tags { "LightMode"="ShadowCaster" }
   Cull Off
   ColorMask 0
   ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex shadowVert
   #pragma fragment shadowFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
   float3 _LightDirection;
   struct ShadowLeaf { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
   ShadowLeaf shadowVert(float3 p:POSITION,uint id:SV_VertexID){
      ShadowLeaf o;
      uint corner=id%4;
      o.uv=float2(corner==1||corner==2,corner>=2);
      // Offset away from the sun so each two-sided leaf does not shade itself.
      o.pos=TransformWorldToHClip(TransformObjectToWorld(p)-_LightDirection*.033);
      return o;
   }
   half4 shadowFrag(ShadowLeaf i):SV_Target{
      clip(SAMPLE_TEXTURE2D(_Leaves,sampler_Leaves,i.uv).a-.52);
      return 0;
   }
   ENDHLSL
  }
 }
}
