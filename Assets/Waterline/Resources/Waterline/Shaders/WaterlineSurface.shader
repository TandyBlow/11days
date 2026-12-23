Shader "Waterline/Surface"
{
    Properties
    {
        _Intensity ("Intensity", Range(0,2)) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off Lighting Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _WaterY;
            float _WTime;
            float _Intensity;
            fixed4 _Tint;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = _WTime;
                float x = i.wp.x;
                float lineY = _WaterY
                    + 0.040 * sin(x * 1.3 + t * 0.25)
                    + 0.015 * sin(x * 3.7 - t * 0.45)
                    + 0.006 * sin(x * 7.9 + t * 0.80);
                float d = i.wp.y - lineY;

                float core = exp(-(d * d) / (0.020 * 0.020));
                float inner = exp(-(d * d) / (0.070 * 0.070)) * 0.34;
                float above = exp(-((d - 0.040) * (d - 0.040)) / (0.030 * 0.030)) * 0.12;

                float s1 = sin(x * 13.0 + t * 0.90);
                float s2 = sin(x * 7.7 - t * 0.60 + 1.2);
                float flicker = 0.7 + 0.3 * sin(x * 23.0 + t * 1.7);
                float sparkle = pow(max(0.0, s1 * s2), 6.0) * exp(-(d * d) / (0.030 * 0.030)) * flicker;

                float ripple = 0.0;
                [unroll]
                for (int k = 1; k <= 3; k++)
                {
                    float yy = -0.045 * k - 0.012 * sin(x * (3.0 + k * 0.6) + t * (0.45 + k * 0.17));
                    ripple += exp(-pow((d - yy) / (0.010 + 0.003 * k), 2.0)) * (0.34 / k);
                }

                float foam = pow(max(0.0, sin(x * 2.0 + t * 0.35) * sin(x * 5.1 - t * 0.22)), 3.0)
                           * exp(-pow((d - 0.005) / 0.030, 2.0)) * 0.25;
                float glint = pow(max(0.0, sin(x * 1.7 + t * 0.20) * sin(x * 0.43 - t * 0.13)), 12.0)
                            * exp(-pow((d - 0.060) / 0.040, 2.0)) * 0.45;
                float dark = exp(-pow((d + 0.035) / 0.014, 2.0)) * 0.55;
                float a = saturate(core * 1.0 + inner * 0.55 + above + sparkle * 1.1 + ripple + foam + glint) * _Intensity;
                float lineMod = 0.80 + 0.20 * sin(x * 0.55 + t * 0.11) * sin(x * 1.9 - t * 0.07);
                a *= lineMod;
                a = max(a, dark * 0.55);
                float3 col = lerp(float3(0.68, 0.88, 0.98), float3(1.0, 1.0, 1.0), saturate(core * 1.3));
                col += sparkle * 0.6;
                col = lerp(col, float3(0.06, 0.24, 0.32), saturate(dark));
                col *= _Tint.rgb;
                return float4(col, a);
            }
            ENDCG
        }
    }
}
