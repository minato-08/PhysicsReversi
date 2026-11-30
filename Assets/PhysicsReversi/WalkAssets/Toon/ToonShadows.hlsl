// The sun's shadow, soft in proportion to how far it falls (2026-11-30): crisp where a thing
// touches the table, blurred where it is high above it, the way a real sun's shadow is.
// URP's own filtering blurs every shadow the same, so this reads the shadow map itself:
//   1. Find how far above the point the thing casting the shadow is. Testing the map at a point
//      moved toward the sun by d asks "is the blocker more than d away?"; a few d over a few
//      nearby spots give the distance.
//   2. Average the map over a disc whose size grows with that distance.
// Needs Shadows.hlsl (through Lighting.hlsl) and the _MAIN_LIGHT_SHADOWS keywords.
#ifndef PHYSICS_REVERSI_TOON_SHADOWS
#define PHYSICS_REVERSI_TOON_SHADOWS

// World units. How wide the search for a blocker reaches around the point; how much the blur
// grows per unit of distance to the blocker (the sun's apparent size); the smallest and largest
// blur radius.
#define TOON_SHADOW_SEARCH 0.7
#define TOON_SHADOW_SPREAD 0.09
#define TOON_SHADOW_MIN 0.02
#define TOON_SHADOW_MAX 1.0

half ToonShadowTest(float3 positionWS)
{
    float4 coord = TransformWorldToShadowCoord(positionWS);
    if (BEYOND_SHADOW_FAR(coord)) return 1.0h;
    return SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, coord.xyz);
}

// 1 lit, 0 in full shadow. towardLight: the main light's direction (from the surface to the sun).
half ToonShadow(float3 positionWS, half3 towardLight)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    float3 l = normalize(float3(towardLight));
    float3 e1 = normalize(cross(l, abs(l.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
    float3 e2 = cross(l, e1);

    // 1. The blocker's distance: for each spot around the point, the farthest step toward the
    // sun that is still in shadow.
    const float2 ring[9] = {
        float2(0, 0), float2(1, 0), float2(0.707, 0.707), float2(0, 1), float2(-0.707, 0.707),
        float2(-1, 0), float2(-0.707, -0.707), float2(0, -1), float2(0.707, -0.707) };
    const float steps[5] = { 0.15, 0.5, 1.2, 2.5, 4.5 };
    float found = 0, blocked = 0;
    UNITY_UNROLL
    for (int i = 0; i < 9; i++)
    {
        float3 spot = positionWS + (e1 * ring[i].x + e2 * ring[i].y) * TOON_SHADOW_SEARCH;
        if (ToonShadowTest(spot) > 0.5h) continue;
        float far = 0.05;
        UNITY_UNROLL
        for (int s = 0; s < 5; s++)
            if (ToonShadowTest(spot + l * steps[s]) < 0.5h) far = steps[s];
        found += far; blocked += 1;
    }
    if (blocked < 0.5) return 1.0h;
    float distance = found / blocked;

    // 2. The blur: the map averaged over a disc that widens with the distance.
    float radius = clamp(distance * TOON_SHADOW_SPREAD, TOON_SHADOW_MIN, TOON_SHADOW_MAX);
    const float2 disc[12] = {
        float2(0.00, 0.00), float2(0.53, 0.10), float2(-0.20, 0.50), float2(-0.47, -0.25),
        float2(0.18, -0.51), float2(0.95, 0.27), float2(0.36, 0.92), float2(-0.62, 0.77),
        float2(-0.99, 0.06), float2(-0.66, -0.74), float2(0.08, -0.99), float2(0.79, -0.60) };
    half lit = 0;
    UNITY_UNROLL
    for (int k = 0; k < 12; k++)
        lit += ToonShadowTest(positionWS + (e1 * disc[k].x + e2 * disc[k].y) * radius);
    lit /= 12.0h;

    half strength = GetMainLightShadowParams().x;
    half shadow = lerp(1.0h, lit, strength);
    return lerp(shadow, 1.0h, GetMainLightShadowFade(positionWS));
#else
    return 1.0h;
#endif
}

#endif
