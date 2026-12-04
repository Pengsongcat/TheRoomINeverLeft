// Used by FloorSpotLight: draws occluders from the lamp, storing each pixel's distance along the lamp's aim (m).
Shader "Hidden/TRINL/Floor Spot Light Depth"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float3 _FSL_LampPos;
            float3 _FSL_LampFwd;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Frag(Varyings input) : SV_Target
            {
                return dot(input.positionWS - _FSL_LampPos, _FSL_LampFwd);
            }
            ENDHLSL
        }
    }
}
