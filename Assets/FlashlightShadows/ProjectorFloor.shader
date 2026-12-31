// The floor of the real room as the projector shows it: fills the screen, bent so its corners land on the room's corners.
// See ProjectorView.cs
Shader "Hidden/TRINL/Projector Floor" {
SubShader { Tags{"RenderType"="Opaque"}
 Pass { Cull Off ZTest Always ZWrite Off
  CGPROGRAM
  #pragma vertex v
  #pragma fragment f
  #include "UnityCG.cginc"
  #include "ShadowFloor.cginc"
  float4x4 _ToFloor; // screen (0 to 1, from the lower left) to floor (0 to 1, from the left back corner)
  float4 _Align;     // 1 while aligning, corner being moved (0 to 3), side of the square (metres), changes every frame
  float _Grain;
  struct M { float4 pos:SV_POSITION; float4 at:TEXCOORD0; };
  M v(float4 p:POSITION){ M o; o.pos=float4(p.xy*2-1,UNITY_NEAR_CLIP_VALUE,1); o.at=ComputeScreenPos(o.pos); return o; }
  float Hash(float2 p){ p=frac(p*float2(.1031,.103)); p+=dot(p,p.yx+33.33); return frac((p.x+p.y)*p.x); }
  float Line(float d,float w){ return 1-smoothstep(0,1,abs(d)/max(fwidth(d)*w,1e-6)); }
  float4 f(M i):SV_Target{
   float3 h=mul((float3x3)_ToFloor,float3(i.at.xy/i.at.w,1)); float2 uv=h.xy/h.z, xz=(uv-.5)*_Align.z;
   float inside=h.z>0&&all(uv>=0)&&all(uv<=1);
   float3 c=h.z>0?FloorAt(xz)*inside:0;
   if(_Align.x>.5){
    float2 wall=xz+_Align.z*.5, cell=abs(frac(wall+.5)-.5)/max(fwidth(wall)*1.5,1e-6); // a line every metre from the left and back wall
    float lines=(1-smoothstep(0,1,min(cell.x,cell.y)))*.35;
    float2 out_=abs(uv-.5)-.5; float border=max(Line(out_.x,4)*(out_.y<.002),Line(out_.y,4)*(out_.x<.002));
    float2 corner=float2(_Align.y==1||_Align.y==2,_Align.y<2)-.5; // front left, front right, back right, back left
    float ring=length(xz-corner*_Align.z); 
    float mark=saturate(Line(ring-.3,4)+(ring<.06));
    float2 a=xz-float2(0,_Align.z*.5-.75); // an arrow towards the front wall
    float arrow=(a.y<.35&&a.y>0&&abs(a.x)<(.35-a.y)*.7)||(a.y<=0&&a.y>-.45&&abs(a.x)<.06);
    c=max(c*.5,max(lines,arrow*.8))*inside; c=max(c,max(border,mark)*(h.z>0)); }
   // Fine grain hides the steps between very dark shades. None where it is black.
   float2 px=i.pos.xy+_Align.w; float grain=(Hash(px)+Hash(px+71.7)-1)/255*_Grain;
   c=max(0,c+grain*saturate(c.g*255));
   return ToScreen(c); }
  ENDCG }
}}
