// R41: camera-projected watercolor building with optional normal/AO NPR lighting.
Shader "R41/NprBuilding"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _NormalTex ("Unity Normal", 2D) = "bump" {}
        _AOTex ("AO", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _LightMix ("Light Mix", Range(0,1)) = 0.35
        _AOStrength ("AO Strength", Range(0,1)) = 0.55
        _Desat ("Desaturate", Range(0,0.5)) = 0.08
        _GradeR ("Warm Tint", Color) = (1.02, 0.99, 0.94, 1)
        _Exposure ("Exposure", Range(0.5,1.5)) = 1.0
        _Saturation ("Saturation", Range(0,1.5)) = 1.0
        _Tint2 ("Palette Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest Always
        Cull Back
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            sampler2D _NormalTex;
            sampler2D _AOTex;
            fixed4 _Color;
            fixed4 _GradeR;
            float _LightMix;
            float _AOStrength;
            float _Desat;
            float _Exposure;
            float _Saturation;
            fixed4 _Tint2;
            fixed4 _DayLightTint;
            float _DayLightingOn;
            float4 _R41SunDir;
            float _R41SunStrength;
            fixed4 _R41SunColor;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;

                float4 nt = tex2D(_NormalTex, i.uv);
                float3 n = normalize(nt.xyz * 2.0 - 1.0);
                n = lerp(float3(0, 0, 1), n, step(0.5, nt.a));

                float3 L = normalize(float3(_R41SunDir.x, _R41SunDir.y, 0.65));
                float lam = saturate(dot(n, L));
                float soft = smoothstep(0.02, 0.70, lam);
                float shade = lerp(0.76, 1.06, soft);
                float ao = tex2D(_AOTex, i.uv).r;
                shade *= lerp(1.0, ao, _AOStrength);
                c.rgb *= lerp(1.0, shade, _LightMix * _R41SunStrength);

                float shadowSide = (1.0 - soft) * _LightMix * _R41SunStrength;
                c.rgb *= lerp(float3(1, 1, 1), float3(0.87, 0.91, 1.02), shadowSide * 0.55);
                c.rgb *= lerp(float3(1, 1, 1), _R41SunColor.rgb, soft * _LightMix * 0.14);

                // match the warmer, slightly desaturated R39 sprite palette
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                c.rgb = lerp(float3(lum, lum, lum), c.rgb, _Saturation);
                c.rgb = c.rgb * _Exposure * _Tint2.rgb * _GradeR.rgb;
                c.rgb = lerp(c.rgb, float3(lum, lum, lum), _Desat);
                if (_DayLightingOn > 0.5) c.rgb *= _DayLightTint.rgb;
                c.a = 1.0;
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
