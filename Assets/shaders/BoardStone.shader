Shader "Domino/BoardStone"
{
    Properties
    {
        _BaseMap ("Emerald", 2D) = "white" {}
        _BaseColor ("Stone tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Input
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 falloff : TEXCOORD1;
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 falloff : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float3 world : TEXCOORD3;
            };
            Output vert(Input v)
            {
                Output o;
                v.pos.xz += v.falloff.x * (sign(v.pos.xz) * .94 + float2(.18, -.14));
                o.world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.falloff = v.falloff;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                if (i.falloff.y > .5)
                {
                    half t = 1 - saturate(i.falloff.x);
                    return half4(.024, .009, .004, .78 * t*t*t);
                }
                // Mirror a central crop of the stone to omit its decorative border.
                float2 uv = .21 + .58 * abs(frac(i.uv * .5) * 2 - 1);
                half3 stone = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                Light key = GetMainLight();
                half3 n = normalize(i.normal);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half facing = saturate(dot(n, key.direction));
                half sky = saturate(n.y);
                half glint = pow(saturate(dot(n, normalize(key.direction + v))), 48);
                half3 color = stone * _BaseColor.rgb * (.10 + sky * .86 + facing * .18);
                color += half3(.004,.021,.016) * (.35 + sky);
                color += key.color * glint * .06;
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
