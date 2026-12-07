// R41: hand-painted island base plus high-frequency watercolor grass detail in world space.
Shader "R41/IslandGround"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _GrassDetail ("Grass Detail", 2D) = "black" {}
        _GrassDetailB ("Grass Detail B", 2D) = "black" {}
        _GrassMask ("Grass Mask", 2D) = "black" {}
        _GroundNoise ("Ground Noise", 2D) = "gray" {}
        _DetailStrength ("Detail Strength", Range(0,1.5)) = 0.8
        _DetailScale1 ("Detail Scale 1", Float) = 0.52
        _DetailScale2 ("Detail Scale 2", Float) = 0.30
        _DetailScale3 ("Detail Scale 3", Float) = 0.72
        _NoiseScale ("Noise Scale", Float) = 0.035
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _GrassDetail;
            sampler2D _GrassDetailB;
            sampler2D _GrassMask;
            sampler2D _GroundNoise;
            fixed4 _Color;
            float _DetailStrength;
            float _DetailScale1;
            float _DetailScale2;
            float _DetailScale3;
            float _NoiseScale;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color;
                return o;
            }

            float2 Rotate(float2 p, float a)
            {
                float c = cos(a), s = sin(a);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 baseCol = tex2D(_MainTex, i.uv) * i.color * _Color;
                float mask = tex2D(_GrassMask, i.uv).r;

                // three rotated octaves break up the tile direction and repetition
                float2 p1 = Rotate(i.world, 0.32) * _DetailScale1;
                float2 p2 = Rotate(i.world, -0.71) * _DetailScale2;
                float2 p3 = Rotate(i.world, 1.37) * _DetailScale3;
                fixed4 d1 = tex2D(_GrassDetail, p1);
                fixed4 d2 = tex2D(_GrassDetail, p2);
                fixed4 d3 = tex2D(_GrassDetailB, p3);

                // low-frequency coverage noise keeps the carpet from looking even
                float patch = tex2D(_GroundNoise, i.world * _NoiseScale).r;
                patch = lerp(0.30, 1.0, smoothstep(0.25, 0.72, patch));
                float a = saturate((d1.a * 0.40 + d2.a * 0.35 + d3.a * 0.80) * mask * patch * _DetailStrength);
                // cover the blurry painted blooms with a little extra blade detail
                float bl = dot(baseCol.rgb, float3(0.299, 0.587, 0.114));
                float sat = max(baseCol.r, max(baseCol.g, baseCol.b)) - min(baseCol.r, min(baseCol.g, baseCol.b));
                a = saturate(a * (1.0 + 0.45 * smoothstep(0.66, 0.92, bl) * (1.0 - saturate(sat * 2.0))));
                float wsum = d1.a + d2.a + d3.a + 1e-4;
                fixed3 detail = (d1.rgb * d1.a + d2.rgb * d2.a + d3.rgb * d3.a) / wsum;
                detail = lerp(detail, baseCol.rgb, 0.22);
                baseCol.rgb = lerp(baseCol.rgb, detail, a);
                return baseCol;
            }
            ENDCG
        }
    }
    FallBack Off
}
