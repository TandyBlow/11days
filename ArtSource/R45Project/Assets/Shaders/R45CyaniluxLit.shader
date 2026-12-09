// A0b: hand-written URP 14 pass using Cyanilux's custom-lighting structure.
// Ported from CustomLighting.hlsl (2021.2 branch, MIT, Copyright (c) 2020 Cyanilux).
// Reused calls: GetMainLight, MainLightShadow, SampleSH, MixFog.
Shader "R45/CyaniluxLit"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.62,0.58,0.52,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _RimColor ("Rim Color", Color) = (0.90,0.80,0.60,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 3
        _BandLow ("Band Low", Range(0,1)) = 0.25
        _BandHigh ("Band High", Range(0,1)) = 0.55
        _ShadowFloor ("Shadow Floor", Range(0,1)) = 0.25
        _AmbientBoost ("Ambient Boost", Range(0,2)) = 1
        _DebugView ("Debug View (0 final, 1 band, 2 shadow, 3 ambient, 4 ndl)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Back ZWrite On

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Cutoff;
                float _AlphaClip;
                float4 _RimColor;
                float _RimPower;
                float _BandLow;
                float _BandHigh;
                float _ShadowFloor;
                float _AmbientBoost;
                float _DebugView;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float _R45DebugView; // global capture switch

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 shadowCoord : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = GetVertexNormalInputs(v.normalOS).normalWS;
                o.shadowCoord = GetShadowCoord(p);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                if (_AlphaClip > 0.5) clip(tex.a - _Cutoff);
                half3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight(i.shadowCoord);
                half ndl = dot(n, mainLight.direction);
                half wrap = saturate(ndl * 0.5 + 0.5);
                half band = smoothstep(_BandLow, _BandHigh, ndl);
                half shadowAtten = MainLightShadow(i.shadowCoord, i.positionWS, half4(1, 1, 1, 1), _MainLightOcclusionProbes);
                half3 ambient = SampleSH(n) * _AmbientBoost;
                half3 direct = mainLight.color * lerp(_ShadowFloor, 1.0, band) * shadowAtten;

                half3 viewWS = normalize(_WorldSpaceCameraPos - i.positionWS);
                half rim = pow(1.0 - saturate(dot(n, viewWS)), _RimPower) * band;
                half3 lit = tex.rgb * _BaseColor.rgb * (ambient + direct) + _RimColor.rgb * rim * 0.35;
                lit = MixFog(lit, i.fogFactor);

                if (_R45DebugView > 0.5)
                {
                    if (_R45DebugView < 1.5) return half4(band.xxx, 1);
                    if (_R45DebugView < 2.5) return half4(shadowAtten.xxx, 1);
                    if (_R45DebugView < 3.5) return half4(ambient, 1);
                    if (_R45DebugView < 4.5) return half4(wrap.xxx, 1);
                }
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
