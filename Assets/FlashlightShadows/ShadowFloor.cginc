// The lit ground made by FlashlightShadows.cs, for whatever shows it: the floor in the scene and the projector.
#ifndef SHADOW_FLOOR
#define SHADOW_FLOOR
sampler2D _FloorLight; float4 _FloorView; float _Room, _Edge;

// Brightness as seen on a screen at this spot (x and z in metres). Everything else is black.
float3 FloorAt(float2 xz){
 float2 uv=(xz-_FloorView.xy)/(2*_FloorView.zw)+.5; if(any(uv<0)||any(uv>1)) return 0;
 float3 c=tex2Dlod(_FloorLight,float4(uv,0,0)).rgb;
 // Black at the edge of the real room, so the light never ends in a hard line there
 float2 fade=saturate((_Room*.5-abs(xz))/max(_Edge,.001)); fade*=fade*(3-2*fade);
 return c*fade.x*fade.y; }

float4 ToScreen(float3 c){
 #ifndef UNITY_COLORSPACE_GAMMA
 c=float3(GammaToLinearSpaceExact(c.r),GammaToLinearSpaceExact(c.g),GammaToLinearSpaceExact(c.b));
 #endif
 return float4(c,1); }
#endif
