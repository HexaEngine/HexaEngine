Texture2D inputTex;
Texture2D indirectTex;
Texture2D normalTex;

SamplerState linearClampSampler;
SamplerState linearBorderSampler;

struct VertexOut
{
    float4 Pos : SV_Position;
    float2 Tex : TEXCOORD;
};

float4 main(VertexOut input) : SV_Target
{
    float4 sceneColor = inputTex.Sample(linearClampSampler, input.Tex);
    float4 indirectColor = indirectTex.Sample(linearClampSampler, input.Tex);

    float roughness = normalTex.Sample(linearBorderSampler, input.Tex).a;
    float3 finalColor = sceneColor.rgb + indirectColor.rgb * (1.0f - roughness);
    return float4(finalColor, sceneColor.a);
}