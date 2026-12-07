// R41: multiply the island ground by the real directional-light shadow map.
Shader "R41/GroundShadowMap"
{
    Properties
    {
        _MainTex ("Island", 2D) = "white" {}
        _ShadowColor ("Shadow Color", Color) = (0.38, 0.40, 0.50, 1)
        _Strength ("Strength", Range(0,1)) = 0.42
        _SunStrength ("Sun Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; SHADOW_COORDS(1) };
            sampler2D _MainTex;
            fixed4 _ShadowColor;
            float _Strength;
            float _SunStrength;
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                TRANSFER_SHADOW(o);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float atten = SHADOW_ATTENUATION(i);
                float a = saturate((1.0 - atten) * _Strength * _SunStrength * tex.a);
                float3 src = lerp(float3(1, 1, 1), _ShadowColor.rgb, a);
                return fixed4(src, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
