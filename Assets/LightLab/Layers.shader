Shader "Hidden/TRINL/LightLab/Layers" {
Properties { _MainTex("Input", 2D)="black" {} }
SubShader {
 Cull Off ZTest Always ZWrite Off
 Pass {
  Blend One One
  HLSLPROGRAM
  #pragma vertex VS
  #pragma fragment PS
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  float4 _Box, _Source;
  float _Bottom, _Step;
  struct V { float4 position:SV_POSITION; float3 world:TEXCOORD0; };
  V VS(float3 p:POSITION){
   V v;
   v.world=TransformObjectToWorld(p);
   float h=_Source.y-_Box.y;
   float w=(_Source.y-v.world.y)/h;
   float2 xy=(v.world.xz-_Source.xz+(_Source.xz-_Box.xz)*w)*2/_Box.w;
   if(_Source.w>0){w=1; xy=(v.world.xz-_Box.xz+_Source.xz*(v.world.y-_Box.y))*2/_Box.w;}
   #if UNITY_UV_STARTS_AT_TOP
    xy.y=-xy.y;
   #endif
   v.position=float4(xy,.5*w,w);
   return v;
  }
  float PS(V v, bool front:SV_IsFrontFace):SV_Target{
   float thickness=clamp(v.world.y-_Box.y-_Bottom,0.,_Step);
   return thickness*(front?1.:-1.);
  }
  ENDHLSL
 }
 Pass {
  Blend One One
  CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment blur
  #pragma target 4.5
  #include "UnityCG.cginc"
  sampler2D _MainTex;
  float _Radius,_Mip;
  float blur(v2f_img i):SV_Target{
    float total=0,weights=0;
    [unroll] for(int y=-3;y<=3;y++)
    [unroll] for(int x=-3;x<=3;x++){
      float2 p=float2(x,y)*.86;
      float w=exp(-.5*dot(p,p));
      total+=w*abs(tex2Dlod(_MainTex,float4(i.uv+p*_Radius,0,_Mip)).r);
      weights+=w;
    }
    return total/weights;
  }
  ENDCG
 }
}
}
