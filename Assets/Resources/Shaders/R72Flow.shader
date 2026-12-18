Shader "R72/Flow"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _RevealRadius ("Reveal Radius (mesh units)", Float) = 2
        _Ripple ("Ripple", Float) = 0
        _DimGlow ("Dim Red Glow", Float) = 0
        _AlphaMul ("Alpha Mul", Float) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _RevealRadius, _Ripple, _DimGlow, _AlphaMul;
            float4 _Tint;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 os : TEXCOORD1; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.os = v.vertex.xy;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float d = length(i.os);
                float mask = 1.0 - smoothstep(_RevealRadius - 0.22, _RevealRadius, d);
                float rip = 1.0;
                if (_Ripple > 0.001)
                {
                    float t = _Time.y * 0.9;
                    float r = sin(d * 46.0 - t * 5.0 + c.r * 6.0);
                    rip = 1.0 + 0.10 * _Ripple * r * smoothstep(0.0, 0.35, _RevealRadius - d);
                    c.rgb *= 0.94 + 0.10 * rip;
                    c.a *= 0.92 + 0.08 * rip;
                }
                if (_DimGlow > 0.001)
                {
                    float redness = saturate((c.r - max(c.g, c.b)) * 4.0);
                    float lum = dot(c.rgb, float3(0.3, 0.5, 0.2));
                    float3 dim = float3(lum * 0.42, lum * 0.44, lum * 0.52);
                    c.rgb = lerp(c.rgb, dim, redness * _DimGlow);
                }
                c.rgb *= _Tint.rgb;
                c.a *= mask * _AlphaMul;
                return c;
            }
            ENDCG
        }
    }
}
