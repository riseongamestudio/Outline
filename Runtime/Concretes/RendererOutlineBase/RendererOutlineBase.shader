// Draws an RendererOutlineBase's outline through its SpriteRenderer, from the field the sprite carries: the ring from the
// silhouette's edge out to the width, in the renderer's color, from the distance in R, over a shadow. A directional
// shadow is the silhouette and outline moved one way: sharp from the distance in R, soft from the blur levels baked in
// G, B and A, one per zoom. A spread one fades out all around from the ring's outer edge, from the distance in R alone.
// Width and the shadow's lengths are interpolated in world units from the orthographic size of the camera drawing it,
// and the levels blended by it, so zooming never needs a new capture. Each shadow is compiled in only under its
// keyword, _SHADOW or _SHADOW_SPREAD, which the component sets while that shadow is on. Keeps SRP Batcher compatibility.
Shader "RiseOn/Outline/RendererOutlineBase"
{
    Properties
    {
        [PerRendererData] _MainTex ("Distance Field", 2D) = "white" {}
        _OutlineViewProjection ("View projection", Float) = 0
        _OutlineOriginWS ("View origin", Vector) = (0,0,0,0)
        _OutlineRightWS ("View right", Vector) = (1,0,0,0)
        _OutlineUpWS ("View up", Vector) = (0,1,0,0)
        _OrthoRange ("Ortho Range", Vector) = (5, 10, 0, 0)
        _WidthRange ("Width Range (world)", Vector) = (0.05, 0.1, 0, 0)
        _TexelSize ("Texel Size (local)", Float) = 1
        _MaxRadius ("Max Radius (texels)", Float) = 1
        _FieldSize ("Field Size (texels)", Float) = 1
        _FrameSize ("Frame Size (texels)", Vector) = (1, 1, 0, 0)
        _ShadowColor ("Shadow Color", Color) = (0, 0, 0, 0)
        _ShadowDirection ("Shadow Direction (world)", Vector) = (0, -1, 0, 0)
        _ShadowDistanceRange ("Shadow Distance Range (world)", Vector) = (0, 0, 0, 0)
        _ShadowSoftnessRange ("Shadow Softness Range (world)", Vector) = (0, 0, 0, 0)
        _ShadowLevels ("Shadow Levels (x: middle zoom, w: field has them)", Vector) = (0, 0, 0, 0)
        _ShadowSpreadRange ("Shadow Spread Range (world)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // Materials are made at run time, so shader_feature would strip the shadow from builds. Without it this is
            // the ring alone, at the ring's cost.
            #pragma multi_compile_local _ _SHADOW _SHADOW_SPREAD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/OutlineRing.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _OrthoRange;
                float _OutlineViewProjection;
                float4 _OutlineOriginWS,_OutlineRightWS,_OutlineUpWS;
                float4 _WidthRange;
                float _TexelSize;
                float _MaxRadius;
                float _FieldSize;
                float4 _FrameSize;
                float4 _ShadowColor;
                float4 _ShadowDirection;
                float4 _ShadowDistanceRange;
                float4 _ShadowSoftnessRange;
                float4 _ShadowLevels;
                float4 _ShadowSpreadRange;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float radius : TEXCOORD1;
                #ifdef _SHADOW
                float2 shadowOffset : TEXCOORD2;
                float3 shadowWeights : TEXCOORD3;
                float2 shadowEdge : TEXCOORD4;
                #endif
                #ifdef _SHADOW_SPREAD
                float spread : TEXCOORD2;
                #endif
                half4 color : COLOR;
            };

            Varyings vert (Attributes input)
            {
                Varyings output;

                // No flipX / flipY: the quad already sits in this object's space, and mirroring it would move it off the group.
                output.positionCS = _OutlineViewProjection > .5
                    ? TransformWorldToHClip(_OutlineOriginWS.xyz + _OutlineRightWS.xyz * input.positionOS.x + _OutlineUpWS.xyz * input.positionOS.y)
                    : TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;

                // The renderer's tint, SpriteRenderer.color, taken the way URP's own sprite shaders take it.
                output.color = input.color * unity_SpriteColor;

                // World width for the camera drawing this, held at the ends of the range, then field texels at
                // this object's current scale; capped so the ring never runs off the capture.
                float worldPerLocal = _OutlineViewProjection > .5 ? 1 : length(GetObjectToWorldMatrix()._m00_m10_m20);

                output.radius = OutlineSpriteRadius(unity_OrthoParams.y, float4(_OrthoRange.xy, _WidthRange.xy), worldPerLocal * _TexelSize, _MaxRadius);

                #if defined(_SHADOW) || defined(_SHADOW_SPREAD)
                float span = _OrthoRange.y - _OrthoRange.x;
                float t = span > 0 ? saturate((unity_OrthoParams.y - _OrthoRange.x) / span) : 0;
                #endif

                #ifdef _SHADOW_SPREAD
                // Field texels the shadow reaches past the ring for this zoom, capped so it never runs off the capture.
                float spread = lerp(_ShadowSpreadRange.x, _ShadowSpreadRange.y, t) / (worldPerLocal * _TexelSize);
                output.spread = min(spread, max(_MaxRadius - output.radius, 0));
                #endif

                #ifdef _SHADOW
                // The shadow falls a world distance for this zoom along a world direction, taken into this object's space
                // so it falls the same way whatever the group's rotation or flip; in field texels.
                float distance = lerp(_ShadowDistanceRange.x, _ShadowDistanceRange.y, t);
                float3 worldOffset=float3(_ShadowDirection.xy * distance,0);
                float2 offset = _OutlineViewProjection > .5
                    ? float2(dot(worldOffset,_OutlineRightWS.xyz),dot(worldOffset,_OutlineUpWS.xyz))
                    : mul((float3x3)GetWorldToObjectMatrix(),worldOffset).xy;
                output.shadowOffset = offset / _TexelSize;

                // The baked levels are three zooms, the near end, the middle in _ShadowLevels.x and the far end; this zoom
                // blends the two around it. A field captured without a shadow (w 0) has a single channel that reads 0 in
                // G and B but 1 in A, so it gets no shadow at all, even if the shadow was turned on while it was in
                // flight.
                float middle = _ShadowLevels.x;
                if (_ShadowLevels.w <= 0)
                {
                    output.shadowWeights = 0;
                    output.shadowEdge = 0;
                    return output;
                }
                float3 weights;
                if (t <= middle)
                {
                    float k = middle > 0 ? t / middle : 1;
                    weights = float3(1 - k, k, 0);
                }
                else
                {
                    float k = middle < 1 ? (t - middle) / (1 - middle) : 1;
                    weights = float3(0, 1 - k, k);
                }

                // The fragment blends edge positions, each level's logit times its blur width, then divides by the blended
                // width; folded into the weights here. The width counts the couple of texels the half resolution adds,
                // so a level of softness 0 still has one.
                float3 levelSoftness = float3(_ShadowSoftnessRange.x, lerp(_ShadowSoftnessRange.x, _ShadowSoftnessRange.y, middle), _ShadowSoftnessRange.y);
                float3 sigma = levelSoftness / (3 * worldPerLocal * _TexelSize);
                float3 spread = sqrt(sigma * sigma + 1) * weights;
                output.shadowWeights = spread / dot(spread, 1);

                // The softness in field texels for this zoom, and how much of the sharp shadow to draw. The blur is baked at
                // half resolution, so its edge is a couple of texels soft whatever the softness; up to a texel the edge is
                // drawn from the distance instead, as the ring's is, and past three texels the blur alone, blended between.
                float softness = lerp(_ShadowSoftnessRange.x, _ShadowSoftnessRange.y, t) / (worldPerLocal * _TexelSize);
                output.shadowEdge = float2(softness, 1 - saturate((softness - 1) / 2));
                #endif
                return output;
            }

            half4 frag (Varyings input) : SV_Target
            {
                // Texels from the nearest silhouette texel center; the silhouette's own edge is half a texel out.
                float d = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).r;

                // Anti-aliasing width from the UV, not fwidth(d): helper pixels past the quad's edge sample stale texels
                // outside this capture and would turn the edge into a faint dotted rim. A distance changes by at most
                // one texel per texel, so texels per screen pixel is the right width.
                float2 texels = input.uv * _FieldSize;
                float aa = OutlinePixelWidth(texels);
                float outer = OutlineOuter(d, input.radius, aa);

                // Inside the silhouette the field is 0 everywhere, so the inner ramp stops at one texel: as wide as a
                // pixel, it would tint the whole silhouette once a pixel covers more than a texel (zoomed out).
                // It sits a texel out, not on the silhouette's edge at half a texel: the mask is binary, so the d = 0.5
                // contour steps from texel to texel, and zoomed in (several pixels a texel) the ring drawn over the art
                // shows those steps and bites into its dark rim. One texel out the Euclidean contour is already smooth
                // and lies past the art's anti-aliased edge, with no gap that shows.
                float inner = OutlineInner(d, 1, aa);

                #if defined(_SHADOW_SPREAD)
                // From the ring's outer edge out to the reach, smooth at both ends; under the ring it is full, so the ring's
                // anti-aliased edge blends into it with no gap.
                float spreadShadow = 1 - smoothstep(0, 1, (d - input.radius - 0.5) / max(input.spread, aa));

                float ringA = outer * inner * input.color.a;
                float shadowA = spreadShadow * inner * _ShadowColor.a * input.color.a * (1 - ringA);
                float alpha = ringA + shadowA;
                half3 rgb = alpha > 0 ? (input.color.rgb * ringA + _ShadowColor.rgb * shadowA) / alpha : 0;
                return half4(rgb, alpha);
                #elif !defined(_SHADOW)
                // A white ring, like a sprite's texture, tinted by the renderer the way every sprite is.
                half4 ring = half4(1, 1, 1, outer * inner);
                return ring * input.color;
                #else
                // The grown silhouette moved by the offset: its edge from the distance there, ramped over the softness or a
                // pixel, and the blurred levels blended for this zoom. Texels outside this capture hold another capture's
                // field, so a sample out there is no shadow at all.
                float2 shadowTexels = texels - input.shadowOffset;
                float2 frameEnd = _FrameSize.xy - 0.5;
                float framed = all(shadowTexels >= 0.5) && all(shadowTexels <= frameEnd) ? 1 : 0;
                float4 shifted = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, shadowTexels / _FieldSize);
                float sharp = saturate((input.radius + 0.5 - shifted.r) / max(aa, input.shadowEdge.x) + 0.5);

                // Two levels blended by coverage show both edges where they were grown or blurred apart, a ramp that
                // widens and narrows as the zoom moves between them. A blurred edge is close to a logistic curve, so its
                // logit is about the distance to the edge over its width: blending those blends where the edge is, and on
                // a straight edge gives close to one blur at the width and softness between. Everywhere it stays between
                // the two levels. Coverage is kept off 0 and 1, where the logit has no end, and the margin taken back after.
                const float MARGIN = 1e-3;
                float3 coverage = clamp(shifted.gba, MARGIN, 1 - MARGIN);
                float logit = dot(log(coverage / (1 - coverage)), input.shadowWeights);
                float blurred = saturate((1 / (1 + exp(-logit)) - MARGIN) / (1 - 2 * MARGIN)) * dot(input.shadowWeights, 1);
                float shadow = lerp(blurred, sharp, input.shadowEdge.y) * framed;

                // The ring, white like a sprite's texture and tinted by the renderer the way every sprite is, over the
                // shadow; neither covers the silhouette, and fading the renderer fades both.
                float ringA = outer * inner * input.color.a;
                float shadowA = shadow * inner * _ShadowColor.a * input.color.a * (1 - ringA);
                float alpha = ringA + shadowA;
                half3 rgb = alpha > 0 ? (input.color.rgb * ringA + _ShadowColor.rgb * shadowA) / alpha : 0;
                return half4(rgb, alpha);
                #endif
            }
            ENDHLSL
        }
    }
}
