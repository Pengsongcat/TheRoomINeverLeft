Shader "TRINL/LightLab/Pool" {
 Properties { _Density("Thickness",2D)="black"{} }
 SubShader{
 Tags { "RenderPipeline"="UniversalPipeline" }
 Pass{
 Tags { "LightMode"="UniversalForwardOnly" }
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Density);
 SAMPLER(sampler_Density);
 CBUFFER_START(UnityPerMaterial)
 float4 _Box,_Pool,_Dir;
 CBUFFER_END
 struct V {float4 clip:SV_POSITION;float3 world:TEXCOORD0;};
 V vert(float3 p:POSITION){
 V o;o.world=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.world);return o;
 }
 half4 frag(V i):SV_Target{
 float2 q=i.world.xz-_Box.xz;
 // Project the floor point into the tilted lamp's local beam coordinates.
 float forward=dot(q,_Dir.xy);
 float lateral=dot(q,_Dir.yx*float2(1,-1));
 float axial=forward*_Pool.x+_Pool.w*_Dir.w;
 float transverse=forward*_Dir.w-_Pool.w*_Pool.x;
 float d=length(float2(lateral,transverse))/(max(axial,.0001)*_Pool.y);
 float edge=1-smoothstep(1-_Pool.z,1,d);
 float incidence=_Pool.w/length(float3(q,_Pool.w));
 float optical=SAMPLE_TEXTURE2D(_Density,sampler_Density,q/_Box.w+.5).r;
 float shade=.089+.911*exp(-108.*optical/incidence);
 float intensity=(1-smoothstep(2.6,3.2,length(q)))*edge*(.95-.2*saturate(d*d))*shade;
 if(_Dir.z>.5){
 float f=dot(q,_Dir.xy),s=abs(dot(q,_Dir.yx*float2(1,-1)));
 float pin=abs(length(q)-.045);
 float arrow=max(abs(s-(.155-f)*.62),max(.095-f,f-.155));
 if(min(pin,arrow)<.009)return half4(1,.45,.12,1);
 }
 return half4(pow(max(intensity,0),2.2).xxx,1);
 }
 ENDHLSL
 }
 }
}
