// R41 v2: high-resolution watercolor meadow/sand/rock as the primary ground, masked to keep the island layout.
Shader "R41/IslandGroundV2"
{
    Properties
    {
        _MainTex ("Island", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MeadowTex ("Meadow", 2D) = "gray" {}
        _MeadowTex2 ("Meadow B", 2D) = "gray" {}
        _SandTex ("Sand", 2D) = "gray" {}
        _RockTex ("Rock", 2D) = "gray" {}
        _RegionMask ("Regions (R meadow G sand B rock)", 2D) = "black" {}
        _LowFreqTex ("Low Frequency Island Color", 2D) = "gray" {}
        _MeadowStrength ("Meadow Strength", Range(0,1)) = 1.0
        _SandStrength ("Sand Strength", Range(0,1)) = 0.85
        _RockStrength ("Rock Strength", Range(0,1)) = 0.95
        _MeadowScale1 ("Meadow Scale 1", Float) = 0.60
        _MeadowScale2 ("Meadow Scale 2", Float) = 0.37
        _SandScale ("Sand Scale", Float) = 0.55
        _RockScale ("Rock Scale", Float) = 0.28
        _RockScale2 ("Rock Scale 2", Float) = 0.47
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

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; fixed4 color : COLOR; };

            sampler2D _MainTex;
            sampler2D _MeadowTex;
            sampler2D _MeadowTex2;
            sampler2D _SandTex;
            sampler2D _RockTex;
            sampler2D _RegionMask;
            sampler2D _LowFreqTex;
            fixed4 _Color;
            float _MeadowStrength;
            float _SandStrength;
            float _RockStrength;
            float _MeadowScale1;
            float _MeadowScale2;
            float _SandScale;
            float _RockScale;
            float _RockScale2;
            float _R41Night;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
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
                fixed4 base = tex2D(_MainTex, i.uv) * i.color * _Color;
                float3 mask = tex2D(_RegionMask, i.uv).rgb;
                float3 low = tex2D(_LowFreqTex, i.uv).rgb;
                float luma = dot(low, float3(0.299, 0.587, 0.114));
                float3 tint = clamp(low / max(luma + 0.08, 0.001) * 0.55 + 0.60, 0.65, 1.25);

                // warp the sampling grid with the island's low-frequency colour so the
                // meadow tiles stop repeating as visible bands
                float2 warp = (low.rg - 0.5) * 0.9;
                float2 wpos = i.world + warp;
                float4 m1 = tex2D(_MeadowTex, Rotate(wpos, 0.22) * _MeadowScale1);
                float4 m2 = tex2D(_MeadowTex2, Rotate(wpos, -0.51) * _MeadowScale2);
                float4 m3 = tex2D(_MeadowTex, Rotate(wpos, 1.37) * _MeadowScale1 * 0.73);
                float3 meadow = (m1.rgb * 0.52 + m2.rgb * 0.26 + m3.rgb * 0.22) * tint;

                float3 sand = tex2D(_SandTex, Rotate(i.world, 0.11) * _SandScale).rgb * lerp(float3(1,1,1), tint, 0.6);
                float3 r1 = tex2D(_RockTex, Rotate(i.world, -0.18) * _RockScale).rgb;
                float3 r2 = tex2D(_RockTex, Rotate(i.world, 0.63) * _RockScale2).rgb;
                float3 rock = (r1 * 0.62 + r2 * 0.38) * lerp(float3(1,1,1), tint, 0.30);

                float3 col = base.rgb;
                col = lerp(col, rock, saturate(mask.b * _RockStrength));
                col = lerp(col, sand, saturate(mask.g * _SandStrength));
                col = lerp(col, meadow, saturate(mask.r * _MeadowStrength));
                col *= lerp(float3(1, 1, 1), float3(1.06, 1.0, 0.94), saturate(_R41Night) * 0.12);
                base.rgb = col;
                return base;
            }
            ENDCG
        }

        // real point lights (lanterns, windows, fire) pooled by R41LocalLights
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            ZWrite Off
            ZTest Always
            Cull Off
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float3 world : TEXCOORD1; SHADOW_COORDS(2) };
            sampler2D _MainTex;
            fixed4 _Color;
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color * _Color;
                UNITY_LIGHT_ATTENUATION(atten, i, i.world);
                float3 light = _LightColor0.rgb * (atten * 0.4);
                light = min(light, float3(0.9, 0.9, 0.9));
                return fixed4(c.rgb * light * c.a, 0);
            }
            ENDCG
        }
    }
    FallBack Off
}
