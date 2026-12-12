// Stage-only variant of the gouache shader: broad mottling and strata contrast.
Shader "11days/Strata/GouacheArt"
{
    Properties {
        _Pigment ("Linear pigment", Vector) = (1,1,1,1)
        _Cull ("Cull", Float) = 2
        _Meadow ("Meadow", Float) = 0
        _Leaf ("Foliage", Float) = 0
        _Broad ("Broad mottle", Float) = 0
        _Rock ("Rock contrast", Float) = 0
        _Seabed ("Seabed", Float) = 0
        _SeaLevel ("Sea level", Float) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Lambert addshadow noforwardadd
        #pragma target 3.0
        struct Input
        {
            float3 worldPos;
            float4 color : COLOR;
        };
        float4 _Pigment;
        float _Meadow;
        float _Leaf;
        float _Broad;
        float _Rock;
        float _Seabed;
        float _SeaLevel;
        float hash(float2 p)
        {
            float3 a = frac(p.xyx*.1031);
            a += dot(a,a.yzx+33.33);
            return frac((a.x+a.y)*a.z);
        }
        float noise(float2 uv)
        {
            float2 i = floor(uv), f = smoothstep(0,1,frac(uv));
            return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                        lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
        }
        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 p = IN.worldPos;
            if (_Seabed > .5 && p.y < _SeaLevel)
            {
                // Depth shelf: flat pigment keeps facet shading out of the water.
                float d = saturate((_SeaLevel - p.y) / 2.6);
                half3 shelf = lerp(half3(.60,.53,.37), half3(.31,.37,.35), smoothstep(.05,.55,d));
                shelf = lerp(shelf, half3(.13,.18,.19), smoothstep(.55,.95,d));
                float grit = noise(float2(p.x*2.3+p.z*.7, p.z*3.1-p.x*.9))*.5
                           + noise(float2(p.x*7.1-p.z*1.3, p.z*5.7+p.x*2.9))*.5;
                shelf *= .88+.24*grit;
                o.Albedo = shelf;
                o.Emission = shelf*.55;
                o.Alpha = 1;
                return;
            }
            float3 pigment = _Pigment.rgb * IN.color.rgb;
            #ifdef UNITY_COLORSPACE_GAMMA
                pigment = LinearToGammaSpace(pigment);
            #endif
            float2 brush = float2(p.x+.21*p.y, p.z-p.x*.39+p.y*.83);
            float patch = noise(brush*1.82);
            brush += float2(patch, noise(brush*.89+19)) * .38;
            float wave = noise(brush*float2(3,6))-.5;
            wave += noise(float2(brush.x+.73*brush.y,brush.y-.66*brush.x)*float2(12,23))-.5;
            wave += noise(brush*float2(.47,.28))-.5;
            float broad = noise(float2(p.x*.17+p.z*.13, p.z*.21-p.x*.09));
            float strata = noise(float2(p.y*6.3+p.x*.4, p.y*2.1-p.z*.3));
            pigment *= lerp(1, .86+.28*broad, _Broad);
            pigment *= lerp(1, .88+.24*strata, _Rock);
            pigment *= lerp(1,half3(.88,.96,.93),_Meadow);
            wave *= .095+.077*_Meadow;
            pigment *= lerp(half3(.935,.96,1.045),half3(1.07,1.03,.957),smoothstep(.18,.81,patch));
            half damp = smoothstep(.01,.23,p.y);
            o.Albedo = pigment * (1+wave) * lerp(half3(.69,.73,.81),1,damp);
            o.Emission = _Leaf * (pigment*half3(.22,.27,.12) + half3(.045,.06,.022));
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
