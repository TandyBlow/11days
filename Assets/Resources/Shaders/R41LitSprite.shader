// R41: sprite color unchanged in day, real pooled point lights at night.
Shader "R41/LitSprite"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PaperTex ("Paper", 2D) = "white" {}
        _PaperScale ("Paper Scale", Float) = 5.5
        _PaperStrength ("Paper Strength", Range(0,1)) = 0.16
        _WashStrength ("Wash Strength", Range(0,1)) = 0.08
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        Pass
        {
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float3 world : TEXCOORD1; };
            sampler2D _MainTex;
            sampler2D _PaperTex;
            fixed4 _Color;
            float _PaperScale;
            float _PaperStrength;
            float _WashStrength;
            float _R41Night;
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color * _Color;
                // watercolor paper grain and broad wash in world space, so tiles stop repeating
                float grain = tex2D(_PaperTex, i.world.xy * _PaperScale).r;
                float wash = tex2D(_PaperTex, i.world.xy * 0.55 + 0.31).g;
                c.rgb *= lerp(1.0, grain, _PaperStrength) * lerp(1.0, wash, _WashStrength);
                c.rgb *= lerp(float3(1, 1, 1), float3(1.05, 1.0, 0.95), saturate(_R41Night) * 0.1);
                return c;
            }
            ENDCG
        }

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
                // mask by sprite texel alpha: transparent quad corners must not take light
                fixed4 tex = tex2D(_MainTex, i.uv) * i.color * _Color;
                UNITY_LIGHT_ATTENUATION(atten, i, i.world);
                float3 light = _LightColor0.rgb * (atten * 0.9);
                light = min(light, float3(1.0, 1.0, 1.0));
                float3 add = tex.rgb * light * tex.a;
                return fixed4(add, 0);
            }
            ENDCG
        }
    }
    FallBack Off
}
