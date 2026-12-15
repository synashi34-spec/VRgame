#ifndef VRMC_MATERIALS_MTOON_FORWARD_FRAGMENT_INCLUDED
#define VRMC_MATERIALS_MTOON_FORWARD_FRAGMENT_INCLUDED

#include "./vrmc_materials_mtoon_render_pipeline.hlsl"
#include "./vrmc_materials_mtoon_define.hlsl"
#include "./vrmc_materials_mtoon_utility.hlsl"
#include "./vrmc_materials_mtoon_input.hlsl"
#include "./vrmc_materials_mtoon_attribute.hlsl"
#include "./vrmc_materials_mtoon_geometry_uv.hlsl"
#include "./vrmc_materials_mtoon_geometry_alpha.hlsl"
#include "./vrmc_materials_mtoon_geometry_normal.hlsl"
#include "./vrmc_materials_mtoon_lighting_unity.hlsl"
#include "./vrmc_materials_mtoon_lighting_mtoon.hlsl"

float LocalFog_DistanceToSegment(float3 p, float3 a, float3 b)
{
    float3 ab = b - a;
    float lenSq = dot(ab, ab);
    if (lenSq < 0.0001) return distance(p, a);
    float t = saturate(dot(p - a, ab) / lenSq);
    return distance(p, a + t * ab);
}

float GetLocalFocusFogFactor(float3 worldPos)
{
    float dPlayerXZ = distance(worldPos.xz, _PlayerPos.xz);
    float playerReveal = 1.0 - smoothstep(_PlayerClearRadius, _PlayerClearRadius + _PlayerEdgeSoftness, dPlayerXZ);

    float speakerReveal = 0.0;
    if (_SpeakerPos.w > 0.001)
    {
        float dSpeaker = LocalFog_DistanceToSegment(worldPos, _PlayerPos.xyz, _SpeakerPos.xyz);
        speakerReveal = (1.0 - smoothstep(_ClearRadius, _ClearRadius + _EdgeSoftness, dSpeaker)) * _SpeakerPos.w;
    }

    float itemReveal = 0.0;
    if (_ItemPos.w > 0.001)
    {
        float dItem = LocalFog_DistanceToSegment(worldPos, _PlayerPos.xyz, _ItemPos.xyz);
        itemReveal = (1.0 - smoothstep(_ItemClearRadius, _ItemClearRadius + _ItemEdgeSoftness, dItem)) * _ItemPos.w * _ItemMaxReveal;
    }

    float totalReveal = max(playerReveal, max(speakerReveal, itemReveal));
    return (1.0 - totalReveal) * _BaseFogAmount;
}

half4 MToonFragment(const FragmentInput fragmentInput) : SV_Target
{
    if (MToon_IsOutlinePass() && MToon_IsOutlineModeDisabled())
    {
        clip(-1);
    }

    const Varyings input = fragmentInput.varyings;
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // Get MToon UV (with UVAnimation)
    const float2 uv = GetMToonGeometry_Uv(input.uv);

    // Get LitColor with Alpha
    const half4 litColor = MTOON_SAMPLE_TEXTURE2D(_MainTex, uv) * _Color;

    // Alpha Test
    const half alpha = GetMToonGeometry_Alpha(litColor);

    // Get Normal
    const float3 normalWS = GetMToonGeometry_Normal(input, fragmentInput.facing, uv);

    // Get Unity Lighting
    const UnityLighting unityLighting = GetUnityLighting(input, normalWS);

    // Get MToon Lighting
    MToonInput mtoonInput;
    mtoonInput.uv = uv;
    mtoonInput.normalWS = normalWS;
    mtoonInput.viewDirWS = normalize(input.viewDirWS);
    mtoonInput.litColor = litColor.rgb;
    mtoonInput.alpha = alpha;
    half4 col = GetMToonLighting(unityLighting, mtoonInput);

    #if defined(MTOON_URP) && defined(_ADDITIONAL_LIGHTS) && !defined(MTOON_PASS_OUTLINE)
    uint pixelLightCount = GetAdditionalLightsCount();

    #if defined(USE_FORWARD_PLUS)
    InputData inputData = (InputData)0;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.pos);
    inputData.positionWS = input.positionWS;
    LIGHT_LOOP_BEGIN(pixelLightCount)
        UnityLighting additionalUnityLighting = GetAdditionalUnityLighting(input, normalWS, lightIndex);
        col.rgb += GetMToonURPAdditionalLighting(additionalUnityLighting, mtoonInput).rgb;
    LIGHT_LOOP_END
    #else
    for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
    {
        UnityLighting additionalUnityLighting = GetAdditionalUnityLighting(input, normalWS, lightIndex);
        col.rgb += GetMToonURPAdditionalLighting(additionalUnityLighting, mtoonInput).rgb;
    }
    #endif
    #endif

    // Apply Fog
    #ifdef MTOON_URP
    float fogCoord = input.fogFactorAndVertexLight.x;
    col.rgb = MixFog(col.rgb, fogCoord);
    #else
    UNITY_APPLY_FOG(fragmentInput.varyings.fogCoord, col);
    #endif

    // Local Focus Fog（Assets/Shader/LocalFocusFog.shader と同じ計算）
    col.rgb = lerp(col.rgb, _FogColor.rgb, GetLocalFocusFogFactor(input.positionWS));

    return col;
}

#endif