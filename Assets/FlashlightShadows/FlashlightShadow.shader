// Soft shadows on the floor, lit only by the visitor's flashlight. Driven by FlashlightShadows.cs.
Shader "Hidden/TRINL/FlashlightShadow" {
Properties { _MainTex("Input", 2D)="black" {} }
SubShader {
 Cull Off ZTest Always ZWrite Off
 CGINCLUDE
 #pragma target 4.5
 #include "ShadowCommon.cginc"
 sampler2D _MainTex; float4 _MainTex_TexelSize;
 float4 _Wedge;  // xy flat direction of the beam, z cosine of its flat half angle (-1: all round), w how far it reaches
 float2 Vogel(int i,int n,float turn){ float r=sqrt((i+.5)/n),a=i*2.39996323+turn; return r*float2(cos(a),sin(a)); }
 float2 FloorAt(float2 uv){ return _View.xy+(uv*2-1)*_View.zw; }
 // Nothing outside the beam is ever lit, so skip it
 bool Outside(float2 q){ float2 w=q-_Lamp.xz; float l=length(w); return l>_Wedge.w||(l>.05&&dot(w,_Wedge.xy)<_Wedge.z*l); }
 ENDCG

 // 0: any model, as ShadowObject draws it
 Pass { Blend One One BlendOp Min
  CGPROGRAM
  #pragma vertex v
  #pragma fragment Store
  float4 _Foot; // x, z where the object stands, number of its look
  float4 _Sway; // xy direction and strength of the wind, z time; 0 for what stands still
  ShadowPoint v(float4 p:POSITION){ float3 w=mul(unity_ObjectToWorld,float4(p.xyz,1)).xyz; float h=max(w.y,0); // the wind bends it more the higher up, the same way as the flower field
   float2 s=_Sway.xy*((.6+.4*sin(.9*w.x+.7*w.z-1.3*_Sway.z))*(.55+.45*sin(1.9*_Sway.z-1.6*w.x-1.1*w.z)))+_Sway.yx*.25*sin(3.1*_Sway.z+4*w.x+3*w.z);
   w.xz+=s*h*sqrt(h); w.y+=Ground(_Foot.xy); return Put(w,_Foot.z); }
  ENDCG }

 // 1: soft shadow on the ground. R light, G blur radius in metres, B how much of the light is hidden
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Blur;    // x strength, y growth with height above the ground, z widest in metres, w least in metres
  float4 _BlurFar; // blur also grows with distance from the light: x from here, y how fast, z most times wider
  float4 _Kinds[16]; // each look: least blur in metres (0: soft by height), how fast it grows with distance, how dark, whether to look closer for thin parts
  float _Fades[16];  // each look: 1 there, 0 faded away
  float4 _KindCount; // how many looks there are, whether any is fine, whether things lie on top, whether any is fading
  sampler2D _Upper; // the stones lying on top of the others
  float2 _Grain;   // keeps the sampling pattern lying still on the ground while the view moves
  float2 _Taps;    // samples to find the plant, samples to blur
  float Wider(float away){ return min(exp(_BlurFar.y*max(0,away-_BlurFar.x)),_BlurFar.z); }
  float Raw(sampler2D map,float2 uv){ return tex2Dlod(map,float4(uv,0,0)).r; }
  float Occ(float raw){ return floor(raw*4096)/4096; }
  bool Solid(float raw){ return fmod(floor(raw*4096),2)>.5; } // every look but those soft by height
  float Least(float2 look,float away){ return min(look.x*exp(look.y*max(0,away-.9)),.3); } // metres
  int Look(float raw){ return (int)fmod(floor(raw*65536+.5),16); }
  // x how much of the light is hidden, y blur radius on the map, z how much of it is fine, w how much has not faded
  float4 Soft(sampler2D map,float2 at,float2 pix,int find,int soft,float top){
   float2 q=at-_Lamp.xz; float rec=_Lamp.y-Ground(at), perM=_Lamp.y/_Map.z;
   float2 uv=(q*_Lamp.y/rec+_Lamp.xz-_Map.xy)/_Map.z+.5;
   float turn=frac(52.9829189*frac(dot(pix,float2(.06711056,.00583715))))*6.2831853;
   float bias=.01+rec*.002, nearest=max(rec*.1,.05), most=_Blur.z*perM/rec;
   float search=clamp(_Lamp.w*(rec-nearest)/rec*perM/nearest,2*_Map.w,.25);
   search=min(search*_Blur.x*pow(rec-nearest,_Blur.y),most)*Wider(length(q));
   float fine0=0, limit=ceil((rec-bias)*4096)/4096; // stored values below this are nearer than the ground
   [loop] for(int c=1;c<(int)_KindCount.x;c++){ float l=Least(_Kinds[c].xy,length(q))*perM/rec; search=max(search,l); if(_Kinds[c].w>0) fine0=max(fine0,l); }
   float sum=0,n=0,solid=0; float4 look=0; // solid: weight of all looks that are not soft by height; look: what those are like together
   [loop] for(int k=0;k<find;k++){ float2 st=Vogel(k,find,turn)*sqrt((k+.5)/find);
    float o=Raw(map,k==0?uv:uv+st*search); if(o<limit){ float d=Occ(o), w=1/(rec-d+.05); sum+=d*w; n+=w;
     if(Solid(o)){ solid+=w; look+=w*_Kinds[Look(o)]; } } }
   if(_KindCount.y>0) [loop] for(int t=0;t<16;t++){ // look closer for thin twigs; ground without any stays exactly as it was
    float o=Raw(map,uv+Vogel(t,16,turn)*max(fine0*1.5,3*_Map.w)); if(o<limit&&Solid(o)){ int l=Look(o);
     if(_Kinds[l].w>0){ float d=Occ(o), w=2/(rec-d+.05); sum+=d*w; n+=w; solid+=w; look+=w*_Kinds[l]; } } }
   if(n<=0) return 0;
   float b=sum/n, wide=Wider(length(q)*b/rec), hit=0, there=0;
   float radius=min(_Lamp.w*(rec-b)/b*perM/rec*_Blur.x*pow(max(rec-b,.001),_Blur.y),most)*wide;
   radius=max(radius,max(1.5*_Map.w,_Blur.w*wide*perM/rec)); float rock=smoothstep(.15,.6,solid/n);
   look=solid>0?look/solid:float4(0,0,1,0); float even=Least(look.xy,length(q))*perM/rec;
   radius=lerp(max(radius,even*rock),lerp(radius,max(even,1.5*_Map.w),rock),look.w);
   [loop] for(int j=0;j<soft;j++) { float o=Raw(map,uv+Vogel(j,soft,turn)*radius); if(o<limit){ hit++; there+=_KindCount.w>0?_Fades[Look(o)]:1; } } // only what really shades this spot counts, not a fading thing next to it
   return float4(hit/soft*lerp(1,lerp(look.z,1,top),rock),radius*_Map.z*(1+rock*lerp(1,-.6,look.w)),rock*look.w,there/max(hit,1)); } // even edges are long, and grain shows on them: smooth them more
  float4 f(v2f_img i):SV_Target{
   float2 at=FloorAt(i.uv); if(Outside(at)) return float4(1,0,0,0);
   float4 s=Soft(_MainTex,at,i.pos.xy+_Grain,(int)_Taps.x,(int)_Taps.y,0);
   if(_KindCount.z>0){ float4 u=Soft(_Upper,at,(i.pos.xy+_Grain).yx+17,(int)(_Taps.x*.67),(int)(_Taps.y*.75),1); s.x=1-(1-s.x)*(1-u.x); s.y=max(s.y,u.y); s.w=max(s.w,u.w); } // what lies on top is solid, so it stands out from what is under it
   s.x*=s.w; return float4(1-s.x,s.y,s.x,s.z); }
  ENDCG }

 // 2: smooth the grain, wider where the shadow is already soft
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float _Smooth, _Least; // part of the shadow's own blur; never less than this many pixels
  float4 f(v2f_img i):SV_Target{
   if(Outside(FloorAt(i.uv))) return float4(1,0,0,0);
   float2 m=1/(2*_View.zw); float r=0;
   for(int k=0;k<8;k++) r=max(r,tex2Dlod(_MainTex,float4(i.uv+Vogel(k,8,0)*_MainTex_TexelSize.xy*2,0,0)).g);
   r=max(r*_Smooth,_MainTex_TexelSize.x*lerp(_Least,min(_Least,1.1),tex2Dlod(_MainTex,float4(i.uv,0,0)).a)/m.x); // leaves and twigs stay crisp
   float4 s=0; for(int j=0;j<24;j++) s+=tex2Dlod(_MainTex,float4(i.uv+Vogel(j,24,0)*r*m,0,0));
   return s/24; }
  ENDCG }

 // 3: the flashlight on that shadow
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Aim;    // point the flashlight looks at, w exposure
  float4 _Torch;  // hot centre in degrees, outer edge in degrees, strength of the dim outer light
  float4 _Reach;  // distance where the light starts to die away and where it is gone, light used up per metre, from where
  float4 _Shade;  // x light each metre of plant shadow uses up for what is behind it; y,z distances between which the centre-to-edge curve relaxes; w steepness there
  float _Pale;    // how fast shadows lose their shape with distance from the light, 0: they do not
  float _Steep;   // centre-to-edge steepness close to the visitor
  float4 _Block;     // middle of one blurry block on the floor, xy, such as a passing car; the way its long side points, zw
  float4 _BlockSize; // half length, half width, how far it leans per metre of width, width of its soft edge
  float _BlockDark;  // 0 while there is none
  // How much of the light the block takes: a slanted block with round corners and wide soft edges
  float BlockOver(float2 q){ float2 w=q-_Block.xy; float2 c=float2(dot(w,_Block.zw),dot(w,float2(-_Block.w,_Block.z))); c.x-=c.y*_BlockSize.z;
   float soft=_BlockSize.w*(1+.35*max(0,length(q-_Lamp.xz)-1)), round=min(.3,_BlockSize.y); float2 e=abs(c)-_BlockSize.xy+round;
   float d=length(max(e,0))+min(max(e.x,e.y),0)-round; return 1-smoothstep(-soft,soft,d); }
  float4 f(v2f_img i):SV_Target{
   float2 q=FloorAt(i.uv); if(Outside(q)) return float4(0,0,0,1);
   float d=saturate(tex2Dlod(_MainTex,float4(i.uv,0,0)).b), far=length(q-_Walk.xy);
   float k=lerp(_Steep,_Shade.w,smoothstep(_Shade.y,_Shade.z,length(q-_Lamp.xz)));
   float lit=1-(exp(k*d)-1)/(exp(k)-1);
   float past=max(0,length(q-_Lamp.xz)-1.2), seen=exp(-_Pale*past*past/(past+.25)); // far shadows melt into the average light around them, so the distance stays as dark as it was
   if(seen<.9999){ float mean=lit,n=1; [loop] for(int a=0;a<32;a++){ float2 o=Vogel(a,32,0)*.55; if(Outside(q+o)) continue;
     mean+=1-(exp(k*saturate(tex2Dlod(_MainTex,float4(i.uv+o/(2*_View.zw),0,0)).b))-1)/(exp(k)-1); n++; }
    lit=lerp(mean/n,lit,seen); }
   float g=Ground(q),e=.012; float3 p=float3(q.x,g,q.y), l=_Lamp.xyz-p, a=_Lamp.xyz-_Aim.xyz; float r2=dot(l,l); float3 n=l/sqrt(r2);
   float3 up=normalize(float3(-(Ground(q+float2(e,0))-g)/e,1,-(Ground(q+float2(0,e))-g)/e));
   float reach=saturate((max(_Ground.x*1.05,0)-g)/max(_Lamp.y-g,.01)); // shadows of the bumps themselves
   [loop] for(int j=1;j<=16;j++){ float s=reach*j/16; float3 h=p+l*s; lit=min(lit,saturate(1+(h.y-Ground(h.xz))/(_Lamp.w*s+.003))); }
   if(_BlockDark>0) lit*=1-_BlockDark*BlockOver(q);
   float deg=degrees(acos(clamp(dot(n,normalize(a)),-1,1))), c=deg/_Torch.x, ring=exp(-pow((deg-_Torch.x*1.75)/(_Torch.x*.28),2));
   float beam=exp(-c*c*.9)+_Torch.z*(1+.35*ring)*(1-smoothstep(_Torch.y*.72,_Torch.y,deg));
   beam*=1-smoothstep(_Torch.y*.72,_Torch.y,deg)*smoothstep(_Torch.y*.72,_Torch.y,deg);
   float E=lit*beam*max(dot(up,n),0)/r2*dot(a,a)/normalize(a).y;
   E=1-exp(-_Aim.w*E);
   float end=1-smoothstep(_Reach.x,_Reach.y,far); E*=end*end*exp(-_Reach.z*max(0,far-_Reach.w));
   float2 way=q-_Lamp.xz, side=float2(-way.y,way.x)*.012; float sum=0; // plant shadow the light crossed on its way here
   [loop] for(int m=0;m<32;m++){ float s=(m+.5)/32; for(int o=-1;o<=1;o++){ float2 w=(_Lamp.xz+(way+side*o)*s-_View.xy)/(2*_View.zw)+.5; if(all(w>0)&&all(w<1)) sum+=tex2Dlod(_MainTex,float4(w,0,0)).b; } }
   E*=exp(-_Shade.x*sum/96*length(way));
   return float4(pow(saturate(E*float3(1,.945,.85)),1/2.2),1); }
  ENDCG }
}}
