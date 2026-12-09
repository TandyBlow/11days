// R45 B: island-ring water (analytic shallows around a shore radius).
Shader "R45/IslandWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.30,0.66,0.66,1)
        _DeepColor ("Deep Color", Color) = (0.06,0.24,0.42,1)
        _FoamColor ("Foam Color", Color) = (0.96,0.98,0.96,1)
        _SpecColor ("Specular Color", Color) = (1,0.98,0.9,1)
        _FresnelColor ("Fresnel Color", Color) = (0.70,0.90,0.95,1)
        _FoamTex ("Foam Noise", 2D) = "gray" {}
        _Alpha ("Alpha", Range(0,1)) = 0.88
        _DepthRange ("Depth Range", Float) = 1.6
        _FoamDistance ("Foam Distance", Float) = 0.35
        _WaveAmp ("Wave Amplitude", Float) = 0.06
        _WaveScale ("Wave Scale", Float) = 1.1
        _WaveSpeed ("Wave Speed", Float) = 0.9
        _Phase ("Phase", Float) = 0
        _SpecPower ("Spec Power", Float) = 40
        _FresnelPower ("Fresnel Power", Float) = 3
        _NoiseTiling ("Noise Tiling", Float) = 0.35
        _WaterY ("Water Height", Float) = 0
        _SeabedY ("Seabed Height", Float) = -1.8
        _IslandCenter ("Island Center XZ", Vector) = (0,0,0,0)
        _ShoreRadius ("Shore Radius", Float) = 9
        _ShelfWidth ("Shelf Width", Float) = 6
        _DebugView ("Debug View (0 final, 1 depth, 2 shallow, 3 foam, 4 normal, 5 spec, 6 shore)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _SpecColor;
                float4 _FresnelColor;
                float _Alpha;
                float _DepthRange;
                float _FoamDistance;
                float _WaveAmp;
                float _WaveScale;
                float _WaveSpeed;
                float _Phase;
                float _SpecPower;
                float _FresnelPower;
                float _NoiseTiling;
                float _WaterY;
                float _SeabedY;
                float4 _IslandCenter;
                float _ShoreRadius;
                float _ShelfWidth;
                float _DebugView;
            CBUFFER_END

            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);
            float _R45DebugView;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD3;
            };

            float WaveHeight(float2 xz)
            {
                float t = _Time.y * _WaveSpeed + _Phase;
                float h = sin(xz.x * _WaveScale + t) * _WaveAmp;
                h += sin(xz.y * _WaveScale * 1.7 + t * 1.3) * _WaveAmp * 0.5;
                h += sin((xz.x + xz.y) * _WaveScale * 0.6 + t * 0.7) * _WaveAmp * 0.3;
                return h;
            }

            float3 WaveNormal(float2 xz)
            {
                float e = 0.2;
                float hx = WaveHeight(xz + float2(e, 0)) - WaveHeight(xz - float2(e, 0));
                float hz = WaveHeight(xz + float2(0, e)) - WaveHeight(xz - float2(0, e));
                return normalize(float3(-hx / (2 * e), 1, -hz / (2 * e)));
            }

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                posWS.y += WaveHeight(posWS.xz);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = WaveNormal(posWS.xz);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // Ring depth: zero at the shore radius, grows outward.
                float r = length(i.positionWS.xz - _IslandCenter.xy);
                float shelf = saturate((r - _ShoreRadius) / max(_ShelfWidth, 1e-3));
                float waterDepth = shelf * max(_WaterY - _SeabedY, 0.01);
                float shallow = saturate(waterDepth / max(_DepthRange, 1e-3));

                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, shallow);
                float foamN = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex,
                    i.positionWS.xz * _NoiseTiling + float2(_Time.y * 0.03 + _Phase, 0)).r;
                float foam = (1.0 - smoothstep(_FoamDistance * 0.3, _FoamDistance, waterDepth)) * foamN;
                col = lerp(col, _FoamColor.rgb, saturate(foam));

                half3 n = normalize(i.normalWS);
                half3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                Light mainLight = GetMainLight();
                half3 h = normalize(mainLight.direction + v);
                half spec = pow(saturate(dot(n, h)), _SpecPower);
                spec = smoothstep(0.35, 0.5, spec);
                col += _SpecColor.rgb * spec * mainLight.color;

                half fres = pow(1.0 - saturate(dot(n, v)), _FresnelPower);
                col = lerp(col, _FresnelColor.rgb, fres * 0.6);
                col = MixFog(col, i.fogFactor);

                if (_R45DebugView > 0.5)
                {
                    if (_R45DebugView < 1.5) return half4(saturate(waterDepth / 2.0).xxx, 1);
                    if (_R45DebugView < 2.5) return half4(shallow.xxx, 1);
                    if (_R45DebugView < 3.5) return half4(saturate(foam).xxx, 1);
                    if (_R45DebugView < 4.5) return half4(n * 0.5 + 0.5, 1);
                    if (_R45DebugView < 5.5) return half4(spec.xxx, 1);
                    if (_R45DebugView < 6.5) return half4(shelf.xxx, 1);
                }
                return half4(col, _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
