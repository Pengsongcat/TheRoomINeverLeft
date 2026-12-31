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
  #include "ShadowFloor.cginc"
  struct M { float4 pos:SV_POSITION; float2 xz:TEXCOORD0; };
  M v(float4 p:POSITION){ M o; o.xz=mul(unity_ObjectToWorld,p).xz; o.pos=UnityObjectToClipPos(p); return o; }
  float4 f(M i):SV_Target{ return ToScreen(FloorAt(i.xz)); }
  ENDCG }
}}
