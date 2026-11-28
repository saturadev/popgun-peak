// Popgun Peak backdrop: the inside of a candy-brick tower at dusk, drawn from world position.
Shader "Popgun/Backdrop"
{
    Properties
    {
        _Bottom ("Bottom", Color) = (0.13,0.04,0.20,1)
        _Top ("Top", Color) = (0.36,0.10,0.33,1)
        [HDR] _Lamp ("Lamp", Color) = (1.6,0.75,0.35,1)
        _CamY ("Camera Y", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-100" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Bottom; half4 _Top; half4 _Lamp; float _CamY;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };
            V vert (A i) { V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.wp); return o; }
            float hash (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            half4 frag (V i) : SV_Target
            {
                float2 p = i.wp.xy;
                float g = saturate((p.y - _CamY + 14.0) / 30.0);
                float3 col = lerp(_Bottom.rgb, _Top.rgb, g);
                // the sky changes colour slowly as you climb: dusk violet -> rose -> teal night
                float k = p.y * 0.0045;
                float3 tint = 0.55 + 0.45 * cos(6.2831 * (k + float3(0.02, 0.36, 0.62)));
                col *= lerp(float3(1,1,1), tint * 1.25, 0.45);
                // candy bricks
                float row = floor(p.y / 0.9);
                float2 b = float2(p.x / 1.8 + row * 0.5, p.y / 0.9);
                float2 id = floor(b); float2 f = frac(b);
                float h = hash(id);
                float mortar = step(f.x, 0.05) + step(f.y, 0.08);
                col *= 0.92 + 0.16 * h;
                col = lerp(col, col * 0.55, saturate(mortar));
                // round windows with stars, every 10 m
                float wy = p.y - (floor(p.y / 10.0) * 10.0 + 5.0);
                float2 wc = float2(abs(frac(p.x / 7.0) - 0.5) * 7.0, wy);
                float wr = length(wc);
                float win = smoothstep(1.05, 0.97, wr);
                float3 sky = lerp(float3(0.02,0.02,0.08), float3(0.07,0.05,0.18), saturate(wc.y * 0.4 + 0.5));
                float st = step(0.985, hash(floor(p * 9.0))) * (0.6 + 0.4 * sin(_Time.y * 3.0 + hash(floor(p * 9.0)) * 30.0));
                sky += st * 1.2;
                col = lerp(col, sky, win);
                col += smoothstep(1.22, 1.02, wr) * (1 - win) * _Lamp.rgb * 0.18;
                // warm lamp glow bands
                col += exp(-abs(wy) * 0.9) * _Lamp.rgb * 0.05;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
