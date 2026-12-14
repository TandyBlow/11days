Shader "Waterline/Bubble"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Grow ("Grow", Range(0,1)) = 0
        _Burst ("Burst", Range(0,1)) = 0
        _Aspect ("Aspect", Float) = 4
        _Seed ("Seed", Float) = 0
        _Rim ("Rim", Range(0,2)) = 1
        _Fill ("Fill", Range(0,1)) = 0.16

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        _ClipRect ("Clip Rect", Vector) = (-32767,-32767,32767,32767)
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _ClipRect;
            float _Grow;
            float _Burst;
            float _Aspect;
            float _Seed;
            float _Rim;
            float _Fill;
            float _WTime;

            v2f vert (appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            float sdSeg (float2 p, float2 a, float2 b, float r)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h) - r;
            }

            float smin (float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _WTime;
                float g = _Grow;
                float br = _Burst;
                float2 p = (i.texcoord - 0.5) * float2(_Aspect, 1.0);
                float spread = max(0.18, _Aspect * 0.5 - 0.55);

                float xs[5] = { -0.90, -0.45, 0.0, 0.45, 0.90 };
                float ys[5] = { 0.012, -0.014, 0.0, -0.014, 0.012 };
                float rs[5] = { 0.36, 0.41, 0.44, 0.41, 0.36 };

                float d = 1e4;
                float k = lerp(0.01, 0.22, g);
                [unroll]
                for (int n = 0; n < 5; n++)
                {
                    float2 c = float2(lerp(0.0, xs[n] * spread, g), lerp(0.0, ys[n], g));
                    float r = lerp(0.05 + 0.006 * n, rs[n], g);
                    float di = sdSeg(p, c - float2(r * 0.55, 0.0), c + float2(r * 0.55, 0.0), r);
                    d = smin(d, di, k);
                }

                // 两侧的小泡，合拢时并入主体
                [unroll]
                for (int j = 0; j < 3; j++)
                {
                    float side = j < 2 ? -1.0 : 1.0;
                    float2 c = float2(side * spread * (1.10 + 0.10 * j), 0.10 + 0.05 * j);
                    float r = lerp(0.070, 0.045, g);
                    d = smin(d, length(p - c) - r, k * 0.55);
                }

                float ang = atan2(p.y, p.x);
                float wob = sin(ang * 2.0 + _Seed) * 0.030
                          + sin(ang * 5.0 - t * 0.40 + _Seed * 1.3) * 0.018
                          + sin(ang * 9.0 + t * 0.60) * 0.007;
                d += wob * smoothstep(0.05, 0.70, g);
                d -= br * 0.07;

                float vis = smoothstep(0.02, 0.20, g);
                float dirLight = saturate(0.58 + 0.42 * dot(normalize(p + 1e-5), float2(-0.55, 0.83)));
                float rimW = 0.013 + 0.011 * dirLight;
                float glintAlong = 0.72 + 0.28 * sin(p.x * 2.6 + _Seed) * sin(p.x * 4.3 - 0.7);

                float rim = (1.0 - smoothstep(0.0, rimW, abs(d))) * _Rim * vis * (0.55 + 0.45 * dirLight) * glintAlong;
                float rimR = (1.0 - smoothstep(0.0, rimW * 0.9, abs(d + 0.010))) * _Rim * vis * 0.55;
                float rimB = (1.0 - smoothstep(0.0, rimW * 0.9, abs(d - 0.010))) * _Rim * vis * 0.55;
                float innerRim = (1.0 - smoothstep(0.0, 0.110, abs(d))) * 0.30 * vis;
                float body = 1.0 - smoothstep(-0.02, 0.01, d);
                float fill = body * _Fill * vis * (0.55 + 0.45 * dirLight);

                float2 s1 = float2(-spread * 0.52, 0.30);
                float2 s2 = float2(spread * 0.06, 0.34);
                float2 s3 = float2(spread * 0.55, 0.26);
                float2 s4 = float2(0.0, -0.32);
                float2 q1 = (p - s1) / float2(0.26, 0.038);
                float2 q2 = (p - s2) / float2(0.20, 0.032);
                float2 q3 = (p - s3) / float2(0.15, 0.026);
                float2 q4 = (p - s4) / float2(0.42, 0.026);
                float spec = (exp(-dot(q1, q1)) * 0.90 + exp(-dot(q2, q2)) * 0.65
                            + exp(-dot(q3, q3)) * 0.50 + exp(-dot(q4, q4)) * 0.26) * vis;

                float3 col = rim * float3(0.96, 1.0, 1.0)
                           + rimR * float3(1.0, 0.82, 0.90)
                           + rimB * float3(0.78, 0.92, 1.0);
                col += innerRim * float3(0.40, 0.78, 1.0);
                col += body * float3(0.40, 0.72, 0.95) * 0.08 * vis;
                col += fill * float3(0.70, 0.92, 1.0);
                col += spec * float3(1.0, 1.0, 1.0);

                float ring = 0.0;
                if (br > 0.001)
                {
                    ring = (1.0 - smoothstep(0.0, 0.025, abs(length(p) - br * 1.25))) * (1.0 - br);
                    col += ring * float3(0.85, 0.97, 1.0) * 0.8;
                }

                float alpha = saturate(rim * 1.1 + rimR * 0.45 + rimB * 0.45 + innerRim * 0.8
                                     + body * 0.05 * vis + fill + spec + ring * 0.8) * i.color.a;
                float3 rgb = col * i.color.rgb;

                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                return float4(rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
