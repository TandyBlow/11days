// Full-screen stylization: watercolor, toon, ink, grade.
Shader "Hidden/P0Stylize"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "P0Stylize"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _Mode;
            float _Outline;
            float _Paper;
            float _Posterize;
            float _Saturation;
            float _Warmth;

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.pos = GetFullScreenTriangleVertexPosition(input.vertexID);
                o.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return o;
            }

            float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

            float3 Posterize(float3 c, float levels)
            {
                return floor(c * levels + 0.5) / levels;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    v += a * Noise(p);
                    p *= 2.03;
                    a *= 0.5;
                }
                return v;
            }

            float3 Kuwahara(float2 uv)
            {
                float3 result = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float minVar = 1e9;
                [unroll] for (int q = 0; q < 4; q++)
                {
                    float2 dir = 2.0 * float2((q & 1) ? 1.0 : -1.0, (q & 2) ? 1.0 : -1.0);
                    float3 mean = 0, mean2 = 0;
                    [unroll] for (int y = -1; y <= 1; y++)
                    {
                        [unroll] for (int x = -1; x <= 1; x++)
                        {
                            float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex,
                                uv + (dir + float2(x, y)) * _MainTex_TexelSize.xy).rgb;
                            mean += c;
                            mean2 += c * c;
                        }
                    }
                    mean /= 9.0;
                    mean2 /= 9.0;
                    float3 var = abs(mean2 - mean * mean);
                    float v = var.r + var.g + var.b;
                    if (v < minVar) { minVar = v; result = mean; }
                }
                return result;
            }

            float DepthEdge(float2 uv)
            {
                float d0 = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float2 t = _MainTex_TexelSize.xy * 1.5;
                float d1 = LinearEyeDepth(SampleSceneDepth(uv + float2(t.x, 0)), _ZBufferParams);
                float d2 = LinearEyeDepth(SampleSceneDepth(uv - float2(t.x, 0)), _ZBufferParams);
                float d3 = LinearEyeDepth(SampleSceneDepth(uv + float2(0, t.y)), _ZBufferParams);
                float d4 = LinearEyeDepth(SampleSceneDepth(uv - float2(0, t.y)), _ZBufferParams);
                float g = abs(d1 - d0) + abs(d2 - d0) + abs(d3 - d0) + abs(d4 - d0);
                return smoothstep(0.006 * d0, 0.03 * d0, g);
            }

            float LumaEdge(float2 uv)
            {
                float l0 = Luma(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb);
                float2 t = _MainTex_TexelSize.xy * 1.5;
                float l1 = Luma(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(t.x, 0)).rgb);
                float l2 = Luma(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(t.x, 0)).rgb);
                float l3 = Luma(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, t.y)).rgb);
                float l4 = Luma(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(0, t.y)).rgb);
                float g = abs(l1 - l0) + abs(l2 - l0) + abs(l3 - l0) + abs(l4 - l0);
                return smoothstep(0.02, 0.08, g);
            }

            float3 Grade(float3 c)
            {
                float l = Luma(c);
                float3 shadow = float3(0.94, 0.99, 1.07);
                float3 high = float3(1.06, 1.01, 0.93);
                c *= lerp(shadow, high, smoothstep(0.15, 0.8, l));
                c = lerp(Luma(c).xxx, c, _Saturation);
                c *= 1.0 + _Warmth * 0.06;
                return saturate(c);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;

                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    col = Kuwahara(uv);
                    float e = max(DepthEdge(uv), LumaEdge(uv) * 0.7);
                    col *= 1.0 - e * _Outline;
                    col = Grade(col);
                }
                else if (_Mode > 1.5 && _Mode < 2.5)
                {
                    col = Posterize(col, _Posterize);
                    float e = max(DepthEdge(uv), LumaEdge(uv) * 0.8);
                    col *= 1.0 - e * _Outline;
                    col = Grade(col);
                }
                else if (_Mode > 2.5 && _Mode < 3.5)
                {
                    float e = saturate(max(DepthEdge(uv), LumaEdge(uv) * 0.9) * _Outline);
                    col = lerp(col, float3(0.10, 0.09, 0.08), e);
                    col = lerp(col, Posterize(col, _Posterize), 0.45);
                    col = Grade(col);
                }
                else if (_Mode > 3.5)
                {
                    col = Grade(col);
                    float e = max(DepthEdge(uv), LumaEdge(uv) * 0.5);
                    col *= 1.0 - e * _Outline * 0.4;
                }

                float paper = Fbm(uv * float2(220.0, 220.0));
                float fiber = smoothstep(0.72, 0.95, Noise(uv * float2(900.0, 60.0))) * 0.03;
                col *= 1.0 + (paper - 0.5) * _Paper - fiber;
                return float4(saturate(col), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
