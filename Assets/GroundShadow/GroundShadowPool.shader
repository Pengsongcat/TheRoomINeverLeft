Shader "TRINL/GroundShadow/Pool" {
 Properties { _Density("Thickness",2D)="black"{} }
 SubShader{
 Tags { "RenderPipeline"="UniversalPipeline" }
 Pass{
 Tags { "LightMode"="UniversalForwardOnly" }
 HLSLPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Blockers); SAMPLER(sampler_Blockers);
 TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
 TEXTURE2D(_Density);
 SAMPLER(sampler_Density);
 CBUFFER_START(UnityPerMaterial)
 float4 _Box,_Pool,_Dir,_Style,_Feet,_Frame;
 float4 _PCSS,_Optics;
 float4 _Visitor;
 float _LongReach, _MetreGrid, _OnGround;
 CBUFFER_END
 // Adapted from test/binaural-sound-light e487b463, FloorSpotLight.shader.
 #define BLOCKER_SAMPLES 16
 #define FILTER_SAMPLES 48
 // Point i of n on a disc (golden-angle spiral), turned by a per-pixel angle to trade banding for grain.
 float2 Vogel(int i, int n, float turn)
 {
     float r = sqrt((i + .5) / n);
     float a = i * 2.39996323 + turn;
     return r * float2(cos(a), sin(a));
 }

 float Occluder(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Blockers,sampler_Blockers,uv,0).r; }

 // 1 = fully lit, 0 = fully shadowed.
 float Visibility(bool sun, float2 uv, float receiver, float turn)
 {
     float4 shadow = float4(_PCSS.y,_PCSS.z,_PCSS.w,_Optics.z);
     float lamp = shadow.x;
     float texel = shadow.z;
     float bias = .01 + receiver * .002;
     // Metres to depth map uv at a given distance from the lamp.
     float uvPerMetre = .5 / _Optics.x;

     // 1. Blocker search: how far from the lamp are the occluders between this point and the lamp disc?
     // The search assumes occluders no closer to the lamp than 10% of the way (low lamps sit close
     // to the objects), then is capped; a smaller search would cut off the outer penumbra.
     float nearest = max(receiver * .1, shadow.w);
     float search = clamp(lamp * (receiver - nearest) / receiver * uvPerMetre / nearest, 2 * texel, .25);
     // Orthographic extension for the existing global inspection light.
     if(sun){bias=.003;search=clamp(_Optics.y*1.5/_Box.w,2*texel,.25);}
     float blockerSum = 0;
     float blockers = 0;
     [unroll] for (int i = 0; i < BLOCKER_SAMPLES; i++)
     {
         // Start at the point itself and crowd the samples towards it. A wide, even search steps
         // over thin trunks and posts, and each miss leaves a white dot inside their shadow.
         float2 step = Vogel(i, BLOCKER_SAMPLES, turn) * sqrt((i + .5) / BLOCKER_SAMPLES);
         float d = Occluder(i == 0 ? uv : uv + step * search);
         if (d < receiver - bias) { blockerSum += d; blockers += 1; }
     }
     if (blockers == 0) return 1;

     // 2. Penumbra width on the floor grows with the gap between occluder and floor.
     float blocker = blockerSum / blockers;
     float penumbra = lamp * (receiver - blocker) / blocker;
     float radius = max(penumbra * uvPerMetre / receiver, 1.5 * texel);

     if(sun)radius=max((receiver-blocker)*_Optics.y/_Box.w,1.5*texel);
     // 3. Soft comparison over that radius.
     float lit = 0;
     [unroll] for (int j = 0; j < FILTER_SAMPLES; j++)
         lit += Occluder(uv + Vogel(j, FILTER_SAMPLES, turn) * radius) >= receiver - bias;
     return lit / FILTER_SAMPLES;
 }

 struct V {float4 clip:SV_POSITION;float3 world:TEXCOORD0;};
 V vert(float3 p:POSITION){
 V o;o.world=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.world);return o;
 }
 half4 frag(V i):SV_Target{
 float2 q=i.world.xz-_Feet.xz;
 float2 delta=i.world.xz-_Box.xz;
 float2 patchXY=float2(dot(delta,_Frame.xy),dot(delta,_Frame.zw));
 // Project the floor point into the tilted lamp's local beam coordinates.
 float forward=dot(q,_Dir.xy);
 float lateral=dot(q,_Dir.yx*float2(1,-1));
 float axial=forward*_Pool.x+_Pool.w*_Dir.w;
 float transverse=forward*_Dir.w-_Pool.w*_Pool.x;
 float d=length(float2(lateral,transverse))/(max(axial,.0001)*_Pool.y);
 float edge=1-smoothstep(1-_Pool.z,1,d);
 float incidence=_Pool.w/length(float3(q,_Pool.w));
 float shade=1;
 if(_PCSS.x>.5){
    bool sun=_Style.x>2.5;
    float receiver=sun?_Optics.w:axial;
    float2 uv=sun?patchXY/_Box.w+.5:float2(lateral,transverse)/(_Optics.x*max(axial,.0001)*2)+.5;
    if(receiver>_Optics.z && all(uv>=0) && all(uv<=1) && (sun||_Style.x>.5||(_LongReach>.5||(edge>0&&length(q)<3.2)))){
        float lit;
        if(_OnGround>.5)lit=SAMPLE_TEXTURE2D_LOD(_Ground,sampler_Ground,uv,0).r;
        else lit=Visibility(sun,uv,receiver,InterleavedGradientNoise(i.clip.xy,0)*6.2831853);
        shade=lerp(1,lit,_PCSS.z);
    }
 }else{
 float optical=SAMPLE_TEXTURE2D(_Density,sampler_Density,patchXY/_Box.w+.5).r;
 // Preserve small local peaks while compressing the density of heavy masonry and timber.
 float tau=108.*optical/max(.05,_Style.x>1.5?_Style.z:incidence);
 float amount=_Style.x>2.5?1.75*tau/(1.8+tau):_Style.x>1.5?tau:1.32*tau/(.52+tau);
 shade=.089+.911*exp(-amount*_Style.y);
 }
 float intensity=(1-smoothstep(2.6,3.2,length(q)))*edge*(.95-.2*saturate(d*d))*shade;
 if(_LongReach>.5){
    float a=1-saturate(axial/length(float3(q,_Pool.w)));
    float profile=.74*exp2(-a/(1-cos(radians(8.1))))+.21*exp2(-2*a/(1-cos(radians(22.5))));
    float light=1-exp2(-6*profile*incidence/(dot(q,q)+_Pool.w*_Pool.w));
    intensity=pow(.001+light*lerp(.006,1,shade),1./2.2);
 }
 if(_Style.x>.5){
    float fade=smoothstep(.43,.495,max(abs(patchXY.x),abs(patchXY.y))/_Box.w);
    intensity=.965*lerp(shade,1.,fade);
 }
 if(_MetreGrid>.5){
    float2 gridDistance=abs(frac(i.world.xz+.5)-.5)/max(fwidth(i.world.xz),.00001);
    float grid=1-smoothstep(.25,1.25,min(gridDistance.x,gridDistance.y));
    intensity=lerp(intensity,.52,grid*.4);
 }
 if(_Dir.z>.5 && _Style.w<.5){
 q=i.world.xz-_Visitor.xz;
 float f=dot(q,_Dir.xy),s=abs(dot(q,_Dir.yx*float2(1,-1)));
 float pin=abs(length(q)-.045);
 float arrow=max(abs(s-(.155-f)*.62),max(.095-f,f-.155));
 if(min(pin,arrow)<.009)return half4(1,.45,.12,1);
 }
 return half4(pow(max(intensity,0),2.2)*(_LongReach>.5&&_Style.x<.5?float3(1,.982,.94):float3(1,1,1)),1);
 }
 ENDHLSL
 }
 }
}
