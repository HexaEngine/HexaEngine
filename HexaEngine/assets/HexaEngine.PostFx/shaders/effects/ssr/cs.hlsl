#include "HexaEngine.Core:shaders/camera.hlsl"
#include "HexaEngine.Core:shaders/math.hlsl"

// SSR_QUALITY == -1 Custom
// SSR_QUALITY == 0 Dynamic
// SSR_QUALITY == 1 Low
// SSR_QUALITY == 2 Mid
// SSR_QUALITY == 3 High

#ifndef SSR_QUALITY
#define SSR_QUALITY 2
#endif

cbuffer SSRParams : register(b0)
{
	float intensity;
    float2 dims;
#if SSR_QUALITY == 0
	int SSR_MAX_RAY_COUNT;
	int SSR_RAY_STEPS;
	float SSR_RAY_STEP;
	float SSR_RAY_HIT_THRESHOLD;
	int SSR_SAMPLE_COUNT;
#endif
};

#if SSR_QUALITY == 1
#define SSR_MAX_RAY_COUNT 8
#define SSR_RAY_STEPS 4
#define SSR_RAY_STEP 1.80f
#define SSR_RAY_HIT_THRESHOLD 3.00f
#define SSR_SAMPLE_COUNT 1
#endif

#if SSR_QUALITY == 2
#define SSR_MAX_RAY_COUNT 16
#define SSR_RAY_STEPS 16
#define SSR_RAY_STEP 1.60f
#define SSR_RAY_HIT_THRESHOLD 2.00f
#define SSR_SAMPLE_COUNT 2
#endif

#if SSR_QUALITY == 3
#define SSR_MAX_RAY_COUNT 32
#define SSR_RAY_STEPS 16
#define SSR_RAY_STEP 1.60f
#define SSR_RAY_HIT_THRESHOLD 2.00f
#define SSR_SAMPLE_COUNT 4
#endif

SamplerState pointClampSampler;
SamplerState linearClampSampler;
SamplerState linearBorderSampler;

Texture2D inputTex;
Texture2D<float> depthTex;
Texture2D normalTex;
Texture2D<float> linearDepthTex;
Texture2D velocityBufferTex;
Texture2D temporalBuffer;

RWTexture2D<float4> outputTex;

float hash(uint n)
{
	n = (n << 13U) ^ n;
	n = n * (n * n * 15731U + 789221U) + 1376312589U;
	return float(n & 0x7fffffffU) / float(0x7fffffff);
}

float GetTemporalJitter(uint frameIndex, uint2 pixelCoord)
{
	uint seed = frameIndex + pixelCoord.x * 1973 + pixelCoord.y * 9277;
	return hash(seed);
}

float4 ProjectUVW(float3 uv)
{
    float4 coords = mul(float4(uv, 1.0f), proj);
    coords.xy /= coords.w;
    coords.xy = coords.xy * float2(0.5f, -0.5f) + float2(0.5f, 0.5f);
    return coords;
}

float3 GetVSPos(float3 uv)
{
    float4 coords = ProjectUVW(uv);

    float depth = depthTex.SampleLevel(pointClampSampler, coords.xy, 0);

    return GetPositionVS(coords.xy, depth);
}

// Duff et al. 2017, "Building an Orthonormal Basis, Revisited"
void BuildOrthonormalBasis(float3 n, out float3 t, out float3 b)
{
    float s = n.z >= 0.0f ? 1.0f : -1.0f;
    float a = -1.0f / (s + n.z);
    float c = n.x * n.y * a;
    t = float3(1.0f + s * n.x * n.x * a, s * c, -s * n.x);
    b = float3(c, s + n.y * n.y * a, -n.y);
}

// Heitz 2018, "Sampling the GGX Distribution of Visible Normals"
// Ve and the returned half-vector are expressed in the local frame where the
// macro-surface normal is (0, 0, 1).
float3 SampleGGXVNDF(float3 Ve, float alpha, float u1, float u2)
{
    float3 Vh = normalize(float3(alpha * Ve.x, alpha * Ve.y, Ve.z));

    float lensq = Vh.x * Vh.x + Vh.y * Vh.y;
    float3 T1 = lensq > 0.0f ? float3(-Vh.y, Vh.x, 0.0f) * rsqrt(lensq) : float3(1.0f, 0.0f, 0.0f);
    float3 T2 = cross(Vh, T1);

    float r = sqrt(u1);
    float phi = 2.0f * PI * u2;
    float t1 = r * cos(phi);
    float t2 = r * sin(phi);
    float s = 0.5f * (1.0f + Vh.z);
    t2 = (1.0f - s) * sqrt(max(0.0f, 1.0f - t1 * t1)) + s * t2;

    float3 Nh = t1 * T1 + t2 * T2 + sqrt(max(0.0f, 1.0f - t1 * t1 - t2 * t2)) * Vh;

    return normalize(float3(alpha * Nh.x, alpha * Nh.y, max(0.0f, Nh.z)));
}

float3 SampleGlossyReflection(float3 viewDirVS, float3 normalVS, float roughness, float2 u)
{
    float alpha = max(roughness * roughness, 1e-3f);

    float3 t, b;
    BuildOrthonormalBasis(normalVS, t, b);

    float3 Ve = float3(dot(viewDirVS, t), dot(viewDirVS, b), max(dot(viewDirVS, normalVS), 1e-4f));
    float3 Ne = SampleGGXVNDF(Ve, alpha, u.x, u.y);
    float3 H = Ne.x * t + Ne.y * b + Ne.z * normalVS;

    return reflect(-viewDirVS, H);
}

void GetNeighborhoodBounds(float2 uv, out float3 minC, out float3 maxC)
{
    float2 texelSize = 1.0f / dims;
    float3 c00 = inputTex.SampleLevel(linearClampSampler, uv, 0).rgb;
    float3 c10 = inputTex.SampleLevel(linearClampSampler, uv + float2(texelSize.x, 0), 0).rgb;
    float3 c_10 = inputTex.SampleLevel(linearClampSampler, uv - float2(texelSize.x, 0), 0).rgb;
    float3 c01 = inputTex.SampleLevel(linearClampSampler, uv + float2(0, texelSize.y), 0).rgb;
    float3 c0_1 = inputTex.SampleLevel(linearClampSampler, uv - float2(0, texelSize.y), 0).rgb;

    minC = min(c00, min(min(c10, c_10), min(c01, c0_1)));
    maxC = max(c00, max(max(c10, c_10), max(c01, c0_1)));
}

float4 SSRBinarySearch(float3 vDir, inout float3 vHitCoord)
{
	for (int i = 0; i < SSR_RAY_STEPS; i++)
	{
		// linearize depth here
        float3 fPositionVS = GetVSPos(vHitCoord);
		float fDepthDiff = vHitCoord.z - fPositionVS.z;

		if (fDepthDiff <= 0.0f)
			vHitCoord += vDir;

		vDir *= 0.5f;
		vHitCoord -= vDir;
	}

    float4 coords = ProjectUVW(vHitCoord);
    float depth = depthTex.SampleLevel(pointClampSampler, coords.xy, 0);

	// linearize depth here
    float3 fPositionVS = GetPositionVS(coords.xy, depth);
	float fDepthDiff = vHitCoord.z - fPositionVS.z;

    return float4(coords.xy, depth, abs(fDepthDiff) < SSR_RAY_HIT_THRESHOLD ? 1.0f : 0.0f);
}

float4 SSRRayMarch(float3 vDir, inout float3 vHitCoord, float jitter)
{
	float fDepth;

	for (int i = 0; i < SSR_MAX_RAY_COUNT; i++)
	{
		float stepMultiplier = 1.0f + jitter * 0.5f;
        vHitCoord += vDir * stepMultiplier;

		float4 vProjectedCoord = mul(float4(vHitCoord, 1.0f), proj);
		vProjectedCoord.xy /= vProjectedCoord.w;
		vProjectedCoord.xy = vProjectedCoord.xy * float2(0.5f, -0.5f) + float2(0.5f, 0.5f);

		fDepth = depthTex.SampleLevel(pointClampSampler, vProjectedCoord.xy, 0);

		float3 fPositionVS = GetPositionVS(vProjectedCoord.xy, fDepth);

		float fDepthDiff = vHitCoord.z - fPositionVS.z;

		[branch]
		if (fDepthDiff > 0.0f)
		{
			return SSRBinarySearch(vDir, vHitCoord);
		}
		
        vDir *= SSR_RAY_STEP;
    }

	return float4(0.0f, 0.0f, 0.0f, 0.0f);
}

[numthreads(32, 32, 1)]
void main(uint3 dispatchThreadID : SV_DispatchThreadID)
{
	uint2 pixelCoord = dispatchThreadID.xy;
	
    if (pixelCoord.x >= dims.x || pixelCoord.y >= dims.y)
        return;

    float2 uv = (pixelCoord + 0.5f) / dims;
    float depth = depthTex.SampleLevel(linearClampSampler, uv, 0);

	if (depth == 1)
	{
		outputTex[pixelCoord] = float4(0, 0, 0, 0);
		return;
	}

    float2 velocity = velocityBufferTex.SampleLevel(linearClampSampler, uv, 0).xy;
    float2 prevUV = uv - velocity; // Velocity is already in UV space
    float4 historyReflection = temporalBuffer.SampleLevel(linearClampSampler, prevUV, 0);

	float4 normalRoughness = normalTex.SampleLevel(linearBorderSampler, uv, 0);
	float roughness = normalRoughness.a;

	float3 normal = normalRoughness.rgb;
	normal = 2 * normal - 1.0;
	normal = normalize(mul(normal, (float3x3)view));

	float3 position = GetPositionVS(uv, depth);
	float3 viewDir = normalize(-position);
	float3 mirrorDir = reflect(-viewDir, normal);

	float jitter = GetTemporalJitter(frame, pixelCoord);

	float3 mirrorHitPos = position;
	float4 mirrorCoords = SSRRayMarch(mirrorDir, mirrorHitPos, jitter);
	float2 reflectedVelocity = velocityBufferTex.SampleLevel(linearClampSampler, mirrorCoords.xy, 0).xy;

    float3 reflectionColor = 0.0f;
    [loop]
    for (int s = 0; s < SSR_SAMPLE_COUNT; s++)
    {
        uint seed = frame * 9781u + pixelCoord.x * 131u + pixelCoord.y * 17u + s * 5023u;
        float2 u = float2(hash(seed), hash(seed ^ 0x9E3779B9u));
        float3 reflectDir = SampleGlossyReflection(viewDir, normal, roughness, u);

        float3 hitPos = position;
        float4 vCoords = SSRRayMarch(reflectDir, hitPos, jitter);

        float2 vCoordsEdgeFact = float2(1, 1) - pow(saturate(abs(vCoords.xy - float2(0.5f, 0.5f)) * 2), 8);
        float fScreenEdgeFactor = saturate(min(vCoordsEdgeFact.x, vCoordsEdgeFact.y));
        float reflectionIntensity =
            saturate(
                fScreenEdgeFactor * // screen fade
                saturate(mirrorDir.z) // camera facing fade
                * (vCoords.w) // / 2 + 0.5f) // rayhit binary fade
                );

        float3 sampleColor = reflectionIntensity * inputTex.SampleLevel(linearClampSampler, vCoords.xy, 0).rgb * intensity;

        const float maxSampleLuminance = 8.0f;
        float sampleLuminance = dot(sampleColor, float3(0.2126f, 0.7152f, 0.0722f));
        if (sampleLuminance > maxSampleLuminance)
        {
            sampleColor *= maxSampleLuminance / sampleLuminance;
        }

        reflectionColor += sampleColor;
    }
    reflectionColor /= (float)SSR_SAMPLE_COUNT;

    float historyDepth = depthTex.SampleLevel(linearClampSampler, prevUV, 0);
    // compare linear depth with a distance-relative threshold: raw depth is too compressed at
    // mid/far range for a fixed threshold to catch genuine disocclusion there.
    float linearDepth = GetLinearDepth(depth);
    float depthDiff = abs(linearDepth - GetLinearDepth(historyDepth));

    const float depthThreshold = 0.02f;
    bool depthValid = depthDiff < depthThreshold * linearDepth;

	bool validHistory = all(prevUV > 0.0f) && all(prevUV < 1.0f);

    const float reflectedMotionThreshold = 0.001f;
    bool reflectedContentValid = length(reflectedVelocity) < reflectedMotionThreshold;

    float3 neighborMin, neighborMax;
    GetNeighborhoodBounds(mirrorCoords.xy, neighborMin, neighborMax);
    float3 clampedHistory = clamp(historyReflection.rgb, neighborMin, neighborMax);

    float historyLum = dot(historyReflection.rgb, float3(0.2126f, 0.7152f, 0.0722f));
    float clampedLum = dot(clampedHistory, float3(0.2126f, 0.7152f, 0.0722f));
    bool contentValid = abs(historyLum - clampedLum) < 0.5f * max(historyLum, 1e-3f);

    float maxAccum = lerp(8.0f, 64.0f, roughness);
    float accumCount = (validHistory && depthValid && reflectedContentValid && contentValid) ? min(historyReflection.a + 1.0f, maxAccum) : 1.0f;
    float blendFactor = 1.0f / accumCount;

    float3 finalReflection = lerp(clampedHistory, reflectionColor, blendFactor);

    outputTex[pixelCoord] = float4(finalReflection, accumCount);
}