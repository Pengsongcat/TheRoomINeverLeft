// Test only: lean layered shadow, plus a PCSS copy and a near-exact reference to judge it against.
Shader "Hidden/TRINL/LayeredTest" {
Properties { _MainTex("Input", 2D)="black" {} }
SubShader {
 Cull Off ZTest Always ZWrite Off
 CGINCLUDE
 #pragma target 4.5
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 float4 _Lamp;   // xyz position, w radius
 float4 _Map;    // xz centre, z width in metres, w texel
 float4 _Lo[4],_Hi[4]; // up to 16 slices, four to a target
 float4 _Pick; float _Radius,_Lod,_Opacity;
 float4 _View;   // floor x,z centre, half width, half depth
 float4 _Far;    // trunk distance where fading starts and ends, and how much shadow is left
 float4 _Tone;   // x darkest light, y edge fade
 float4 _Ground; // x bump height, y bump scale, z how far the ground drops beside the deck, w half width of the deck
 float4 _Step; // level change along a line: xy direction it drops toward, z where it starts, w distance to a second drop (0: straight deck edges)
 float Bump(float2 p){ float2 s=p*_Ground.y; return _Ground.x*(.5*sin(1.7*s.x+.6*s.y)+.3*sin(-1.1*s.x+2.3*s.y+1)+.2*sin(3.9*s.x+3.1*s.y+2)); }
 float Drops(float2 p){ // how many levels down, with slightly worn edges
  if(_Step.w<=0) return abs(p.x)>_Ground.w;
  float a=dot(p,float2(_Step.y,-_Step.x)), s=dot(p,_Step.xy)-_Step.z;
  float w1=.012*sin(a*7.3), w2=.03*sin(a*3.1+2);
  return smoothstep(-.3,.3,s-w1)+smoothstep(-.3,.3,s-_Step.w-w2); } // soft slopes, so that no hard line shows where the ground drops
 float Ground(float2 p){ float n=Drops(p); return n>0?Bump(p)*saturate(n)-_Ground.z*n:(_Ground.z>0?0:Bump(p)); }
 float4 _Wind; // direction and strength (metres of sway at 1 m height), z time; 0: still air
 float3 Sway(float3 p){ float h=max(p.y,0), g=.6+.4*sin(.9*p.x+.7*p.z-1.3*_Wind.z);
  float2 s=_Wind.xy*(g*(.55+.45*sin(1.9*_Wind.z-1.6*p.x-1.1*p.z)))+_Wind.yx*.25*sin(3.1*_Wind.z+4*p.x+3*p.z);
  p.xz+=s*h*sqrt(h); return p; }
 struct M { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
 M Project(float3 p:POSITION){
  p=Sway(p); M o; o.world=p;
  float w=(_Lamp.y-p.y)/_Lamp.y;
  float2 xy=(p.xz-_Lamp.xz+(_Lamp.xz-_Map.xy)*w)*2/_Map.z;
  #if UNITY_UV_STARTS_AT_TOP
  xy.y=-xy.y;
  #endif
  o.pos=float4(xy,.5*w,w); return o;
 }
 float2 Vogel(int i,int n,float turn){ float r=sqrt((i+.5)/n),a=i*2.39996323+turn; return r*float2(cos(a),sin(a)); }
 float2 FloorUV(float2 uv){ return (_View.xy+(uv*2-1)*_View.zw-_Map.xy)/_Map.z+.5; }
 float4 Print(float lit){
  float shade=lerp(_Tone.x,1,1-pow(clamp(1-lit,1e-5,1),1+_Tone.y));
  return float4(lerp(float3(.05,.075,.085),float3(.965,.95,.905),pow(shade,1/2.2)),1);
 }
 ENDCG
 // 0: all height slices in one scene draw. Front minus back faces leaves the thickness in each slice.
 Pass { Blend One One
  CGPROGRAM
  #pragma vertex Project
  #pragma fragment f
  struct O { float4 a:SV_Target0; float4 b:SV_Target1; float4 c:SV_Target2; float4 d:SV_Target3; };
  O f(M i,bool front:SV_IsFrontFace){ O o; float s=front?1:-1;
   float y=i.world.y;
   o.a=s*clamp(y-_Lo[0],0,_Hi[0]-_Lo[0]); o.b=s*clamp(y-_Lo[1],0,_Hi[1]-_Lo[1]);
   o.c=s*clamp(y-_Lo[2],0,_Hi[2]-_Lo[2]); o.d=s*clamp(y-_Lo[3],0,_Hi[3]-_Lo[3]); return o; }
  ENDCG }
 // 1: thickness to blocked light, before any blur
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{ return 1-exp(-_Opacity*abs(tex2Dlod(_MainTex,float4(i.uv,0,0)))); }
  ENDCG }
 // 2: disc blur of one slice
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float f(v2f_img i):SV_Target{ float s=0;
   [loop] for(int k=0;k<64;k++) s+=dot(_Pick,tex2Dlod(_MainTex,float4(i.uv+Vogel(k,64,0)*_Radius,0,_Lod)));
   return 1-s/64; }
  ENDCG }
 // 3: multiply light that gets through
 Pass { Blend DstColor Zero
  CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{ return tex2Dlod(_MainTex,float4(i.uv,0,0)).rrrr; }
  ENDCG }
 // 4: nearest blocker distance for PCSS
 Pass { Blend One One BlendOp Min
  CGPROGRAM
  #pragma vertex Project
  #pragma fragment f
  float4 _Slice; // only objects between these heights; both 0: everything
  float f(M i):SV_Target{ clip(i.world.y+1.5); if(_Slice.y>_Slice.x) clip(min(i.world.y-_Slice.x,_Slice.y-i.world.y)); float d=_Lamp.y-i.world.y; clip(d-.05); return d; }
  ENDCG }
 // 5: PCSS, same search, sample counts and noise as WalkPool.shader
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float Occ(float2 uv){ return tex2Dlod(_MainTex,float4(uv,0,0)).r; }
  float4 f(v2f_img i):SV_Target{
   float2 uv=FloorUV(i.uv); float rec=_Lamp.y,lamp=_Lamp.w,texel=_Map.w,perM=rec/_Map.z;
   float turn=frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))))*6.2831853;
   float bias=.01+rec*.002, nearest=max(rec*.1,.05);
   float search=clamp(lamp*(rec-nearest)/rec*perM/nearest,2*texel,.25);
   float sum=0,n=0;
   for(int k=0;k<16;k++){ float2 st=Vogel(k,16,turn)*sqrt((k+.5)/16);
    float d=Occ(k==0?uv:uv+st*search); if(d<rec-bias){sum+=d;n++;} }
   float b=n>0?sum/n:rec, radius=max(lamp*(rec-b)/b*perM/rec,1.5*texel), lit=0;
   for(int j=0;j<48;j++) lit+=Occ(uv+Vogel(j,48,turn)*radius)>=rec-bias;
   // Distance from the lamp to the blocker along the floor, from similar triangles.
   float2 q=_View.xy+(i.uv*2-1)*_View.zw-_Lamp.xz;
   float keep=lerp(1,_Far.z,smoothstep(_Far.x,_Far.y,length(q)*b/rec));
   return Print(n>0?1-(1-lit/48)*keep:1); }
  ENDCG }
 // 6: solid shadow from one point of the lamp
 Pass { CGPROGRAM
  #pragma vertex Project
  #pragma fragment f
  float4 f(M i):SV_Target{ return 1; }
  ENDCG }
 // 7: average those
 Pass { Blend One One
  CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{ return tex2Dlod(_MainTex,float4(i.uv,0,0)).r*_Opacity; }
  ENDCG }
 // 8: show a light map on the floor (_Pick.x: 1 when the map holds shadow instead of light)
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{ float v=tex2Dlod(_MainTex,float4(FloorUV(i.uv),0,0)).r; return Print(_Pick.x>.5?1-v:v); }
  ENDCG }
 // 9: PCSS written once to a texture lying on the ground. R light, G blur radius in metres.
 // Every sample is faded by the distance of the object it hit, so near and far objects stay separate.
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Blur; // x blur strength, y how steeply it grows with height above the ground, z widest blur in metres; all 0: real optics
  float4 _BlurFar; // blur also grows with how far the object is from the light: x from this distance in metres, y how fast, z most times wider; y 0: off
  float Wider(float away){ return _BlurFar.y>0?min(exp(_BlurFar.y*max(0,away-_BlurFar.x)),_BlurFar.z):1; }
   float _Near; // closest anything comes to the light, for a high light like the sun
   float Occ(float2 uv){ return tex2Dlod(_MainTex,float4(uv,0,0)).r; }
  float4 f(v2f_img i):SV_Target{
   float2 q=_View.xy+(i.uv*2-1)*_View.zw-_Lamp.xz;
   float lamp=_Lamp.w,texel=_Map.w;
   // the ground here may be higher or lower than zero: look along the ray to that height
   float rec=_Lamp.y-Ground(q+_Lamp.xz), up=_Lamp.y/rec, perM=_Lamp.y/_Map.z;
   float2 uv=(q*up+_Lamp.xz-_Map.xy)/_Map.z+.5;
   float turn=frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))))*6.2831853;
   float bias=.01+rec*.002, nearest=max(max(rec*.1,.05),_Near);
   float search=clamp(lamp*(rec-nearest)/rec*perM/nearest,2*texel,.25);
   if(_Blur.x>0) search=min(search*_Blur.x*pow(rec-nearest,_Blur.y),_Blur.z*perM/rec)*Wider(length(q));
   float sum=0,n=0;
   for(int k=0;k<96;k++){ float2 st=Vogel(k,96,turn)*sqrt((k+.5)/96);
    float d=Occ(k==0?uv:uv+st*search); if(d<rec-bias){ float w=_Blur.x>0?1/(rec-d+.05):1; sum+=d*w;n+=w; } } // lower objects count more, so a tree above a rail does not smear the rail
   float b=n>0?sum/n:rec, radius=lamp*(rec-b)/b*perM/rec, dark=0, hit=0, wide=Wider(length(q)*b/rec);
   if(_Blur.x>0) radius=min(radius*_Blur.x*pow(max(rec-b,.001),_Blur.y),_Blur.z*perM/rec)*wide;
   radius=max(radius,max(1.5*texel,_Blur.w*wide*perM/rec)); // w: least blur in metres, so thin blades do not break into dots
   for(int j=0;j<128;j++){ float2 o=Vogel(j,128,turn)*radius; float d=Occ(uv+o);
    if(d<rec-bias) hit++;
    if(d<rec-bias) { float t=max(0,length(q+o*_Map.z)*d/rec-_Far.x)/(.6*_Far.y); dark+=exp(-t*t/(1+t)); } } // eases in, so no line shows where fading starts
   return float4(n>0?1-dark/128:1,n>0?radius*_Map.z:0,hit/128,1); }
  ENDCG }
 // 10: smooth the grain on the ground, wider where the shadow is already soft
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _MainTex_TexelSize;
  float4 f(v2f_img i):SV_Target{
   float2 m=1/(2*_View.zw); float r=0; float2 e=_MainTex_TexelSize.xy*3;
   for(int k=0;k<8;k++) r=max(r,tex2Dlod(_MainTex,float4(i.uv+Vogel(k,8,0)*e,0,0)).g);
   r=max(r*_Radius,_MainTex_TexelSize.x*1.5/m.x);
   float3 s=0; for(int j=0;j<24;j++) s+=tex2Dlod(_MainTex,float4(i.uv+Vogel(j,24,0)*r*m,0,0)).rgb;
   return float4(s/24,1); }
  ENDCG }
 // 11: show a ground texture that already matches the view
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{ return Print(tex2Dlod(_MainTex,float4(i.uv,0,0)).r); }
  ENDCG }
 // 12: reshape centre to edge. _Pick: x curve (0 linear, 1 smooth, 2 exponential, 3 soft shoulder), y steepness, z solid centre.
 // The curve works on how much of the lamp is hidden; the distance fade is applied after it.
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{ float4 t=tex2Dlod(_MainTex,float4(i.uv,0,0));
   float keep=saturate((1-t.r)/max(t.b,1e-4)), d=saturate(t.b/(1-_Pick.z)), k=_Pick.y;
   if(_Pick.x>2.5) d=(1-exp(-k*d))/(1-exp(-k));
   else if(_Pick.x>1.5) d=(exp(k*d)-1)/(exp(k)-1);
   else if(_Pick.x>.5) d=d*d*(3-2*d);
   return Print(1-d*keep); }
  ENDCG }
 // 13: the same shadow lit by a spotlight: beam edge, falloff, angle to the ground, and shadows cast by the bumps
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Walk; // visitor x,z; where shadows start to fade; how fast (0: no fade)
  float4 _Reach; // distance from the visitor where the light starts to die away, and where it is gone (0: never)
  float4 _Shade; // x how much light each metre of plant shadow uses up for everything behind it (0: off); y,z between these distances the centre-to-edge curve relaxes, so soft far shadows stay dark; w steepness there
  float4 _Aim,_Cone,_Torch; // _Torch: hot centre in degrees, outer edge in degrees, strength of the dim outer light, on
  // // aim point; cosines of the full and the outer beam, exposure, light in the dark
  float4 f(v2f_img i):SV_Target{ float4 t=tex2Dlod(_MainTex,float4(i.uv,0,0));
   float keep=saturate((1-t.r)/max(t.b,1e-4)), d=saturate(t.b/(1-_Pick.z)), k=_Pick.y;
   float2 q=_View.xy+(i.uv*2-1)*_View.zw;
   if(_Shade.x>0) k=lerp(k,_Shade.w,smoothstep(_Shade.y,_Shade.z,length(q-_Lamp.xz)));
   d=(exp(k*d)-1)/(exp(k)-1); float lit=1-d*keep;
   float g=Ground(q);
   float3 p=float3(q.x,g,q.y), l=_Lamp.xyz-p, a=_Lamp.xyz-_Aim.xyz; float r2=dot(l,l); float3 n=l/sqrt(r2);
   float e=.012, rough=_Ground.z<=0?1:saturate(Drops(q));
   float3 up=normalize(float3(-rough*(Bump(q+float2(e,0))-Bump(q))/e,1,-rough*(Bump(q+float2(0,e))-Bump(q))/e));
   // walk toward the light until clear of the highest bump
   float top=_Ground.x*1.05, reach=saturate((max(top,0)-g)/max(_Lamp.y-g,.01));
   [loop] for(int j=1;j<=48;j++){ float s=reach*j/48; float3 h=p+l*s; float level=_Walk.w>0?(Drops(q)>0?Bump(h.xz)*saturate(Drops(q))-_Ground.z*Drops(q):(_Ground.z>0?0:Bump(h.xz))):Ground(h.xz); // the deck side is a real object now, so only bumps count here
    lit=min(lit,saturate(1+(h.y-level)/(_Lamp.w*s+.003))); }
   if(_Walk.w>0){ float w=max(0,length(q-_Walk.xy)-_Walk.z)/_Walk.w; lit=1-(1-lit)*exp(-w*w/(1+w)); }
   float beam=smoothstep(_Cone.y,_Cone.x,dot(n,normalize(a)));
   if(_Torch.w>0){ float deg=degrees(acos(clamp(dot(n,normalize(a)),-1,1))), c=deg/_Torch.x;
    float ring=exp(-pow((deg-_Torch.x*1.75)/(_Torch.x*.28),2)); // faint ring that a reflector leaves around the hot centre
    beam=exp(-c*c*.9)+_Torch.z*(1+.35*ring)*(1-smoothstep(_Torch.y*.72,_Torch.y,deg)); }
   float aimed=normalize(a).y/dot(a,a);
   float E=lit*beam*max(dot(up,n),0)/r2/aimed;
   E=1-exp(-_Cone.z*E)+_Cone.w;
   if(_Reach.y>0){ float far=1-smoothstep(_Reach.x,_Reach.y,length(q-_Walk.xy)); E*=far*far; E*=exp(-_Reach.z*max(0,length(q-_Walk.xy)-_Reach.w)); } // z: how much light the plants use up per metre, w: from where
   if(_Shade.x>0){ // follow the light from the visitor to here and add up the plant shadow it crossed
    float2 way=q-_Lamp.xz, side=float2(-way.y,way.x)*.012; float sum=0;
    [loop] for(int m=0;m<48;m++){ float s=(m+.5)/48; for(int o=-1;o<=1;o++){ float2 w=(_Lamp.xz+(way+side*o)*s-_View.xy)/(2*_View.zw)+.5; if(all(w>0)&&all(w<1)) sum+=tex2Dlod(_MainTex,float4(w,0,0)).b; } }
    E*=exp(-_Shade.x*sum/144*length(way)); }
   return float4(pow(saturate(E*float3(1,.945,.85)),1/2.2),1); }
  ENDCG }
 // 14: the lit floor as seen from the visitor's eyes
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Eye,_Look; // eye position and turn; tilt down, half height of view, aspect
  float4 f(v2f_img i):SV_Target{ float2 s=(i.uv*2-1)*_Look.y*float2(_Look.z,1); float3 d=normalize(float3(s,1));
   float c=cos(_Look.x),n=sin(_Look.x); d=float3(d.x,d.y*c-d.z*n,d.y*n+d.z*c);
   c=cos(_Eye.w);n=sin(_Eye.w); d=float3(d.x*c+d.z*n,d.y,-d.x*n+d.z*c);
   float4 dark=float4(pow(_Look.w*float3(1,.945,.85),1/2.2),1); if(d.y>-.01) return dark;
   float2 p=_Eye.xz-d.xz*_Eye.y/d.y, uv=(p-_View.xy)/(2*_View.zw)+.5; float2 m=min(uv,1-uv);
   return lerp(dark,tex2Dlod(_MainTex,float4(uv,0,0)),smoothstep(0,.13,min(m.x,m.y))); }
  ENDCG }
 // 15: add the light of two lamps
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  sampler2D _Other;
  float4 f(v2f_img i):SV_Target{ float3 a=pow(tex2Dlod(_MainTex,float4(i.uv,0,0)).rgb,2.2)+pow(tex2Dlod(_Other,float4(i.uv,0,0)).rgb,2.2);
   return float4(pow(saturate(a),1/2.2),1); }
  ENDCG }
 // 16: join the shadows of low and high objects, each blurred on its own
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  sampler2D _Other; float4 _Come; // x how far the first shadow has appeared, 0 to 1; y 1: use it
  float4 f(v2f_img i):SV_Target{ float4 a=tex2Dlod(_MainTex,float4(i.uv,0,0)),b=tex2Dlod(_Other,float4(i.uv,0,0));
   if(_Come.y>.5){ a.r=1-(1-a.r)*_Come.x; a.b*=_Come.x; }
   return float4(a.r*b.r,max(a.g,b.g),1-(1-a.b)*(1-b.b),1); }
  ENDCG }
}}
