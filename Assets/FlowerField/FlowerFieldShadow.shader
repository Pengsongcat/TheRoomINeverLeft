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
  sampler2D _Bank; float4 _BankPlace; // where ground has turned to rock; corner of that map, one over its size
  sampler2D _Grown; float4 _GrownPlace; // where the field has grown; same as above
  float _Thin; // how far the field has faded at the end, 0 to 1
  float _BankStart; // where the bank starts
  float Turned(float2 root){ return step(.5,tex2Dlod(_Bank,float4((root-_BankPlace.xy)*_BankPlace.zw,0,0)).r); }
  float4 _Trees[10]; // x, z, how far it has grown
  float _TreeGrown; // the same for the tree being drawn, evenly in time
  float Wood(float2 root){ float w=0; for(int i=0;i<10;i++) w=max(w,_Trees[i].z*(1-smoothstep(.45,.8,distance(root,_Trees[i].xy)))); return w; } // 1 close to a tree
  sampler2D _Path; float4 _PathPlace; // how open the road to the narrator is; corner of that map, one over its size
  float Path(float2 at){ return tex2Dlod(_Path,float4((at-_PathPlace.xy)*_PathPlace.zw,0,0)).r; }
  float2 _Flowers; // distance from the visitor where flowers start to end, and where they are gone
  struct A { float3 p:POSITION; float4 plant:TEXCOORD0; float3 axis:TEXCOORD1; }; // plant: root xz, clear distance, kind; axis: stem point or flower centre this vertex belongs to
  struct M { float4 pos:SV_POSITION; float2 y:TEXCOORD0; }; // y: height, whether it is rock
  float3 Sway(float3 p,float h){ h=max(h,0); float g=.6+.4*sin(.9*p.x+.7*p.z-1.3*_Wind.z);
   float2 s=_Wind.xy*(g*(.55+.45*sin(1.9*_Wind.z-1.6*p.x-1.1*p.z)))+_Wind.yx*.25*sin(3.1*_Wind.z+4*p.x+3*p.z);
   p.xz+=s*h*sqrt(h); return p; }
  M Put(float3 p,float rock){
   M r; r.y=float2(p.y,rock); float w=(_Lamp.y-p.y)/_Lamp.y; float2 xy=(p.xz-_Lamp.xz+(_Lamp.xz-_Map.xy)*w)*2/_Map.z;
   #if UNITY_UV_STARTS_AT_TOP
   xy.y=-xy.y;
   #endif
   r.pos=float4(xy,.5*w,w); return r; }
  M v(A i){
   float2 tile=float2(unity_ObjectToWorld._m03,unity_ObjectToWorld._m23), root=i.plant.xy+tile; float d=distance(root,_Walk.xy);
   int kind=(int)(i.plant.w+.5); // 0 grass, 1 open flowers, 2 rapeseed, 3 grass that only stands farther away, 4 rock, 5 tree
   float size=smoothstep(i.plant.z-.08,i.plant.z+.14,d), tall=1; // plants make room around the visitor
   if(kind==5){ // stems stand still, twigs and leaves move a little; whatever the visitor walks into thins out
    float3 foot=float3(root.x,0,root.y), on=i.axis-foot, o=i.p-i.axis;
    float tip=saturate(length(on)/1.5)*.72; o*=smoothstep(tip,tip+.28,_TreeGrown); // grows from the trunk out to the leaves
    float3 t=foot+float3(0,Ground(root),0)+on+o*smoothstep(.3,.7,distance(i.axis.xz,_Walk.xy));
    return Put(lerp(t,Sway(t,t.y),saturate(length(on.xz)*2-.2)),1); }
   if(kind==0) tall=lerp(.62,1,smoothstep(.7,1.1,d));
   else if(kind==3) size*=smoothstep(2.3,2.9,d);
   else size*=1-smoothstep(_Flowers.x,_Flowers.y,d);
   if(kind==1) tall=.36+.12*smoothstep(.75,1.15,d)+.12*smoothstep(1.3,1.7,d);
   if(kind==4){ // rocks do not sway or make room; only on the road to the narrator they sink, each at its own moment, and come back
    float3 k=(i.p-float3(i.axis.x,0,i.axis.z))*Turned(root);
    float own=.45*frac(sin(dot(root,float2(63.7,211.9)))*43758.5), down=smoothstep(own,own+.55,Path(root)); k*=1-down;
    return Put(float3(root.x,Ground(root),root.y)+k,1); }
   float shore=_BankStart+.28*sin(1.3*root.y+.6)+.14*sin(3.1*root.y+2); // same line as FlowerFieldRocks.Edge
   float stony=Turned(root)*smoothstep(-.25,.45,root.x-shore);
   if(kind==0||kind==3) tall*=1+.3*stony; else size*=1-stony*step(.12,frac(sin(dot(i.plant.xy,float2(127.1,311.7)))*43758.5)); // most flowers end where the rocks begin; the grass goes on, taller
   float wood=Wood(root); if(kind==0||kind==3) tall*=1-.45*wood; else size*=1-wood*step(.4,frac(sin(dot(i.plant.xy,float2(269.5,183.3)))*43758.5)); // fewer flowers and shorter grass under a tree
   size*=step(.5,tex2Dlod(_Grown,float4((root-_GrownPlace.xy)*_GrownPlace.zw,0,0)).r); // bare ground until then
   float fresh=Path(root); float2 away=0; // the road to the narrator: plants in it go down and rise again, each at its own moment; those beside it lean away
   if(fresh>0){ float own=.45*frac(sin(dot(root,float2(63.7,211.9)))*43758.5), down=smoothstep(own,own+.55,fresh);
    float2 g=float2(Path(root+float2(.08,0))-Path(root-float2(.08,0)),Path(root+float2(0,.08))-Path(root-float2(0,.08)));
    away=-g/max(length(g),.05)*(.45*fresh*(1-down)); tall*=1-.93*down; size*=1-.8*down; }
   float3 axis=i.axis-float3(i.plant.x,0,i.plant.y), o=i.p-i.axis;
   if(_Thin>0){ float turn=.7*frac(sin(dot(root,float2(97.3,183.1)))*43758.5); o*=1-smoothstep(turn,turn+.3,_Thin); } // stem, leaves and petals get finer and finer where they stand, so the shadow fades
   if(kind==1){ float2 t=(_Walk.xy-root)/max(d,.01); o.xz=o.x*float2(-t.y,t.x)-o.z*t; } // open flowers face the visitor
   float3 p=float3(root.x,Ground(root),root.y)+axis*tall*size+o*size;
   p.xz+=away*max(p.y,0); return Put(Sway(p,p.y),0); }
  // Quarter millimetres; an odd count means rock or tree
  float f(M i):SV_Target{ float d=_Lamp.y-i.y.x; clip(d-.05); return (floor(d*2048)*2+(i.y.y>.5))/4096; }
  ENDCG }

 // 1: soft shadow on the ground. R light, G blur radius in metres, B how much of the light is hidden
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Blur;    // x strength, y growth with height above the ground, z widest in metres, w least in metres
  float4 _BlurFar; // blur also grows with distance from the light: x from here, y how fast, z most times wider
  float4 _RockSoft; // least blur of a rock or tree in metres (0 while there are none), how fast it grows with distance, how dark the lower stones are, whether stones lie on top
  float _Strength; // all shadows get paler as the field fades at the end
  float _Leafy;    // 1 while trees stand: they are as sharp as _RockSoft says, however high the leaf, so twigs stay readable
  sampler2D _Upper; // the stones lying on top of the others
  float2 _Grain;   // keeps the sampling pattern lying still on the ground while the view moves
  float2 _Taps;    // samples to find the plant, samples to blur
  float Wider(float away){ return min(exp(_BlurFar.y*max(0,away-_BlurFar.x)),_BlurFar.z); }
  float Occ(sampler2D map,float2 uv){ return tex2Dlod(map,float4(uv,0,0)).r; }
  // x how much of the light is hidden, y blur radius on the map, z how much of it is rock
  float3 Soft(sampler2D map,float2 at,float2 pix,int find,int soft,float dark){
   float2 q=at-_Lamp.xz; float rec=_Lamp.y-Ground(at), perM=_Lamp.y/_Map.z;
   float2 uv=(q*_Lamp.y/rec+_Lamp.xz-_Map.xy)/_Map.z+.5;
   float turn=frac(52.9829189*frac(dot(pix,float2(.06711056,.00583715))))*6.2831853;
   float bias=.01+rec*.002, nearest=max(rec*.1,.05), most=_Blur.z*perM/rec;
   float search=clamp(_Lamp.w*(rec-nearest)/rec*perM/nearest,2*_Map.w,.25);
   search=min(search*_Blur.x*pow(rec-nearest,_Blur.y),most)*Wider(length(q));
   float soft0=min(_RockSoft.x*exp(_RockSoft.y*max(0,length(q)-.9)),.3)*perM/rec; search=max(search,soft0);
   float sum=0,n=0,rock=0;
   [loop] for(int k=0;k<find;k++){ float2 st=Vogel(k,find,turn)*sqrt((k+.5)/find);
    float d=Occ(map,k==0?uv:uv+st*search); if(d<rec-bias){ float w=1/(rec-d+.05); sum+=d*w; n+=w; rock+=w*fmod(floor(d*4096+.5),2); } }
   if(_Leafy>0) [loop] for(int t=0;t<16;t++){ // look closer for thin twigs; ground without any stays exactly as it was
    float d=Occ(map,uv+Vogel(t,16,turn)*max(soft0*1.5,3*_Map.w)); if(d<rec-bias&&fmod(floor(d*4096+.5),2)>.5){ float w=2/(rec-d+.05); sum+=d*w; n+=w; rock+=w; } }
   if(n<=0) return 0;
   float b=sum/n, wide=Wider(length(q)*b/rec), hit=0;
   float radius=min(_Lamp.w*(rec-b)/b*perM/rec*_Blur.x*pow(max(rec-b,.001),_Blur.y),most)*wide;
   radius=max(radius,max(1.5*_Map.w,_Blur.w*wide*perM/rec)); rock=smoothstep(.15,.6,rock/n); radius=_Leafy>0?lerp(radius,max(soft0,1.5*_Map.w),rock):max(radius,soft0*rock);
   [loop] for(int j=0;j<soft;j++) hit+=Occ(map,uv+Vogel(j,soft,turn)*radius)<rec-bias;
   return float3(hit/soft*lerp(1,dark,rock),radius*_Map.z*(1+rock*(_Leafy>0?-.6:1)),rock); } // rocks have long edges, where grain shows: smooth them more
  float4 f(v2f_img i):SV_Target{
   float2 at=FloorAt(i.uv); if(Outside(at)) return float4(1,0,0,0);
   float3 s=Soft(_MainTex,at,i.pos.xy+_Grain,(int)_Taps.x,(int)_Taps.y,_RockSoft.x>0?_RockSoft.z:1);
   if(_RockSoft.w>0){ float3 u=Soft(_Upper,at,(i.pos.xy+_Grain).yx+17,(int)(_Taps.x*.67),(int)(_Taps.y*.75),1); s.x=1-(1-s.x)*(1-u.x); s.y=max(s.y,u.y); } // the stones on top are solid, so they stand out from those under them
   s.x*=_Strength; return float4(1-s.x,s.y,s.x,s.z*_Leafy); }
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
  float4 _Car;     // middle of a passing car on the floor, xy; the way it drives, zw
  float4 _CarSize; // half length, half width, how far it leans per metre of width, width of its soft edge
  float _CarDark;  // 0 while there is none
  // How much of the light the car takes: a slanted block with round corners and wide soft edges
  float CarOver(float2 q){ float2 w=q-_Car.xy; float2 c=float2(dot(w,_Car.zw),dot(w,float2(-_Car.w,_Car.z))); c.x-=c.y*_CarSize.z;
   float soft=_CarSize.w*(1+.35*max(0,length(q-_Lamp.xz)-1)), round=min(.3,_CarSize.y); float2 e=abs(c)-_CarSize.xy+round;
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
   if(_CarDark>0) lit*=1-_CarDark*CarOver(q);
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

 // 4: the road to the narrator, seen from above: slowly opens where it should be and closes everywhere else
 Pass { CGPROGRAM
  #pragma vertex vert_img
  #pragma fragment f
  float4 _Trace[2]; // x, z of both ends of the road
  float4 _TraceSize; // 0 while there is none, half width, how much it may open and close now
  float4 _PathPlace;
  float4 f(v2f_img i):SV_Target{ float2 q=_PathPlace.xy+i.uv/_PathPlace.zw; float c=0, w=_TraceSize.y*(1+.12*sin(4*q.x+2*q.y)+.1*sin(3*q.y-6*q.x));
   if(_TraceSize.x>0){ float2 ab=_Trace[1].xy-_Trace[0].xy,aq=q-_Trace[0].xy; c=1-smoothstep(w*.7,w*1.5,length(aq-ab*saturate(dot(aq,ab)/max(dot(ab,ab),1e-5)))); }
   float was=tex2Dlod(_MainTex,float4(i.uv,0,0)).r; return clamp(c,was-_TraceSize.w,was+_TraceSize.z); }
  ENDCG }
}}
