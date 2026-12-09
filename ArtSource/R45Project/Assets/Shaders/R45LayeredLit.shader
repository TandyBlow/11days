// R45 experiment: three-layer stylized lit shader with mask/layer debug views.
// Not a final solution; used to compare masks, layers and blend modes.
Shader "R45/LayeredLit"
{
    Properties
    {
        [Header(Base Layer)]
        _BaseMap ("Base Color", 2D) = "white" {}
        _BaseNormal ("Base Normal", 2D) = "bump" {}
        _BaseTiling ("Base Tiling", Vector) = (1,1,0,0)

        [Header(Edge Layer)]
        _EdgeMap ("Edge Color", 2D) = "white" {}
        _EdgeNormal ("Edge Normal", 2D) = "bump" {}
        _EdgeTiling ("Edge Tiling", Vector) = (1,1,0,0)

        [Header(Moss Layer)]
        _MossMap ("Moss Color", 2D) = "white" {}
        _MossNormal ("Moss Normal", 2D) = "bump" {}
        _MossTiling ("Moss Tiling", Vector) = (1,1,0,0)

        [Header(Masks)]
        _EdgeMask ("Curvature Convex", 2D) = "black" {}
        _CavityMask ("Curvature Concave", 2D) = "black" {}
        _AOMap ("AO", 2D) = "white" {}
        _NoiseMap ("Triplanar Noise", 2D) = "gray" {}
        _NoiseTiling ("Noise Tiling", Float) = 4

        [Header(Blend)]
        _EdgeAmount ("Edge Amount", Range(0,1)) = 1
        _MossAmount ("Moss Amount", Range(0,1)) = 1
        _MaskThreshold ("Mask Threshold", Range(0,1)) = 0.4
        _MaskContrast ("Mask Contrast", Range(0.1,8)) = 2
        _MossDirection ("Moss World Direction", Vector) = (0,1,0,0)
        _MossUpBias ("Moss Up Bias", Range(0,1)) = 0.7
        _NormalStrength ("Normal Strength", Range(0,2)) = 1
        _BlendMode ("Normal Blend (0 whiteout,1 RNM)", Float) = 0
        _AmbientBoost ("Ambient Boost", Range(0,2)) = 0.35

        [Header(Debug)]
        [Enum(Final,0,Base,1,EdgeWeight,2,MossWeight,3,EdgeMask,4,Cavity,5,AO,6,Noise,7,Normal,8)]
        _DebugView ("Debug View", Float) = 0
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
                float4 _BaseTiling;
                float4 _EdgeMap_ST;
                float4 _EdgeTiling;
                float4 _MossMap_ST;
                float4 _MossTiling;
                float4 _EdgeMask_ST;
                float4 _CavityMask_ST;
                float4 _AOMap_ST;
                float4 _NoiseMap_ST;
                float _NoiseTiling;
                float _EdgeAmount;
                float _MossAmount;
                float _MaskThreshold;
                float _MaskContrast;
                float4 _MossDirection;
                float _MossUpBias;
                float _NormalStrength;
                float _BlendMode;
                float _AmbientBoost;
                float _DebugView;
            CBUFFER_END

            TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BaseNormal); SAMPLER(sampler_BaseNormal);
            TEXTURE2D(_EdgeMap);    SAMPLER(sampler_EdgeMap);
            TEXTURE2D(_EdgeNormal); SAMPLER(sampler_EdgeNormal);
            TEXTURE2D(_MossMap);    SAMPLER(sampler_MossMap);
            TEXTURE2D(_MossNormal); SAMPLER(sampler_MossNormal);
            TEXTURE2D(_EdgeMask);   SAMPLER(sampler_EdgeMask);
            TEXTURE2D(_CavityMask); SAMPLER(sampler_CavityMask);
            TEXTURE2D(_AOMap);      SAMPLER(sampler_AOMap);
            TEXTURE2D(_NoiseMap);   SAMPLER(sampler_NoiseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w);
                o.shadowCoord = GetShadowCoord(p);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.uv = v.uv;
                return o;
            }

            half3 SampleTangentNormal(Texture2D map, SamplerState samp, float2 uv)
            {
                half3 n = UnpackNormal(SAMPLE_TEXTURE2D(map, samp, uv));
                n.xy *= _NormalStrength;
                return n;
            }

            half3 BlendWhiteout(half3 a, half3 b)
            {
                return normalize(half3(a.xy + b.xy, a.z * b.z));
            }

            half3 BlendRNM(half3 a, half3 b)
            {
                return normalize(half3(a.xy + b.xy, a.z));
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 baseUV = i.uv * _BaseTiling.xy + _BaseTiling.zw;
                float2 edgeUV = i.uv * _EdgeTiling.xy + _EdgeTiling.zw;
                float2 mossUV = i.uv * _MossTiling.xy + _MossTiling.zw;

                half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, baseUV).rgb;
                half3 edgeCol = SAMPLE_TEXTURE2D(_EdgeMap, sampler_EdgeMap, edgeUV).rgb;
                half3 mossCol = SAMPLE_TEXTURE2D(_MossMap, sampler_MossMap, mossUV).rgb;

                float edgeMask = SAMPLE_TEXTURE2D(_EdgeMask, sampler_EdgeMask, i.uv).r;
                float cavity = SAMPLE_TEXTURE2D(_CavityMask, sampler_CavityMask, i.uv).r;
                float ao = SAMPLE_TEXTURE2D(_AOMap, sampler_AOMap, i.uv).r;

                // Triplanar noise: world-space breakup, not a layer projection.
                float3 w = pow(abs(normalize(i.normalWS)), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                float nx = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.positionWS.zy * _NoiseTiling).r;
                float ny = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.positionWS.xz * _NoiseTiling).r;
                float nz = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.positionWS.xy * _NoiseTiling).r;
                float noise = nx * w.x + ny * w.y + nz * w.z;

                float edge = saturate((edgeMask - _MaskThreshold) * _MaskContrast) * _EdgeAmount;
                float cavityMask = saturate((cavity - _MaskThreshold) * _MaskContrast);
                float dir = saturate(dot(normalize(i.normalWS), normalize(_MossDirection.xyz)));
                float moss = saturate(cavityMask * lerp(dir, 1.0, 1.0 - _MossUpBias) * noise * _MossAmount);

                half3 albedo = lerp(baseCol, edgeCol, edge);
                albedo = lerp(albedo, mossCol, moss);

                half3 tb = SampleTangentNormal(_BaseNormal, sampler_BaseNormal, baseUV);
                half3 te = SampleTangentNormal(_EdgeNormal, sampler_EdgeNormal, edgeUV);
                half3 tm = SampleTangentNormal(_MossNormal, sampler_MossNormal, mossUV);
                half3 tn = _BlendMode > 0.5 ? BlendRNM(tb, te) : BlendWhiteout(tb, te);
                tn = _BlendMode > 0.5 ? BlendRNM(tn, tm) : BlendWhiteout(tn, tm);

                float3 bitangent = cross(i.normalWS, i.tangentWS.xyz) * i.tangentWS.w;
                half3 normalWS = TransformTangentToWorld(tn, half3x3(i.tangentWS.xyz, bitangent, i.normalWS));

                if (_DebugView > 0.5)
                {
                    if (_DebugView < 1.5) return half4(baseCol, 1);
                    if (_DebugView < 2.5) return half4(edge.xxx, 1);
                    if (_DebugView < 3.5) return half4(moss.xxx, 1);
                    if (_DebugView < 4.5) return half4(edgeMask.xxx, 1);
                    if (_DebugView < 5.5) return half4(cavity.xxx, 1);
                    if (_DebugView < 6.5) return half4(ao.xxx, 1);
                    if (_DebugView < 7.5) return half4(noise.xxx, 1);
                    return half4(normalWS * 0.5 + 0.5, 1);
                }

                Light mainLight = GetMainLight(i.shadowCoord);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half3 ambient = SampleSH(normalWS) * _AmbientBoost;
                half3 lit = albedo * (ambient + mainLight.color * ndl * mainLight.shadowAttenuation);
                lit = MixFog(lit, i.fogFactor);
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
