Shader "Round22/Ocean"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DetailTex ("Painted Water Detail", 2D) = "white" {}
        _DetailStrength ("Detail Strength", Range(0,1)) = 0.30
        _Color ("Tint", Color) = (1,1,1,1)
        _DeepColor ("Deep Color", Color) = (0.34,0.61,0.71,1)
        _MidColor ("Mid Color", Color) = (0.47,0.73,0.79,1)
        _LightColor ("Light Color", Color) = (0.63,0.85,0.86,1)
        _ShallowColor ("Shallow Color", Color) = (0.66,0.85,0.86,1)
        _IslandCenter ("Island Center", Vector) = (2.92,0.69,0,0)
        _ShallowRadius ("Shallow Radius", Float) = 14.0
        _DeepRadius ("Deep Radius", Float) = 32.0
        _ShallowStrength ("Shallow Strength", Range(0,1)) = 0.8
        _WaveScale ("Wave Scale", Float) = 0.85
        _WaveSpeed ("Wave Speed", Float) = 0.16
        _Sparkle ("Sparkle", Range(0,1)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            fixed4 _Color;
            sampler2D _DetailTex;
            float _DetailStrength;
            fixed4 _DeepColor;
            fixed4 _MidColor;
            fixed4 _LightColor;
            fixed4 _ShallowColor;
            float4 _IslandCenter;
            float _ShallowRadius;
            float _DeepRadius;
            float _ShallowStrength;
            float _WaveScale;
            float _WaveSpeed;
            float _Sparkle;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += amp * vnoise(p);
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 wp = i.world.xy;
                float t = _Time.y * _WaveSpeed;
                float2 q = wp * _WaveScale;

                float warp = fbm(q * 0.9 + float2(t * 0.12, -t * 0.08));
                float band = sin(q.y * 3.0 + q.x * 0.55 + warp * 1.9 + t * 1.1);
                float band2 = sin(q.y * 5.7 - q.x * 1.4 + warp * 1.3 - t * 0.9);
                float h = 0.5 + 0.30 * band + 0.13 * band2;
                h += 0.055 * (fbm(q * 2.6 + float2(t * 0.2, t * 0.1)) - 0.5);
                h += 0.13 * (fbm(q * 0.34 + float2(t * 0.05, -t * 0.04)) - 0.5);

                fixed3 col = lerp(_DeepColor.rgb, _MidColor.rgb, smoothstep(0.16, 0.60, h));
                col = lerp(col, _LightColor.rgb, smoothstep(0.60, 0.84, h));

                float crest = smoothstep(0.84, 0.93, h) * (1.0 - smoothstep(0.955, 1.0, h));
                crest *= smoothstep(0.3, 0.7, warp);
                col = lerp(col, _LightColor.rgb * 1.05, crest * 0.65);

                // fine painted ripple lines
                float rip = sin(q.y * 6.5 + q.x * 0.9 + warp * 2.4 + t * 1.7) * 0.55
                          + sin(q.y * 11.0 - q.x * 1.6 + warp * 1.8 - t * 2.2) * 0.45;
                float rippleLine = smoothstep(0.55, 0.78, rip);
                float trough = smoothstep(0.55, 0.78, -rip);
                col = lerp(col, _LightColor.rgb * 1.04, rippleLine * 0.22);
                col = lerp(col, _DeepColor.rgb, trough * 0.10);

                float d = distance(wp, _IslandCenter.xy);
                float shallow = 1.0 - smoothstep(_ShallowRadius * 0.55, _DeepRadius, d);
                col = lerp(col, _ShallowColor.rgb, shallow * _ShallowStrength);

                float sp = vnoise(wp * 5.5 + float2(t * 1.7, -t * 1.2));
                sp = pow(saturate(sp * 1.7 - 1.18), 4.0) * _Sparkle;
                col += sp;

                // painted water texture modulates the procedural base
                fixed3 detail = tex2D(_DetailTex, wp * 0.085 + float2(t * 0.006, -t * 0.004)).rgb;
                fixed lum = dot(detail, fixed3(0.333, 0.333, 0.333));
                col = lerp(col, detail, _DetailStrength * 0.45);
                col *= 0.92 + 0.16 * lum;

                return fixed4(col, 1.0) * i.color;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
