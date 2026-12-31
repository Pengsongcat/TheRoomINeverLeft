// Shows the lit ground made by FlashlightShadows.cs on a flat floor. Everything else is black.
Shader "TRINL/Shadow Floor" {
Properties {
 _Room("Side of the lit square (metres)", Range(1,20)) = 5
 _Edge("Fades to black over (metres, inside its edge)", Range(0,2)) = .7
}
SubShader { Tags{"RenderType"="Opaque"}
 Pass { Cull Off
  CGPROGRAM
  #pragma vertex v
  #pragma fragment f
  #include "UnityCG.cginc"
  sampler2D _FloorLight; float4 _FloorView; float _Room,_Edge;
  struct M { float4 pos:SV_POSITION; float2 xz:TEXCOORD0; };
  M v(float4 p:POSITION){ M o; o.xz=mul(unity_ObjectToWorld,p).xz; o.pos=UnityObjectToClipPos(p); return o; }
  float4 f(M i):SV_Target{
   float2 uv=(i.xz-_FloorView.xy)/(2*_FloorView.zw)+.5; if(any(uv<0)||any(uv>1)) return float4(0,0,0,1);
   float3 c=tex2Dlod(_FloorLight,float4(uv,0,0)).rgb;
   // Black at the edge of the real room, so the light never ends in a hard line there
   float2 fade=saturate((_Room*.5-abs(i.xz))/max(_Edge,.001)); fade*=fade*(3-2*fade); c*=fade.x*fade.y;
   #ifndef UNITY_COLORSPACE_GAMMA
   c=float3(GammaToLinearSpaceExact(c.r),GammaToLinearSpaceExact(c.g),GammaToLinearSpaceExact(c.b));
   #endif
   return float4(c,1); }
  ENDCG }
}}
