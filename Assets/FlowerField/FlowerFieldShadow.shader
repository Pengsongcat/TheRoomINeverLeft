// Draws the plants, trees and stones of FlowerField.cs into the shadow map of FlashlightShadows.cs.
Shader "Hidden/TRINL/FlowerFieldShadow" {
Properties { _MainTex("Input", 2D)="black" {} }
SubShader {
 Cull Off ZTest Always ZWrite Off
 CGINCLUDE
 #pragma target 4.5
 #include "Assets/FlashlightShadows/ShadowCommon.cginc"
 sampler2D _MainTex;
 float4 _Wind;   // xy direction and strength, z time
 ENDCG

 // 0: how far below the light the nearest plant is
 Pass { Blend One One BlendOp Min
  CGPROGRAM
  #pragma vertex v
  #pragma fragment Store
  sampler2D _Bank; float4 _BankPlace; // where ground has turned to rock; corner of that map, one over its size
  sampler2D _Grown; float4 _GrownPlace; // where the field has grown; same as above
  float _Thin; // how far the field has faded at the end, 0 to 1
  float _BankStart; // where the bank starts
  float Turned(float2 root){ return step(.5,tex2Dlod(_Bank,float4((root-_BankPlace.xy)*_BankPlace.zw,0,0)).r); }
  float4 _Trees[10]; // x, z, how far it has grown
  float _TreeGrown; // the same for the tree being drawn, evenly in time
  float Wood(float2 root){ float w=0; for(int i=0;i<10;i++) w=max(w,_Trees[i].z*(1-smoothstep(.45,.8,distance(root,_Trees[i].xy)))); return w; } // 1 close to a tree
  sampler2D _Path; float4 _PathPlace; // how open the road to the narrator is; corner of that map, one over its size
  float _PathOn; // 0 while the road is switched off
  float Path(float2 at){ return _PathOn<=0?0:tex2Dlod(_Path,float4((at-_PathPlace.xy)*_PathPlace.zw,0,0)).r; }
  float2 _Flowers; // distance from the visitor where flowers start to end, and where they are gone
  struct A { float3 p:POSITION; float4 plant:TEXCOORD0; float3 axis:TEXCOORD1; }; // plant: root xz, clear distance, kind; axis: stem point or flower centre this vertex belongs to
  float _Look; // number of the look, from FlashlightShadows.Kind
  float3 Sway(float3 p,float h){ h=max(h,0); float g=.6+.4*sin(.9*p.x+.7*p.z-1.3*_Wind.z);
   float2 s=_Wind.xy*(g*(.55+.45*sin(1.9*_Wind.z-1.6*p.x-1.1*p.z)))+_Wind.yx*.25*sin(3.1*_Wind.z+4*p.x+3*p.z);
   p.xz+=s*h*sqrt(h); return p; }
  ShadowPoint v(A i){
   float2 tile=float2(unity_ObjectToWorld._m03,unity_ObjectToWorld._m23), root=i.plant.xy+tile; float d=distance(root,_Walk.xy);
   int kind=(int)(i.plant.w+.5); // 0 grass, 1 open flowers, 2 rapeseed, 3 grass that only stands farther away, 4 rock, 5 tree
   float size=smoothstep(i.plant.z-.08,i.plant.z+.14,d), tall=1; // plants make room around the visitor
   if(kind==5){ // stems stand still, twigs and leaves move a little; whatever the visitor walks into thins out
    float3 foot=float3(root.x,0,root.y), on=i.axis-foot, o=i.p-i.axis;
    float tip=saturate(length(on)/1.5)*.72; o*=smoothstep(tip,tip+.28,_TreeGrown); // grows from the trunk out to the leaves
    float3 t=foot+float3(0,Ground(root),0)+on+o*smoothstep(.3,.7,distance(i.axis.xz,_Walk.xy));
    return Put(lerp(t,Sway(t,t.y),saturate(length(on.xz)*2-.2)),_Look); }
   if(kind==0) tall=lerp(.62,1,smoothstep(.7,1.1,d));
   else if(kind==3) size*=smoothstep(2.3,2.9,d);
   else size*=1-smoothstep(_Flowers.x,_Flowers.y,d);
   if(kind==1) tall=.36+.12*smoothstep(.75,1.15,d)+.12*smoothstep(1.3,1.7,d);
   if(kind==4){ // rocks do not sway or make room; only on the road to the narrator they sink, each at its own moment, and come back
    float3 k=(i.p-float3(i.axis.x,0,i.axis.z))*Turned(root);
    float own=.45*frac(sin(dot(root,float2(63.7,211.9)))*43758.5), down=smoothstep(own,own+.55,Path(root)); k*=1-down;
    return Put(float3(root.x,Ground(root),root.y)+k,_Look); }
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
   p.xz+=away*max(p.y,0); return Put(Sway(p,p.y),_Look); }
  ENDCG }

 // 1: the road to the narrator, seen from above: slowly opens where it should be and closes everywhere else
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
