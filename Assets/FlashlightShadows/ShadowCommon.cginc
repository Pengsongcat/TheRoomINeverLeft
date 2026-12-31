// What every shadow drawn for FlashlightShadows.cs shares. It sets the values below on each caster's material.
#include "UnityCG.cginc"
float4 _Lamp;   // xyz position, w radius
float4 _Map;    // xz centre, z width in metres, w texel
float4 _View;   // floor xz centre, half width, half depth
float4 _Walk;   // visitor xz
float4 _Ground; // x bump height, y bump scale
float Ground(float2 p){ float2 s=p*_Ground.y; return _Ground.x*(.5*sin(1.7*s.x+.6*s.y)+.3*sin(-1.1*s.x+2.3*s.y+1)+.2*sin(3.9*s.x+3.1*s.y+2)); }

struct ShadowPoint { float4 pos:SV_POSITION; float2 y:TEXCOORD0; }; // y: height, number of its look
// Where this point in the room lands on the shadow map. kind: the number FlashlightShadows.Kind gave
ShadowPoint Put(float3 p,float kind){
 ShadowPoint r; r.y=float2(p.y,kind); float w=(_Lamp.y-p.y)/_Lamp.y; float2 xy=(p.xz-_Lamp.xz+(_Lamp.xz-_Map.xy)*w)*2/_Map.z;
 #if UNITY_UV_STARTS_AT_TOP
 xy.y=-xy.y;
 #endif
 r.pos=float4(xy,.5*w,w); return r; }
// How far below the light it is in half millimetres, and in the 32 steps between two of them the number of its look
float4 Store(ShadowPoint i):SV_Target{ float d=_Lamp.y-i.y.x; clip(d-.05); return (floor(d*2048)*32+floor(i.y.y+.5))/65536; }
