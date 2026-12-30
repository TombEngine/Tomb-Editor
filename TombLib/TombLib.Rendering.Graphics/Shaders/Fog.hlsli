// The fog of a game, matching SceneFogBlock.cs: the last constants of LevelRenderer.ViewParams.
// Included inside the constant block with FOG_CONSTANTS, and after it for the functions.
#ifdef FOG_CONSTANTS
float3 FogEye;
int FogBulbCount;
float3 FogColor;
int FogDistanceFormula;
float FogStart;
float FogEnd;
int FogBulbFormula;
int FogFaceKind;
// Center and radius, then color and strength of each bulb.
float4 FogBulbs[64];
#undef FOG_CONSTANTS
#else

// The numbers of DistanceFogFormula and FogBulbFormula.
static const int LowersLightByDepth = 1;
static const int FadesByDepth = 2;
static const int FadesByDistanceAndBrightness = 4;
static const int FadesAroundLineOfSight = 1;
static const int AddsAlongLineOfSight = 2;
static const int AddsAlongLineOfSightByBrightness = 3;

// The numbers of FogFaceKind.
static const int NormalFace = 0;
static const int AdditiveFace = 1;
static const int LightFace = 2;
static const int AdditiveLightFace = 3;

bool HasFog()
{
    return FogBulbCount > 0 || FogDistanceFormula != 0;
}

// How much a fog bulb hides of a point. For TR4 the point is pulled back to the distance of the bulb, so that
// what is behind the bulb has its fog. The fog gets thinner with the distance to the line from the eye to the
// center. The game measures the depth, which leaves an edge where the vertices are close together.
float GetFogAroundLineOfSight(float3 position, float4 sphere, float strength)
{
    float3 eyeToPoint = position - FogEye;
    float3 eyeToBulb = sphere.xyz - FogEye;
    float pointDistance = length(eyeToPoint);
    float bulbDistance = max(length(eyeToBulb), 0.001);

    if (pointDistance > bulbDistance)
        eyeToPoint *= bulbDistance / pointDistance;

    float3 bulbToPoint = eyeToPoint - eyeToBulb;
    float3 bulbToEye = eyeToBulb / -bulbDistance;
    float along = dot(bulbToPoint, bulbToEye);

    if (along < -sphere.w)
        return 0.0;

    bulbToPoint -= max(along, 0.0) * bulbToEye;
    return strength * saturate(1.0 - dot(bulbToPoint, bulbToPoint) / (sphere.w * sphere.w));
}

// The length of the line from the eye to a point that is inside a sphere.
float GetLengthInside(float3 position, float4 sphere, bool endless)
{
    float3 eyeToPoint = position - FogEye;
    float pointDistance = max(length(eyeToPoint), 0.001);
    float3 eyeToBulb = sphere.xyz - FogEye;
    float middle = dot(eyeToBulb, eyeToPoint / pointDistance);
    float halfSquared = sphere.w * sphere.w - (dot(eyeToBulb, eyeToBulb) - middle * middle);

    if (halfSquared <= 0.0)
        return 0.0;

    float halfLength = sqrt(halfSquared);
    float end = middle + halfLength;

    if (!endless)
        end = min(end, pointDistance);

    return max(end - max(middle - halfLength, 0.0), 0.0);
}

float GetFogBrightness(float3 color)
{
    return dot(color, float3(0.2126, 0.7152, 0.0722));
}

// The bulbs, as the fog that they add and what they hide.
float4 GetFogOfBulbs(float3 position, bool endless)
{
    float4 fog = 0.0;

    for (int i = 0; i < FogBulbCount; i++)
    {
        float4 sphere = FogBulbs[i * 2];
        float4 bulb = FogBulbs[i * 2 + 1];
        float amount = FogBulbFormula == FadesAroundLineOfSight
            ? GetFogAroundLineOfSight(position, sphere, bulb.w)
            : GetLengthInside(position, sphere, endless) * bulb.w;

        fog += float4(bulb.rgb, 1.0) * amount;
    }

    // Every bulb of TR4 has the same color.
    if (FogBulbFormula == FadesAroundLineOfSight && fog.w > 1.0)
        fog.rgb /= fog.w;

    return saturate(fog);
}

// The color of a face in the fog.
//   texel: the color of the texture
//   light: the light of the face, of which what is above 1.0 is added as a share
//   spareLight: the light above the brightest that the game shows, which a fog that lowers the light takes first
float3 ShadeInFog(float3 texel, float3 light, float spareLight, float3 position, int faceKind)
{
    float4 bulbs = GetFogOfBulbs(position, false);
    bool hidesInBulbs = FogBulbFormula == FadesAroundLineOfSight;
    float hidden = 0.0;
    float lostLight = hidesInBulbs ? 0.0 : bulbs.w;

    if (FogDistanceFormula != 0)
    {
        // The distance straight ahead comes from the matrix, because not every driver gives it with the position on the screen.
        float reached = FogDistanceFormula <= FadesByDepth ? dot(ViewProjection[3], float4(position, 1.0)) : distance(position, FogEye);
        hidden = saturate((reached - FogStart) / max(FogEnd - FogStart, 1.0));

        if (FogDistanceFormula == LowersLightByDepth)
        {
            // Where the fog is complete, it has taken the brightest light, which is 2.0.
            lostLight += max(hidden * 2.0 - spareLight, 0.0);
            hidden = 0.0;
        }
    }

    // A second face with the light above 1.0 loses light after the first one has lost all of it.
    if (faceKind >= LightFace)
        lostLight = max(lostLight - 1.0, 0.0);

    float3 color = texel * max(min(light, 1.0) - lostLight, 0.0) + max(light - 1.0, 0.0) * 0.37;
    bool addsTexture = faceKind == AdditiveFace || faceKind == AdditiveLightFace;

    // A face that adds its texture only loses it in the fog, because what is behind it has the color of the fog
    // already. In Tomb Engine it gets the color too, as far as it is bright.
    if (!hidesInBulbs)
    {
        float share = faceKind == NormalFace || faceKind == AdditiveFace ? 1.0 : 0.0;

        if (addsTexture && FogBulbFormula == AddsAlongLineOfSightByBrightness)
            share = GetFogBrightness(color);

        color += bulbs.rgb * share;
    }

    float distanceShare = faceKind == NormalFace ? 1.0 : 0.0;

    if (addsTexture && FogDistanceFormula == FadesByDistanceAndBrightness)
        distanceShare = GetFogBrightness(color);

    color = lerp(color, FogColor * distanceShare, hidden);

    // TR4 hides what the distance fog has left. Faces that add their texture stay as they are.
    if (hidesInBulbs && !addsTexture)
        color = color * (1.0 - bulbs.w) + (faceKind == NormalFace ? bulbs.rgb : 0.0);

    return color;
}

// The horizon in the fog of the bulbs, which the distance fog does not reach.
float3 ShadeHorizonInFog(float3 texel, float3 position)
{
    float4 bulbs = GetFogOfBulbs(position, true);
    return texel * saturate(1.0 - bulbs.w * 1.4) + bulbs.rgb;
}
#endif
