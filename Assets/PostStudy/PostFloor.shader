Shader "TRINL/PostStudy/Floor" {
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" }
 Pass {
 Tags {"LightMode"="UniversalForwardOnly"}
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Lamp,_Beam,_Feet,_Base,_Shape,_View,_Optics;
 CBUFFER_END
 struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
 V vert(float3 p:POSITION){
    V o;o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);return o;
 }
 float segment(float2 p,float2 a,float2 b){
    float2 d=b-a;
    return length(p-a-d*saturate(dot(p-a,d)/max(dot(d,d),1e-6)));
 }
 half4 frag(V i):SV_Target{
    float3 ray=i.world-_Lamp.xyz;
    float2 q=i.world.xz-_Base.xz;
    float2 origin=_Lamp.xz-_Base.xz;
    // Squared chord length relative to the nominal cone edge.
    float d2=max(dot(ray,ray),1e-5);
    float3 direction=ray*rsqrt(d2);
    float cosine=saturate(dot(direction,_Beam.xyz));
    float u=max(0,1-cosine)/_View.x;
    float core=exp2(-u*_Optics.x);
    float corona=exp2(-u*2.0);
    float spill=exp2(-u*.64)*smoothstep(0,.3,cosine);
    float profile=.74*core+.21*corona+_Optics.y*spill;
    // Inverse square and incidence on a horizontal floor, then compress highlights.
    float exposure=profile*_Optics.z*saturate(-direction.y)/d2;
    float light=1-exp2(-exposure);
    // Segment from the lamp to the floor intersects an upright rectangular post.
    float2 inv=(step(0,ray.xz)*2-1)/max(abs(ray.xz),1e-6);
    float2 a=(-_Shape.xy-origin)*inv,b=(_Shape.xy-origin)*inv;
    float2 lo=min(a,b),hi=max(a,b);
    float enter=max(max(lo.x,lo.y),1-_Shape.z/(_Lamp.y-_Base.y));
    float leave=min(min(hi.x,hi.y),1);
    float hit=leave-enter;
    float aa=clamp(.5*fwidth(hit),.00001,.01);
    float shadow=smoothstep(-aa,aa,hit);
    float lum=.001+light*(1-.994*shadow);
    float2 grid=abs(frac(q+.5)-.5)/max(fwidth(q),.00001);
    lum=lerp(lum,.58,(1-smoothstep(.2,1.15,min(grid.x,grid.y)))*_View.w*.46);
    float3 rgb=float3(1,.982,.94)*lum;
    if(_View.z>.5){
        float px=max(.004,fwidth(q.x));
        float foot=abs(length(i.world.xz-_Feet.xz)-.053);
        if(foot<px)rgb=float3(.3,.62,.76);
        float baseEdge=abs(max(abs(q.x)-_Shape.x,abs(q.y)-_Shape.y));
        if(baseEdge<px)rgb=float3(.28,.6,.74);
        float2 dir=normalize(_Beam.xz+float2(0,1e-7));
        if(length(ray.xz)<.034 || segment(q,origin,origin+.18*dir)<px)rgb=float3(1,.38,.046);
    }
    return half4(rgb,1);
 }
 ENDHLSL
 }
 }
}
