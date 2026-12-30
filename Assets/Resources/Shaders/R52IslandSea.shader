Shader "Round52/IslandSea"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _MaskTex ("Sea Mask (R foam, G shore, B open sea, A land)", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _UseMask ("Use Mask", Float) = 1
        _Feather ("Edge Feather (uv)", Range(0, 0.25)) = 0.035
        _Aspect ("Canvas Aspect", Float) = 1.155
        _FlowSpeed ("Flow Speed", Float) = 1.0
        _RippleStrength ("Ripple Strength", Range(0, 0.5)) = 0.085
        _Glint ("Glint", Range(0, 0.5)) = 0.075
        _FoamShimmer ("Foam Shimmer", Range(0, 1)) = 0.28
        _ShoreShimmer ("Shore Shimmer", Range(0, 1)) = 0.30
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

                // R foam accent, G shore gradient, B open sea, A land; black default mask = no effect
                float maskOn = saturate(_UseMask);
                float wet = 1.0 - saturate(mask.a);
                float openWater = lerp(1.0, saturate(mask.b) * wet, maskOn);
                float shoreline = saturate(mask.g) * wet * maskOn;
                float foam = saturate(mask.r) * wet * maskOn;
                float wetEdge = smoothstep(0.0, 0.22, wet);

                float2 p = float2(uv.x * _Aspect, uv.y);
                float phase = (vnoise(p * 4.6 + 3.1) - 0.5) * 6.2831; // per-region phase

                // slow light patches drifting over painted strokes, open water only
                float2 flow = float2(t * 0.016, -t * 0.010);
                float w1 = fbm(p * 9.0 + flow + phase * 0.3);
                float w2 = fbm(p * 18.0 - flow * 1.3 + 11.3);
                float shade = (w1 - 0.5) * 0.6 + (w2 - 0.5) * 0.4;
                float rip = _RippleStrength * openWater * wetEdge;
                col *= 1.0 + shade * rip * 1.5;
                col += fixed3(0.03, 0.05, 0.07) * saturate(shade * 2.2) * rip;

                // sparse glints slowly appearing and fading, different phase per region
                float2 gp = p * 22.0 + float2(t * 0.05, -t * 0.032);
                float g1 = vnoise(gp + phase);
                float g2 = vnoise(gp * 1.9 + 5.2 - float2(t * 0.02, t * 0.015));
                float twinkle = 0.55 + 0.45 * sin(t * 0.22 + phase * 2.7 + g2 * 5.0);
                float spark = pow(saturate(g1 * 2.2 - 1.62), 3.0) * twinkle;
                col += fixed3(0.92, 0.97, 1.0) * spark * _Glint * openWater;

                // small reciprocating shore waves along the shore gradient, fading into open water
                float env = smoothstep(0.0, 0.30, shoreline) * wetEdge;
                float swA = sin(shoreline * 12.0 - t * 0.55 + phase * 1.6);
                float swB = sin(shoreline * 19.0 + t * 0.36 + phase * 2.4 + 2.1);
                float sw = (swA * 0.62 + swB * 0.38) * env;
                col += fixed3(0.42, 0.58, 0.66) * sw * _ShoreShimmer * 0.28;
                col *= 1.0 + sw * _ShoreShimmer * 0.10;

                // foam flecks breathe slightly
                float fo = vnoise(p * 34.0 + float2(t * 0.10, -t * 0.07) + phase) - 0.5;
                col += fixed3(0.85, 0.93, 0.97) * fo * foam * _FoamShimmer * 0.5;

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
