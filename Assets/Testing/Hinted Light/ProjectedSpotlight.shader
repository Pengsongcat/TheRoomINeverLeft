Shader "TRINL/Projected Spotlight"
{
    Properties
    {
        _Tint ("Color", Color) = (1, 0.82, 0.62, 1)
        _Level ("Intensity", Range(0, 1)) = 1
        _EdgeWidth ("Edge Width", Range(0.01, 1)) = 0.22
        _CenterFalloff ("Center Falloff", Range(0, 1)) = 0
        _EdgeCurve ("Edge Curve", Range(0.3, 3)) = 1
        _SideFalloff ("Side Falloff", Range(-0.8, 0.8)) = 0
        _Breakup ("Light Texture", Range(0, 0.6)) = 0
        _BreakupScale ("Texture Scale", Range(1, 8)) = 2.2
        _Shadow ("Window Shadow Strength", Range(0, 1)) = 0
        _ShadowSoftness ("Shadow Edge Width", Range(0.005, 0.3)) = 0.03
        _ShadowAngle ("Window Angle", Range(-180, 180)) = 20
        _ShadowWidth ("Window Bar Width", Range(0.2, 3)) = 1
        _ShadowX ("Window Offset X", Range(-1, 1)) = -0.12
        _ShadowY ("Window Offset Y", Range(-1, 1)) = 0.1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend One One, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Level;
                half _EdgeWidth;
                half _CenterFalloff;
                half _EdgeCurve;
                half _SideFalloff;
                half _Breakup;
                half _BreakupScale;
                half _Shadow;
                half _ShadowSoftness;
                half _ShadowAngle;
                half _ShadowWidth;
                half _ShadowX;
                half _ShadowY;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.uv * 2 - 1;
                float radius = length(p);
                half beam = 1 - smoothstep(1 - _EdgeWidth, 1, radius);
                beam = pow(beam, _EdgeCurve);
                beam *= lerp(1, saturate(1 - radius) * saturate(1 - radius), _CenterFalloff);
                beam *= 1 - max(0, _SideFalloff * p.x);

                // Broad, irregular variations in brightness stay anchored to the beam.
                float2 textureUV = p * _BreakupScale;
                float breakup = 0.5 + 0.25 * sin(dot(textureUV, float2(3.1, 6.4)))
                                    + 0.17 * sin(dot(textureUV, float2(-7.2, 2.5)) + 1.3)
                                    + 0.08 * sin(dot(textureUV, float2(9.8, 8.1)) + 0.7);
                beam *= 1 - _Breakup * saturate(breakup);

                // A tilted window frame cuts light from this beam only.
                float s, c;
                sincos(radians(_ShadowAngle), s, c);
                float2 window = mul(float2x2(c, -s, s, c), p) - float2(_ShadowX, _ShadowY);
                float2 widths = float2(0.055, 0.045) * _ShadowWidth;
                float bars = min(abs(window.x) - widths.x, abs(window.y) - widths.y);
                float shadow = 1 - smoothstep(-_ShadowSoftness, _ShadowSoftness, bars);
                half level = _Level * beam * (1 - _Shadow * shadow);
                return half4(_Tint.rgb * level, level);
            }
            ENDHLSL
        }
    }
}
