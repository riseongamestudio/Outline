#ifndef RISEON_OUTLINE_RING_INCLUDED
#define RISEON_OUTLINE_RING_INCLUDED

float OutlinePixelWidth(float2 texels)
{
    return max(max(length(ddx(texels)), length(ddy(texels))), 1e-4);
}

float OutlineOuter(float distance, float radius, float pixelWidth)
{
    return saturate((radius + 0.5 - distance) / pixelWidth + 0.5);
}

float OutlineInner(float distance, float edge, float pixelWidth)
{
    return saturate((distance - edge) / min(pixelWidth, 1) + 0.5);
}

float OutlineSpriteRadius(float zoom, float4 ranges, float worldPerTexel, float maxRadius)
{
    float span = ranges.y - ranges.x;
    float t = span > 0 ? saturate((zoom - ranges.x) / span) : 0;
    return min(lerp(ranges.z, ranges.w, t) / worldPerTexel, maxRadius);
}

bool OutlineInsideFrame(float2 texels, float2 extent)
{
    return all(texels >= 0.5) && all(texels <= extent - 0.5);
}

float4 OutlinePremultiply(float4 straight)
{
    return float4(straight.rgb * straight.a, straight.a);
}

float4 OutlineOver(float4 front, float4 back)
{
    return front + back * (1 - front.a);
}

#endif
