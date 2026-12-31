// Walls and ceiling of the simulated room: plaster painted black, with a slight sheen. A faint light in the room
// (Brightness), strongest in its middle, lets one feel where the walls are; the rest is light
// that bounces up from the floor where the flashlight hits it (Bounce).
Shader "TRINL/Desktop Room"
{
    Properties
    {
        _Brightness("Brightness", Range(0, 1)) = 1
        _Bounce("Light bounced from the floor", Range(0, 10)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Brightness, _Bounce;
            float4 _Spot; // where the flashlight hits the floor: x, z, how far around it to look (metres), 1 if there is one
            CBUFFER_END
            sampler2D _FloorLight; float4 _FloorView; // the lit floor, from Flashlight Shadows

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.local = position;
                o.normal = normal;
                o.world = TransformObjectToWorld(position);
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f *= f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // Height of the plaster in metres: gentle waves from the trowel, then its grain. pixel: size of a pixel on the wall.
            float Plaster(float2 p, float pixel)
            {
                float2 bend = float2(Noise(p * 1.7 + 11), Noise(p * 1.7 + 23)); // so that nothing lines up
                float h = Noise(p * 1.1 + bend) * 0.02 + Noise(p * float2(2.6, 4.1) + bend * 2 + 7) * 0.011;
                h += Noise(p * float2(7, 11) + bend * 3 + 5) * 0.0035 * saturate(1.5 - pixel * 14);
                h += Noise(p * 23 + bend * 5 + 3) * 0.0009 * saturate(1.5 - pixel * 26);
                return h + Noise(p * 55) * 0.0003 * saturate(1.5 - pixel * 110);
            }

            float3 Floor(float2 xz)
            {
                float2 uv = (xz - _FloorView.xy) / (2 * _FloorView.zw) + 0.5;
                if (any(uv < 0) || any(uv > 1)) return 0;
                float2 edge = saturate((2.5 - abs(xz)) / 0.7); // the light fades out towards the edge of the real room
                float3 c = tex2Dlod(_FloorLight, float4(uv, 0, 0)).rgb;
                return c * c * edge.x * edge.y;
            }

            // Every lit piece of floor shines on the wall, less the further and the flatter it does
            float3 Bounced(float3 p, float3 n)
            {
                if (_Spot.w < 0.5) return 0;
                float3 sum = 0;
                float size = _Spot.z / 3; // 6 x 6 pieces
                for (int y = 0; y < 6; y++)
                    for (int x = 0; x < 6; x++)
                    {
                        float2 q = _Spot.xy + (float2(x, y) - 2.5) * size;
                        float3 d = p - float3(q.x, 0, q.y);
                        float far = dot(d, d);
                        sum += Floor(q) * max(0, d.y) * max(0, -dot(n, d)) / (far * (far + 0.15));
                    }
                return sum * size * size / PI;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.local, w = i.world, n = -i.normal;
                bool level = abs(n.y) > 0.5;
                float2 on = level ? w.xz : abs(n.x) > 0.5 ? w.zy : w.xy; // position on this surface, metres
                float3 along = level || abs(n.x) < 0.5 ? float3(1, 0, 0) : float3(0, 0, 1), up = level ? float3(0, 0, 1) : float3(0, 1, 0);
                on += dot(n, float3(17, 5, 31)); // no two walls alike
                float pixel = max(length(ddx(on)), length(ddy(on)));

                // The size of the room and how far this point is from its edges
                float3 metres = TransformObjectToWorldDir(float3(1, 0, 0), false) + TransformObjectToWorldDir(float3(0, 1, 0), false) + TransformObjectToWorldDir(float3(0, 0, 1), false);
                float3 gap = (0.5 - abs(p)) * abs(metres);
                float corner = level ? min(gap.x, gap.z) : max(gap.x, gap.z), h = (p.y + 0.5) * metres.y, top = level ? 9 : gap.y;

                float e = max(0.004, pixel);
                float a = Plaster(on, pixel), b = Plaster(on + float2(e, 0), pixel), c = Plaster(on + float2(0, e), pixel);
                float3 paint = float3(0.07, 0.069, 0.067) * (0.9 + 0.2 * Noise(on * 0.7 + 40)) * (0.96 + 0.08 * Noise(on * 9));

                float board = level ? 0 : 1 - smoothstep(0.1 - pixel, 0.1 + pixel, h); // skirting board
                float3 bumped = normalize(n - (along * (b - a) + up * (c - a)) / e * (1 - board));
                paint = lerp(paint, float3(0.085, 0.083, 0.08), board);
                float lip = level ? 0 : saturate(1 - abs(h - 0.097) / max(0.004, pixel)); // light catches its upper edge ...
                float gapLine = level ? 0 : saturate(1 - abs(h - 0.106) / max(0.006, pixel)); // ... and the gap above it is dark
                paint *= (1 + 0.35 * lip) * (1 - 0.55 * gapLine);

                // Less light finds its way into the corners
                float open = (1 - 0.45 * exp(-corner * 2.2)) * (1 - 0.35 * exp(-top * 2.5));
                if (!level) open *= 1 - 0.4 * exp(-h * 2.2);
                // The faint light comes from the middle of the room, a little above the visitor's head
                float3 middle = TransformObjectToWorld(float3(0, 0.25, 0)) - w;
                float away = dot(middle, middle);
                float slope = saturate(dot(bumped, middle / sqrt(away)));
                float everywhere = open * (0.12 + 0.75 * slope * slope * 26 / (26 + away));

                float3 light = everywhere * _Brightness + Bounced(w, bumped) * _Bounce * (0.6 + 0.4 * open);
                // Even black paint shines a little, most where one looks along the wall
                float facing = saturate(dot(bumped, normalize(_WorldSpaceCameraPos - w)));
                float3 color = light * (paint + 0.035 + 0.22 * pow(1 - facing, 4));
                // A little grain hides the steps between very dark shades
                color = sqrt(max(color, 0)) + (Hash(i.positionCS.xy + 0.5) - 0.5) / 160;
                color = max(color, 0);
                return half4(color * color, 1);
            }
            ENDHLSL
        }
    }
}
