Shader "Hidden/RiseOn/Outline/DepthComposite" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass {
            ZWrite Off ZTest Always Cull Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_OutlineSeeds); TEXTURE2D(_OutlineMask); TEXTURE2D(_OutlineTargetDepth); TEXTURE2D(_OutlineSceneDepth);
            SAMPLER(sampler_OutlinePointClamp);
            float4 _OutlineSize, _OutlineStyle, _OutlineColor;
            float _OutlineDepthPacked;
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(uint id:SV_VertexID) {
                Varyings output; output.positionCS=GetFullScreenTriangleVertexPosition(id); output.uv=GetFullScreenTriangleTexCoord(id); return output;
            }
            float Eye(float raw) {
                if (unity_OrthoParams.w>0) {
                    #if UNITY_REVERSED_Z
                    raw=1-raw;
                    #endif
                    return lerp(_ProjectionParams.y,_ProjectionParams.z,raw);
                }
                return LinearEyeDepth(raw,_ZBufferParams);
            }
            float Target(float2 uv) {
                float4 depth=SAMPLE_TEXTURE2D_LOD(_OutlineTargetDepth,sampler_OutlinePointClamp,uv,0);
                return Eye(_OutlineDepthPacked>.5 ? dot(depth,float4(1,1.0/255,1.0/65025,1.0/16581375)) : depth.r);
            }
            float Coverage(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_OutlineMask,sampler_OutlinePointClamp,uv,0).r; }
            float Scene(float2 uv) { return Eye(SAMPLE_TEXTURE2D_LOD(_OutlineSceneDepth,sampler_OutlinePointClamp,uv,0).r); }
            float4 Frag(Varyings input):SV_Target {
                if (Coverage(input.uv)>.5) return 0;
                float radius=_OutlineStyle.x;
                float destination=Scene(input.uv)+_OutlineStyle.y;
                float alpha=0;
                if (_OutlineStyle.w>.5) {
                    float2 q=SAMPLE_TEXTURE2D_LOD(_OutlineSeeds,sampler_OutlinePointClamp,input.uv,0).rg;
                    if (q.x<0) return 0;
                    float distance=length((q-input.uv)*_OutlineSize.xy);
                    float seed=Target(q);
                    if (_OutlineStyle.z<.5 && (seed>destination || seed>Scene(q)+_OutlineStyle.y)) return 0;
                    return float4(_OutlineColor.rgb,_OutlineColor.a*saturate(radius+.5-distance));
                }
                int reach=(int)ceil(radius+.5);
                for (int y=-reach;y<=reach;++y) for (int x=-reach;x<=reach;++x) {
                    float distance=length(float2(x,y));
                    if (distance>radius+.5) continue;
                    float2 q=input.uv+float2(x,y)*_OutlineSize.zw;
                    if (any(q<0)||any(q>1)||Coverage(q)<.5) continue;
                    float seed=Target(q);
                    if (_OutlineStyle.z<.5 && (seed>destination || seed>Scene(q)+_OutlineStyle.y)) continue;
                    // Union the coverage of all depth-valid seeds, including at sloped surfaces.
                    alpha=max(alpha,saturate(radius+.5-distance));
                }
                return float4(_OutlineColor.rgb,_OutlineColor.a*alpha);
            }
            ENDHLSL
        }
    }
}