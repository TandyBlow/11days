Shader "Waterline/Caustics"
{
    Properties
    {
        _Intensity ("Intensity", Range(0,3)) = 0.10
        _RayIntensity ("Ray Intensity", Range(0,1)) = 0.06
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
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
            float _RayIntensity;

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

            // Dave Hoskins tileable water caustic (Shadertoy MdlXz8)
            float caustic(float2 uv, float t)
            {
                float2 p = fmod(uv * 6.2831853, 6.2831853) - 250.0;
                float2 i = p;
                float c = 1.0;
                const float inten = 0.005;
                [unroll]
                for (int n = 0; n < 4; n++)
                {
                    float tt = t * (1.0 - (3.5 / float(n + 1)));
                    i = p + float2(cos(tt - i.x) + sin(tt + i.y), sin(tt - i.y) + cos(tt + i.x));
                    c += 1.0 / length(float2(p.x / (sin(i.x + tt) / inten), p.y / (cos(i.y + tt) / inten)));
                }
                c /= 4.0;
                c = 1.17 - pow(c, 1.4);
                return pow(abs(c), 4.0);
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = _WTime;
                float depth = _WaterY - i.wp.y;
                if (depth < 0.0) discard;

                float depthMask = smoothstep(0.0, 0.15, depth) * (1.0 - smoothstep(1.2, 3.2, depth));
                float2 uv = i.wp.xy * 0.70;
                float c1 = caustic(uv + float2(t * 0.021, t * 0.013), t * 0.55);
                float c2 = caustic(uv * 1.73 - float2(t * 0.017, t * 0.024), t * 0.42 + 3.0);
                float c = saturate(c1 * 0.6 + c2 * 0.4);

                float rays = 0.0;
                [unroll]
                for (int k = 0; k < 3; k++)
                {
                    float ph = i.wp.x * (0.36 + k * 0.11) + i.wp.y * 0.55 + t * (0.045 + k * 0.012) + k * 2.1;
                    rays += smoothstep(0.55, 1.0, sin(ph));
                }
                float rayMask = smoothstep(0.0, 0.25, depth) * (1.0 - smoothstep(3.0, 6.0, depth));

                float3 col = float3(0.55, 0.78, 0.88) * c * depthMask * _Intensity
                           + float3(0.55, 0.78, 0.88) * rays * rayMask * _RayIntensity;
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
