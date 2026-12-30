Shader "Hidden/TRINL/Walk/Layers" {
Properties { _MainTex("Input", 2D)="black" {} }
SubShader {
 Cull Off ZTest Always ZWrite Off
 Pass {
  Blend One One
  HLSLPROGRAM
  #pragma vertex VS
  #pragma fragment PS
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  float4 _Box, _Source, _Frame;
  float _Bottom, _Step, _Sheet;
  struct V { float4 position:SV_POSITION; float3 world:TEXCOORD0; };
  V VS(float3 p:POSITION){
   V v;
   v.world=TransformObjectToWorld(p);
   float h=_Source.y-_Box.y;
   float w=(_Source.y-v.world.y)/h;
   float2 xy=(v.world.xz-_Source.xz+(_Source.xz-_Box.xz)*w)*2/_Box.w;
   if(_Source.w>0){w=1; xy=(v.world.xz-_Box.xz+_Source.xz*(v.world.y-_Box.y))*2/_Box.w;}
   xy=float2(dot(xy,_Frame.xy),dot(xy,_Frame.zw));
   #if UNITY_UV_STARTS_AT_TOP
    xy.y=-xy.y;
   #endif
   v.position=float4(xy,.5*w,w);
   return v;
  }
  float PS(V v, bool front:SV_IsFrontFace):SV_Target{
   float thickness=clamp(v.world.y-_Box.y-_Bottom,0.,_Step);
   // Petals in the countryside generator are open triangles.
   if(_Sheet>.5)return thickness>0 && thickness<_Step?.009:0;
   return thickness*(front?1.:-1.);
  }
  ENDHLSL
 }
 Pass {
  Blend Off
  CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment blur
  #pragma target 4.5
  #include "UnityCG.cginc"
  sampler2D _MainTex;
  float _Radius,_Mip;
  float blur(v2f_img i):SV_Target{
    // Horizontal diffusion. Take absolute values only after accumulating
    // front/back thickness. Keep the second pass at the same sampling pitch.
    float2 dx=float2(_Radius*.65,0);
    float result=0;
    [unroll] for(int x=-4;x<=4;x++){
      float w=exp(-.5*.65*.65*x*x);
      result+=w*abs(tex2Dlod(_MainTex,float4(i.uv+dx*x,0,_Mip)).r);
    }
    return result/3.845116;
  }
  ENDCG
 }
 Pass {
  Blend Off
  CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment vertical
  #include "UnityCG.cginc"
  sampler2D _MainTex;
  float _Radius;
  float vertical(v2f_img i):SV_Target {
    float2 dy=float2(0,_Radius*.65);
    float result=0;
    [unroll] for(int y=-4;y<=4;y++){
      float w=exp(-.5*.65*.65*y*y);
      result+=w*tex2D(_MainTex,i.uv+dy*y).r;
    }
    return result/3.845116;
  }
  ENDCG
 }
 Pass {
  Blend One One
  CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment accumulate
  #include "UnityCG.cginc"
  sampler2D _MainTex;
  float accumulate(v2f_img i):SV_Target { return tex2D(_MainTex,i.uv).r; }
  ENDCG
 }

 // Nearest axial distance, equivalent to FloorSpotLightDepth for one lamp.
 // Min blending keeps the nearest fragment without a hardware depth attachment.
 Pass {
  Blend One One
  BlendOp Min
  HLSLPROGRAM
  #pragma target 4.5
  #pragma vertex DepthVertex
  #pragma fragment DepthFragment
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  float4 _Aim, _Box, _Source, _Frame;
  struct DepthV {float4 pos:SV_POSITION;float distanceToLamp:TEXCOORD0;float height:TEXCOORD1;};
  DepthV DepthVertex(float3 p:POSITION){
    DepthV v;
    float3 world=TransformObjectToWorld(p);
    v.height=world.y-_Box.y;
    if(_Source.w>0){
        v.pos=float4((world.xz-_Box.xz+_Source.xz*v.height)*2/_Box.w,.5,1);
        v.distanceToLamp=20-v.height;
    }else{
        float3 d=world-_Source.xyz;
        float forward=dot(d.xz,_Frame.zw);
        float axial=forward*_Aim.x-d.y*_Aim.y;
        float2 plane=float2(dot(d.xz,_Frame.xy),forward*_Aim.y+d.y*_Aim.x);
        v.pos=float4(plane/_Aim.z,.5*axial,axial);
        v.distanceToLamp=axial;
    }
    #if UNITY_UV_STARTS_AT_TOP
    v.pos.y=-v.pos.y;
    #endif
    return v;
  }
  float DepthFragment(DepthV i):SV_Target{
      clip(i.height);
      clip(i.distanceToLamp-_Aim.w);
      return i.distanceToLamp;
  }
  ENDHLSL
 }
}
}
