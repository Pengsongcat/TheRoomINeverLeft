// Shadows of a flower field on the ground, lit only by the visitor's flashlight. Driven by FlowerField.cs.
Shader "Hidden/TRINL/FlowerFieldShadow" {
Properties { _MainTex("Input", 2D)="black" {} }
SubShader {
 Cull Off ZTest Always ZWrite Off
 CGINCLUDE
 #pragma target 4.5
 #include "UnityCG.cginc"
 sampler2D _MainTex; float4 _MainTex_TexelSize;
 float4 _Lamp;   // xyz position, w radius
 float4 _Map;    // xz centre, z width in metres, w texel
 float4 _View;   // floor xz centre, half width, half depth
 float4 _Walk;   // visitor xz
 float4 _Ground; // x bump height, y bump scale
 float4 _Wind;   // xy direction and strength, z time
 float4 _Wedge;  // xy flat direction of the beam, z cosine of its flat half angle (-1: all round), w how far it reaches
 float Ground(float2 p){ float2 s=p*_Ground.y; return _Ground.x*(.5*sin(1.7*s.x+.6*s.y)+.3*sin(-1.1*s.x+2.3*s.y+1)+.2*sin(3.9*s.x+3.1*s.y+2)); }
 float2 Vogel(int i,int n,float turn){ float r=sqrt((i+.5)/n),a=i*2.39996323+turn; return r*float2(cos(a),sin(a)); }
 float2 FloorAt(float2 uv){ return _View.xy+(uv*2-1)*_View.zw; }
 // Nothing outside the beam is ever lit, so skip it
 bool Outside(float2 q){ float2 w=q-_Lamp.xz; float l=length(w); return l>_Wedge.w||(l>.05&&dot(w,_Wedge.xy)<_Wedge.z*l); }
 ENDCG

 // 0: how far below the light the nearest plant is
 Pass { Blend One One BlendOp Min
  CGPROGRAM
  #pragma vertex v
  #pragma fragment f
  float2 _Flowers; // distance from the visitor where flowers start to end, and where they are gone
  struct A { float3 p:POSITION; float4 plant:TEXCOORD0; float3 axis:TEXCOORD1; }; // plant: root xz, clear distance, kind; axis: stem point or flower centre this vertex belongs to
  struct M { float4 pos:SV_POSITION; float y:TEXCOORD0; };
  float3 Sway(float3 p,float h){ h=max(h,0); float g=.6+.4*sin(.9*p.x+.7*p.z-1.3*_Wind.z);
   float2 s=_Wind.xy*(g*(.55+.45*sin(1.9*_Wind.z-1.6*p.x-1.1*p.z)))+_Wind.yx*.25*sin(3.1*_Wind.z+4*p.x+3*p.z);
   p.xz+=s*h*sqrt(h); return p; }
  M v(A i){
   float2 tile=float2(unity_ObjectToWorld._m03,unity_ObjectToWorld._m23), root=i.plant.xy+tile; float d=distance(root,_Walk.xy);
   int kind=(int)(i.plant.w+.5); // 0 grass, 1 open flowers, 2 rapeseed, 3 grass that only stands farther away
   float size=smoothstep(i.plant.z-.08,i.plant.z+.14,d), tall=1; // plants make room around the visitor
   if(kind==0) tall=lerp(.62,1,smoothstep(.7,1.1,d));
   else if(kind==3) size*=smoothstep(2.3,2.9,d);
   else size*=1-smoothstep(_Flowers.x,_Flowers.y,d);
   if(kind==1) tall=.36+.12*smoothstep(.75,1.15,d)+.12*smoothstep(1.3,1.7,d);
   float3 axis=i.axis-float3(i.plant.x,0,i.plant.y), o=i.p-i.axis;
   if(kind==1){ float2 t=(_Walk.xy-root)/max(d,.01); o.xz=o.x*float2(-t.y,t.x)-o.z*t; } // open flowers face the visitor
   float3 p=float3(root.x,Ground(root),root.y)+axis*tall*size+o*size;
   p=Sway(p,p.y);
   M r; r.y=p.y; float w=(_Lamp.y-p.y)/_Lamp.y; float2 xy=(p.xz-_Lamp.xz+(_Lamp.xz-_Map.xy)*w)*2/_Map.z;
   #if UNITY_UV_STARTS_AT_TOP
   xy.y=-xy.y;
   #endif
   r.pos=float4(xy,.5*w,w); return r; }
  float f(M i):SV_Target{ float d=_Lamp.y-i.y; clip(d-.05); return d; }
  ENDCG }

 // 1: soft shadow on the ground. R light, G blur radius in metres, B how much of the light is hidden
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Blur;    // x strength, y growth with height above the ground, z widest in metres, w least in metres
  float4 _BlurFar; // blur also grows with distance from the light: x from here, y how fast, z most times wider
  float2 _Taps;    // samples to find the plant, samples to blur
  float Wider(float away){ return min(exp(_BlurFar.y*max(0,away-_BlurFar.x)),_BlurFar.z); }
  float Occ(float2 uv){ return tex2Dlod(_MainTex,float4(uv,0,0)).r; }
  float4 f(v2f_img i):SV_Target{
   float2 at=FloorAt(i.uv); if(Outside(at)) return float4(1,0,0,1);
   float2 q=at-_Lamp.xz; float rec=_Lamp.y-Ground(at), perM=_Lamp.y/_Map.z;
   float2 uv=(q*_Lamp.y/rec+_Lamp.xz-_Map.xy)/_Map.z+.5;
   float turn=frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))))*6.2831853;
   float bias=.01+rec*.002, nearest=max(rec*.1,.05), most=_Blur.z*perM/rec;
   float search=clamp(_Lamp.w*(rec-nearest)/rec*perM/nearest,2*_Map.w,.25);
   search=min(search*_Blur.x*pow(rec-nearest,_Blur.y),most)*Wider(length(q));
   int find=(int)_Taps.x, soft=(int)_Taps.y; float sum=0,n=0;
   [loop] for(int k=0;k<find;k++){ float2 st=Vogel(k,find,turn)*sqrt((k+.5)/find);
    float d=Occ(k==0?uv:uv+st*search); if(d<rec-bias){ float w=1/(rec-d+.05); sum+=d*w; n+=w; } }
   if(n<=0) return float4(1,0,0,1);
   float b=sum/n, wide=Wider(length(q)*b/rec), hit=0;
   float radius=min(_Lamp.w*(rec-b)/b*perM/rec*_Blur.x*pow(max(rec-b,.001),_Blur.y),most)*wide;
   radius=max(radius,max(1.5*_Map.w,_Blur.w*wide*perM/rec));
   [loop] for(int j=0;j<soft;j++) hit+=Occ(uv+Vogel(j,soft,turn)*radius)<rec-bias;
   hit/=soft; return float4(1-hit,radius*_Map.z,hit,1); }
  ENDCG }

 // 2: smooth the grain, wider where the shadow is already soft
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float _Smooth;
  float4 f(v2f_img i):SV_Target{
   if(Outside(FloorAt(i.uv))) return float4(1,0,0,1);
   float2 m=1/(2*_View.zw); float r=0;
   for(int k=0;k<8;k++) r=max(r,tex2Dlod(_MainTex,float4(i.uv+Vogel(k,8,0)*_MainTex_TexelSize.xy*2,0,0)).g);
   r=max(r*_Smooth,_MainTex_TexelSize.x*1.5/m.x);
   float3 s=0; for(int j=0;j<24;j++) s+=tex2Dlod(_MainTex,float4(i.uv+Vogel(j,24,0)*r*m,0,0)).rgb;
   return float4(s/24,1); }
  ENDCG }

 // 3: the flashlight on that shadow
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Aim;    // point the flashlight looks at, w exposure
  float4 _Torch;  // hot centre in degrees, outer edge in degrees, strength of the dim outer light
  float4 _Reach;  // distance where the light starts to die away and where it is gone, light used up per metre, from where
  float4 _Shade;  // x light each metre of plant shadow uses up for what is behind it; y,z distances between which the centre-to-edge curve relaxes; w steepness there
  float _Steep;   // centre-to-edge steepness close to the visitor
  float4 f(v2f_img i):SV_Target{
   float2 q=FloorAt(i.uv); if(Outside(q)) return float4(0,0,0,1);
   float d=saturate(tex2Dlod(_MainTex,float4(i.uv,0,0)).b), far=length(q-_Walk.xy);
   float k=lerp(_Steep,_Shade.w,smoothstep(_Shade.y,_Shade.z,length(q-_Lamp.xz)));
   float lit=1-(exp(k*d)-1)/(exp(k)-1);
   float g=Ground(q),e=.012; float3 p=float3(q.x,g,q.y), l=_Lamp.xyz-p, a=_Lamp.xyz-_Aim.xyz; float r2=dot(l,l); float3 n=l/sqrt(r2);
   float3 up=normalize(float3(-(Ground(q+float2(e,0))-g)/e,1,-(Ground(q+float2(0,e))-g)/e));
   float reach=saturate((max(_Ground.x*1.05,0)-g)/max(_Lamp.y-g,.01)); // shadows of the bumps themselves
   [loop] for(int j=1;j<=16;j++){ float s=reach*j/16; float3 h=p+l*s; lit=min(lit,saturate(1+(h.y-Ground(h.xz))/(_Lamp.w*s+.003))); }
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
