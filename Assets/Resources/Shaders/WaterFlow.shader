Shader "EleventhDay/WaterFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FlowColor ("Flow Color", Color) = (0.78,0.94,1,1)
        _DeepColor ("Deep Color", Color) = (0.12,0.45,0.5,1)
        _Scale ("Noise Scale", Float) = 16
        _Speed ("Flow Speed", Float) = 0.02
        _Intensity ("Intensity", Range(0,1)) = 0.12
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _FlowColor;
            fixed4 _DeepColor;
            float _Scale;
            float _Speed;
            float _Intensity;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise21(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                return noise21(p) * 0.65 + noise21(p * 2.03 + 7.1) * 0.35;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 src = tex2D(_MainTex, i.uv);

                // 只在水色区域叠加流动，避免影响草地/建筑/紫色外圈
                float water = smoothstep(0.035, 0.10, src.b - src.r)
                            * smoothstep(0.0, 0.05, src.g - src.r)
                            * smoothstep(0.55, 0.72, src.b)
                            * src.a;

                float2 p = i.uv * _Scale;
                float t = _Time.y * _Speed;
                float n1 = fbm(p + float2(t, t * 0.55));
                float n2 = fbm(p * 1.7 + float2(-t * 0.7, t * 0.4));
                float flow = saturate(n1 * n2 * 2.2 - 0.25);
                float bands = smoothstep(0.18, 0.55, flow);
                float sheen = pow(saturate(0.5 + 0.5 * sin((i.uv.x * 5.0 + i.uv.y * 9.0) - t * 8.0 + n1 * 5.0)), 8.0);

                float alpha = water * (bands * 0.75 + sheen * 0.25) * _Intensity;
                fixed3 col = lerp(_DeepColor.rgb, _FlowColor.rgb, saturate(0.35 + flow * 0.65 + sheen * 0.2));

                fixed4 outc = fixed4(col, alpha) * i.color;
                return outc;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
