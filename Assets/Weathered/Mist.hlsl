// Mist shared by the weathered look: thicker low down and far away, warm toward the sun.
#ifndef WEATHERED_MIST
#define WEATHERED_MIST
half3 ApplyMist(half3 color, float3 positionWS)
{
    float3 toPoint = positionWS - GetCameraPositionWS();
    float distance = length(toPoint);
    float height = saturate(exp(-max(positionWS.y + 1.0, 0) * 0.10));
    float amount = 1 - exp(-max(distance - 6, 0) * (0.0050 + 0.0085 * height));
    float sun = pow(saturate(dot(toPoint / max(distance, 0.001), _MainLightPosition.xyz)), 5);
    half3 mist = lerp(half3(0.40, 0.43, 0.45), half3(0.86, 0.68, 0.47), sun * 0.8);
    return lerp(color, mist, amount);
}
#endif
