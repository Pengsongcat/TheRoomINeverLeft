// Works out the PCSS shadow once per lamp or sun position, in the same layout as the blocker map,
// then smooths the sampling grain. GroundShadowPool only has to read the result.
Shader "Hidden/TRINL/GroundShadow" {
Properties { _MainTex("Input",2D)="white" {} }
SubShader {
 Cull Off ZTest Always ZWrite Off
 CGINCLUDE
 #pragma target 4.5
 #pragma vertex vert_img
 #include "UnityCG.cginc"
 sampler2D _MainTex; float4 _MainTex_TexelSize;
 float4 _Aim;    // sin and cos of the tilt, half width of the map at 1 m, lamp height
 float4 _Light;  // lamp radius, near plane, sun mode, tangent of the sun's radius
 float4 _Fade;   // distance where fading starts, fade length (0 = off)
 float _Width,_Smooth;
 float2 Vogel(int i,int n,float turn){ float r=sqrt((i+.5)/n),a=i*2.39996323+turn; return r*float2(cos(a),sin(a)); }
 float Occluder(float2 uv){ return tex2Dlod(_MainTex,float4(uv,0,0)).r; }
 ENDCG
 // 0: R light that arrives, G blur radius in map units
 Pass { CGPROGRAM
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{
   bool sun=_Light.z>.5; float2 uv=i.uv; float texel=_MainTex_TexelSize.x;
   float receiver=20;
   if(!sun){
    // Where this direction meets the floor. Directions above the horizon never do.
    float t=(uv.y*2-1)*_Aim.z, down=_Aim.y-t*_Aim.x;
    if(down<.02) return float4(1,0,0,1);
    receiver=_Aim.w*((_Aim.x+t*_Aim.y)/down*_Aim.x+_Aim.y);
   }
   float turn=frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))))*6.2831853;
   float bias=sun?.003:.01+receiver*.002, perMetre=.5/_Aim.z;
   float nearest=max(receiver*.1,_Light.y);
   float search=sun?_Light.w*1.5/_Width:_Light.x*(receiver-nearest)/receiver*perMetre/nearest;
   search=clamp(search,2*texel,.25);
   float sum=0,n=0;
   [loop] for(int k=0;k<16;k++){
    // Start at the point itself and crowd the samples towards it, so thin trunks are not stepped over.
    float2 s=Vogel(k,16,turn)*sqrt((k+.5)/16);
    float d=Occluder(k==0?uv:uv+s*search);
    if(d<receiver-bias){sum+=d;n++;}
   }
   [branch] if(n==0) return float4(1,0,0,1);
   float blocker=sum/n;
   float radius=sun?(receiver-blocker)*_Light.w/_Width:_Light.x*(receiver-blocker)/blocker*perMetre/receiver;
   radius=max(radius,1.5*texel);
   float dark=0;
   [loop] for(int j=0;j<48;j++){
    float2 p=uv+Vogel(j,48,turn)*radius; float d=Occluder(p);
    if(d<receiver-bias){
     float keep=1;
     if(!sun && _Fade.y>0){
      // Distance along the floor from the lamp to the object this sample hit.
      float2 a=(p*2-1)*_Aim.z*d;
      keep=exp(-max(0,length(float2(a.x,d*_Aim.x+a.y*_Aim.y))-_Fade.x)/_Fade.y);
     }
     dark+=keep;
    }
   }
   return float4(1-dark/48,radius,0,1);
  }
  ENDCG }
 // 1: smooth the grain, wider where the shadow is already soft
 Pass { CGPROGRAM
  #pragma fragment f
  float4 f(v2f_img i):SV_Target{
   float texel=_MainTex_TexelSize.x, r=tex2Dlod(_MainTex,float4(i.uv,0,0)).g;
   [loop] for(int k=0;k<8;k++) r=max(r,tex2Dlod(_MainTex,float4(i.uv+Vogel(k,8,0)*3*texel,0,0)).g);
   [branch] if(r==0||_Smooth<=0) return tex2Dlod(_MainTex,float4(i.uv,0,0)).r;
   r=max(r*_Smooth,1.5*texel);
   float s=0; [loop] for(int j=0;j<24;j++) s+=tex2Dlod(_MainTex,float4(i.uv+Vogel(j,24,0)*r,0,0)).r;
   return s/24;
  }
  ENDCG }
}}
