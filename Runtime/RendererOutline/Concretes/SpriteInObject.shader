Shader "RiseOn/Outline/SpriteInObject" {
    Properties {
        [PerRendererData] _MainTex("Sprite",2D)="white" {}
        _OutlineActive("Outline active",Float)=0
        _OutlineField("Outline field",2D)="black" {}
        _OutlineFieldSize("Outline field size",Vector)=(1,1,1,1)
        _OutlineRanges("Outline ranges",Vector)=(3,10,.05,.2)
        _OutlineRadius("Outline max radius",Float)=1
        _OutlineColor("Outline color",Color)=(1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha Cull Off ZWrite Off
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/OutlineRing.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_OutlineField); SAMPLER(sampler_OutlineField);
            float _OutlineActive,_OutlineRadius;
            float4 _OutlineFieldSize, _OutlineRanges, _OutlineColor;
            float4 _OutlineQuad,_OutlineArtBounds,_OutlineArtUv;
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float2 field:TEXCOORD1; float radius:TEXCOORD2; half4 color:COLOR; };
            Varyings Vert(Attributes input) {
                Varyings output;
                output.uv = input.uv;
                output.field = 0;
                if (_OutlineActive > 0) {
                    float2 center = _OutlineArtBounds.xy + _OutlineArtBounds.zw * 0.5;
                    float2 corner = step(center, input.positionOS.xy);
                    input.positionOS.xy = lerp(_OutlineQuad.xy, _OutlineQuad.zw, corner);
                    output.field = lerp(0.5, _OutlineFieldSize.zw - 0.5, corner) / _OutlineFieldSize.y;
                    float2 artPosition = (input.positionOS.xy - _OutlineArtBounds.xy) / _OutlineArtBounds.zw;
                    output.uv = lerp(_OutlineArtUv.xy, _OutlineArtUv.zw, artPosition);
                }
                output.positionCS = TransformObjectToHClip(input.positionOS);
                float scale=length(GetObjectToWorldMatrix()._m00_m10_m20);
                output.radius=OutlineSpriteRadius(unity_OrthoParams.y,_OutlineRanges,scale*_OutlineFieldSize.x,_OutlineRadius);
                output.color=input.color*unity_SpriteColor; return output;
            }
            float4 Frag(Varyings input):SV_Target {
                half4 art = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                // The field quad can extend past the source rect on a shared texture.
                if (_OutlineActive <= 0) return OutlinePremultiply(art);
                art.a *= all(input.uv >= _OutlineArtUv.xy) && all(input.uv <= _OutlineArtUv.zw);
                float2 texels = input.field * _OutlineFieldSize.y;
                float aa = OutlinePixelWidth(texels);
                float distance = SAMPLE_TEXTURE2D(_OutlineField, sampler_OutlineField, input.field).r;
                half4 ring = _OutlineColor;
                ring.a *= OutlineOuter(distance, input.radius, aa) * OutlineInner(distance, 1, aa);
                return OutlineOver(OutlinePremultiply(art), OutlinePremultiply(ring));
            }
            ENDHLSL
        }
    }
}
