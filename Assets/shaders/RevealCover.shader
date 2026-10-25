
Shader"Custom/GoldenCrackGround"
{
    Properties
    {
        _BaseMap ("Wood Texture", 2D) = "white" {}
        _CrackMask ("Dynamic Crack Mask", 2D) = "black" {}

        _CrackColor ("Golden Edge Color", Color) = (1.0, 0.55, 0.08, 1)
        _DarkColor ("Dark Crack Center", Color) = (0.035, 0.012, 0.004, 1)

        _CrackIntensity ("Gold Intensity", Range(0, 10)) = 4.0
        _GlowStrength ("Glow Strength", Range(0, 10)) = 3.0
        _EdgeWidth ("Golden Edge Width", Range(0.5, 8)) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
Name"ForwardUnlit"

            ZWrite
On
            ZTest
LEqual
            Cull
Back

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_CrackMask);
            SAMPLER(sampler_CrackMask);

            CBUFFER_START(UnityPerMaterial)

float4 _BaseMap_ST;

float4 _CrackColor;
float4 _DarkColor;

float _CrackIntensity;
float _GlowStrength;
float _EdgeWidth;

            CBUFFER_END

struct Attributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
};

Varyings vert(Attributes input)
{
    Varyings output;

    output.positionCS = TransformObjectToHClip(
                    input.positionOS.xyz
                );

    output.uv = input.uv;

    return output;
}

half4 frag(Varyings input) : SV_Target
{
    float2 uv = input.uv;

                // =========================================
                // WOOD TEXTURE
                // =========================================

    half4 wood = SAMPLE_TEXTURE2D(
                    _BaseMap,
                    sampler_BaseMap,
                    TRANSFORM_TEX(uv, _BaseMap)
                );

                // =========================================
                // DYNAMIC CRACK MASK
                // =========================================

    float crack = SAMPLE_TEXTURE2D(
                    _CrackMask,
                    sampler_CrackMask,
                    uv
                ).r;

    crack = saturate(crack);

                // =========================================
                // NEIGHBORING PIXEL OFFSET
                // Current crack texture resolution: 1024
                // =========================================

    float2 offset = float2(
                    1.0 / 1024.0,
                    1.0 / 1024.0
                ) * _EdgeWidth;

                // =========================================
                // SAMPLE NEIGHBORING PIXELS
                // =========================================

    float left = SAMPLE_TEXTURE2D(
                    _CrackMask,
                    sampler_CrackMask,
                    uv + float2(-offset.x, 0)
                ).r;

    float right = SAMPLE_TEXTURE2D(
                    _CrackMask,
                    sampler_CrackMask,
                    uv + float2(offset.x, 0)
                ).r;

    float up = SAMPLE_TEXTURE2D(
                    _CrackMask,
                    sampler_CrackMask,
                    uv + float2(0, offset.y)
                ).r;

    float down = SAMPLE_TEXTURE2D(
                    _CrackMask,
                    sampler_CrackMask,
                    uv + float2(0, -offset.y)
                ).r;

                // =========================================
                // CALCULATE SURROUNDING CRACK PIXELS
                // =========================================

    float surrounding = max(
                    max(left, right),
                    max(up, down)
                );

                // =========================================
                // GOLDEN EDGES
                // =========================================

    float goldenEdge = saturate(
                    surrounding - crack
                );

                // =========================================
                // GOLDEN GLOW
                // =========================================

    float glow =
                    surrounding *
                    (1.0 - crack) *
                    _GlowStrength;

                // =========================================
                // FINAL COLOR
                // =========================================

    float3 finalColor = wood.rgb;

                // Golden illumination around the cracks.
    finalColor +=
                    _CrackColor.rgb *
                    glow *
                    0.25;

                // Bright golden edges.
    finalColor +=
                    _CrackColor.rgb *
                    goldenEdge *
                    _CrackIntensity;

                // Dark fracture center.
    finalColor = lerp(
                    finalColor,
                    _DarkColor.rgb,
                    crack
                );

    return half4(finalColor, 1.0);
}

            ENDHLSL
        }
    }

FallBack Off
}
