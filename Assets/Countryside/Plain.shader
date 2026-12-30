Shader "TRINL/Countryside/Overcast"
{
 Properties {
  _Mist("Mist distance",Float)=22
  _Sky("Sky",Color)=(.947,.947,.944,1)
  _Tint("Tint",Color)=(1,1,1,1)
  _Mode("0 solid, 1 ground, 2 stream",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Sky,_Tint;
    float _Mode,_Mist;
   CBUFFER_END
   struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 normal:TEXCOORD1; float3 color:COLOR; };
   V Vert(float3 p:POSITION,float3 normal:NORMAL,float4 color:COLOR){
    V v; v.w=TransformObjectToWorld(p);v.p=TransformWorldToHClip(v.w);
    v.normal=TransformObjectToWorldNormal(normal);v.color=color.rgb;return v;
   }
   float hash(float2 p){
    float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p){
    float2 t=smoothstep(0,1,frac(p)),u=floor(p);
    return lerp(lerp(hash(u),hash(u+float2(1,0)),t.x),lerp(hash(u+float2(0,1)),hash(u+1),t.x),t.y);
   }
   half4 Frag(V v):SV_Target {
    float3 n=normalize(v.normal);
    float2 q=v.w.xz;
    float3 base=v.color*_Tint.rgb;
    float light=dot(n,normalize(float3(-.45,1,-.25)));
    base*=.73+.27*light;
    if(_Mode>.5){
      float bands=noise(q*float2(.17,1.8)+noise(q*.12));
      base=v.color*_Tint.rgb*(.977+.032*bands+.025*noise(q*.33)+.14*n.x+.14*n.z);
      if(_Mode>1.5)base*=.91+.13*noise(q*float2(1.4,42))+.035*bands;
    }
    float d=distance(v.w,_WorldSpaceCameraPos)/(_Mist+max(0,_WorldSpaceCameraPos.y-3)*2.75);
    float3 col=lerp(_Sky.rgb,base,exp(-d*d*d*1.48));
    col+=(hash(floor(v.p.xy))-.5)*.014;
    return half4(col,1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
