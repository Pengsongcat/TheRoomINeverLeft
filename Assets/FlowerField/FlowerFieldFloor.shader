// Shows the lit ground made by FlowerField.cs on a flat floor. Everything else is black.
Shader "TRINL/Flower Field Floor" {
SubShader { Tags{"RenderType"="Opaque"}
 Pass { Cull Off
  CGPROGRAM
  #pragma vertex v
  #pragma fragment f
  #include "UnityCG.cginc"
  sampler2D _FieldLight; float4 _FieldView;
  struct M { float4 pos:SV_POSITION; float2 xz:TEXCOORD0; };
  M v(float4 p:POSITION){ M o; o.xz=mul(unity_ObjectToWorld,p).xz; o.pos=UnityObjectToClipPos(p); return o; }
  float4 f(M i):SV_Target{
   float2 uv=(i.xz-_FieldView.xy)/(2*_FieldView.zw)+.5; if(any(uv<0)||any(uv>1)) return float4(0,0,0,1);
   float3 c=tex2Dlod(_FieldLight,float4(uv,0,0)).rgb;
   #ifndef UNITY_COLORSPACE_GAMMA
   c=float3(GammaToLinearSpaceExact(c.r),GammaToLinearSpaceExact(c.g),GammaToLinearSpaceExact(c.b));
   #endif
   return float4(c,1); }
  ENDCG }
}}
