Shader "Hidden/RiseOn/Outline/DepthComposite" {
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D_FLOAT(_OutlineSeeds); TEXTURE2D_FLOAT(_OutlineMask); TEXTURE2D_FLOAT(_OutlineTargetDepth); TEXTURE2D_FLOAT(_OutlineSceneDepth); TEXTURE2D_FLOAT(_OutlineCoverage);
    SAMPLER(sampler_OutlinePointClamp);
    float4 _OutlineSize, _OutlineStyle, _OutlineColor;
    float _OutlineDepthPacked, _OutlineUvFlip, _OutlineCoverageBound;
    struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
    Varyings Vert(uint id:SV_VertexID) {
        Varyings output; output.positionCS=GetFullScreenTriangleVertexPosition(id); output.uv=GetFullScreenTriangleTexCoord(id);
        if (_OutlineUvFlip>.5) output.uv.y=1-output.uv.y;
        return output;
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
    float VisibleCandidate(float2 uv,float2 offset,float destination,float radius) {
        float2 q=uv+offset*_OutlineSize.zw;
        if (any(q<0)||any(q>1)||Coverage(q)<.5) return 0;
        float seed=Target(q);
        if (seed>destination || seed>Scene(q)+_OutlineStyle.y) return 0;
        return saturate(radius+.5-length(offset));
    }
    float4 FragVisible(Varyings input):SV_Target {
        float bound=1;
        if (_OutlineCoverageBound>.5) {
            bound=SAMPLE_TEXTURE2D_LOD(_OutlineCoverage,sampler_OutlinePointClamp,input.uv,0).r;
            // Includes the original union and the empty space between separated targets.
            // Occupancy is exactly 0 or 1; fractional coverage stays in live float arithmetic.
            if (bound<=0) return 0;
        } else if (Coverage(input.uv)>.5) return 0;
        float radius=_OutlineStyle.x;
        float destination=Scene(input.uv)+_OutlineStyle.y;
        float alpha=0;
        if (_OutlineStyle.w>.5) {
            float2 q=SAMPLE_TEXTURE2D_LOD(_OutlineSeeds,sampler_OutlinePointClamp,input.uv,0).rg;
            if (q.x<0) return 0;
            float distance=length((q-input.uv)*_OutlineSize.xy);
            float seed=Target(q);
            if (seed>destination || seed>Scene(q)+_OutlineStyle.y) return 0;
            return float4(_OutlineColor.rgb,_OutlineColor.a*saturate(radius+.5-distance));
        }
        if (_OutlineCoverageBound>.5) {
            // Most narrow rim pixels reach their exact upper bound at an immediate
            // neighbour. Stop only after live source AND destination depth pass.
            UNITY_LOOP for (int y=-1;y<=1;++y) UNITY_LOOP for (int x=-1;x<=1;++x) {
                if (x==0 && y==0) continue;
                alpha=max(alpha,VisibleCandidate(input.uv,float2(x,y),destination,radius));
                if (alpha>=bound) return float4(_OutlineColor.rgb,_OutlineColor.a*alpha);
            }
        }
        int reach=(int)ceil(radius+.5);
        for (int y=-reach;y<=reach;++y) for (int x=-reach;x<=reach;++x) {
            if (_OutlineCoverageBound>.5 && abs(x)<=1 && abs(y)<=1) continue;
            float distance=length(float2(x,y));
            if (distance>radius+.5) continue;
            float2 q=input.uv+float2(x,y)*_OutlineSize.zw;
            if (any(q<0)||any(q>1)||Coverage(q)<.5) continue;
            float seed=Target(q);
            if (seed>destination || seed>Scene(q)+_OutlineStyle.y) continue;
            // Union all depth-valid seeds; a nearest seed is insufficient on sloped surfaces.
            alpha=max(alpha,saturate(radius+.5-distance));
            if (_OutlineCoverageBound>.5 && alpha>=bound) return float4(_OutlineColor.rgb,_OutlineColor.a*alpha);
        }
        return float4(_OutlineColor.rgb,_OutlineColor.a*alpha);
    }
    // Wide JFA keeps the exact existing nearest seed and live depth semantics.
    // Reject empty/covered/out-of-radius destinations before any depth texture read.
    float4 WideRim(Varyings input,float2 q) {
        precise float2 delta=q-input.uv;
        float distance=length(delta*_OutlineSize.xy);
        float alpha=saturate(_OutlineStyle.x+.5-distance);
        if(alpha<=0) return 0;
        float seed=Target(q);
        if(seed>Scene(input.uv)+_OutlineStyle.y || seed>Scene(q)+_OutlineStyle.y) return 0;
        return float4(_OutlineColor.rgb,_OutlineColor.a*alpha);
    }
    float4 FragWideVisible(Varyings input):SV_Target {
        float2 q=SAMPLE_TEXTURE2D_LOD(_OutlineSeeds,sampler_OutlinePointClamp,input.uv,0).rg;
        if(q.x<0) return 0;
        if(all(int2(q*_OutlineSize.xy)==int2(input.uv*_OutlineSize.xy))) return 0;
        return WideRim(input,q);
    }
    float4 FragPackedVisible(Varyings input):SV_Target {
        uint code=uint(round(SAMPLE_TEXTURE2D_LOD(_OutlineSeeds,sampler_OutlinePointClamp,input.uv,0).r*255.0));
        UNITY_BRANCH if(code==0) return 0;
        int2 delta=int2(code&15u,code>>4)-8;
        // Recreate the precise pixel-center UV used by SeedFirstJump, including Y flip.
        int2 pixel=int2(input.uv*_OutlineSize.xy)+delta;
        return WideRim(input,(float2(pixel)+.5)*_OutlineSize.zw);
    }
    // No scene or target depth is sampled by any coverage-only entry point.
    float CoverageAlpha(float2 uv) {
        if (Coverage(uv)>.5) return 0;
        float radius=_OutlineStyle.x;
        if (_OutlineStyle.w>.5) {
            float2 q=SAMPLE_TEXTURE2D_LOD(_OutlineSeeds,sampler_OutlinePointClamp,uv,0).rg;
            if (q.x<0) return 0;
            return saturate(radius+.5-length((q-uv)*_OutlineSize.xy));
        }
        float alpha=0;
        int reach=(int)ceil(radius+.5);
        for (int y=-reach;y<=reach;++y) for (int x=-reach;x<=reach;++x) {
            float distance=length(float2(x,y));
            if (distance>radius+.5) continue;
            float2 q=uv+float2(x,y)*_OutlineSize.zw;
            if (any(q<0)||any(q>1)||Coverage(q)<.5) continue;
            alpha=max(alpha,saturate(radius+.5-distance));
        }
        return alpha;
    }
    float FragResolve(Varyings input):SV_Target { return CoverageAlpha(input.uv); }
    float FragOccupancy(Varyings input):SV_Target {
        if (Coverage(input.uv)>.5) return 0;
        float radius=_OutlineStyle.x;
        int reach=(int)ceil(radius+.5);
        for (int y=-reach;y<=reach;++y) for (int x=-reach;x<=reach;++x) {
            float distance=length(float2(x,y));
            if (saturate(radius+.5-distance)<=0) continue;
            float2 q=input.uv+float2(x,y)*_OutlineSize.zw;
            if (all(q>=0)&&all(q<=1)&&Coverage(q)>=.5) return 1;
        }
        return 0;
    }
    float4 FragCached(Varyings input):SV_Target {
        return float4(_OutlineColor.rgb,_OutlineColor.a*SAMPLE_TEXTURE2D_LOD(_OutlineCoverage,sampler_OutlinePointClamp,input.uv,0).r);
    }
    float4 FragDirect(Varyings input):SV_Target { return float4(_OutlineColor.rgb,_OutlineColor.a*CoverageAlpha(input.uv)); }
    ENDHLSL
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass {
            Name "LiveDepthComposite"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragVisible
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "CoverageResolve"
            Blend Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragResolve
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "CachedCoverageComposite"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragCached
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "DirectCoverageComposite"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDirect
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "DiskOccupancyResolve"
            Blend Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragOccupancy
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "WideEarlyDepthComposite"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragWideVisible
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "PackedSeedDepthComposite"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragPackedVisible
            #pragma target 3.5
            ENDHLSL
        }
    }
}
