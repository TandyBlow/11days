Shader "Round52/IslandSea"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _MaskTex ("Sea Mask (R open, G shore, B foam, A land)", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _UseMask ("Use Mask", Float) = 1
        _Feather ("Edge Feather (uv)", Range(0, 0.25)) = 0.035
        _Aspect ("Canvas Aspect", Float) = 1.155
        _FlowSpeed ("Flow Speed", Float) = 1.0
        _RippleStrength ("Ripple Strength", Range(0, 0.5)) = 0.10
        _Glint ("Glint", Range(0, 0.5)) = 0.10
        _FoamShimmer ("Foam Shimmer", Range(0, 1)) = 0.35
        _ShoreShimmer ("Shore Shimmer", Range(0, 1)) = 0.22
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
            };

            sampler2D _MainTex;
            sampler2D _MaskTex;
            fixed4 _Color;
            float _UseMask;
            float _Feather;
            float _Aspect;
            float _FlowSpeed;
            float _RippleStrength;
            float _Glint;
            float _FoamShimmer;
            float _ShoreShimmer;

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
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * _FlowSpeed;
                fixed3 col = tex2D(_MainTex, uv).rgb;
                fixed4 mask = tex2D(_MaskTex, uv);
                float shore = saturate(mask.g);
                float sea = saturate(mask.r + mask.g * 0.8) * (1.0 - mask.a);
                sea = lerp(1.0, sea, saturate(_UseMask));

                // slow light patches drifting over painted strokes
                float2 p = uv * float2(38.0, 33.0);
                float w1 = fbm(p + float2(t * 0.035, -t * 0.022));
                float w2 = fbm(p * 2.1 + float2(-t * 0.030, t * 0.018) + 13.7);
                float shade = (w1 - 0.5) * 0.6 + (w2 - 0.5) * 0.4;
                float rip = _RippleStrength * sea;
                col *= 1.0 + shade * rip * 1.6;
                col += fixed3(0.03, 0.05, 0.07) * saturate(shade * 2.5) * rip;

                // sparse moving glints in open water
                float sp = vnoise(uv * float2(190.0, 165.0) + float2(t * 0.55, -t * 0.33));
                sp = pow(saturate(sp * 2.4 - 1.75), 2.0);
                col += fixed3(0.95, 0.99, 1.0) * sp * _Glint * sea;

                // foam streaks breathe slightly
                float fo = (vnoise(uv * float2(230.0, 200.0) + float2(t * 0.45, -t * 0.2)) - 0.45);
                col += fo * mask.b * _FoamShimmer * 0.3 * sea;

                // waterline shimmer close to shore
                float band = 0.5 + 0.5 * sin(t * 1.15 + uv.x * 105.0 + uv.y * 140.0 + fbm(uv * 26.0 + t * 0.08) * 5.0);
                band = smoothstep(0.66, 0.96, band) * shore * sea;
                col = lerp(col, fixed3(0.96, 0.99, 1.0), band * _ShoreShimmer * 0.55);

                float d = min(uv.x, 1.0 - uv.x) * _Aspect;
                d = min(d, min(uv.y, 1.0 - uv.y));
                float n = vnoise(uv * float2(34.0, 29.0) + float2(t * 0.02, 0.0));
                float fe = _Feather > 0.0001 ? smoothstep(0.0, _Feather, d + (n - 0.5) * _Feather * 0.5) : 1.0;
                return fixed4(col * i.color.rgb, i.color.a * fe);
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
