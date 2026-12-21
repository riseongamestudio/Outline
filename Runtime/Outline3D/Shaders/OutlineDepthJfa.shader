Shader "Hidden/RiseOn/Outline/DepthJfa" {
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D_FLOAT(_OutlineSeedSource); SAMPLER(sampler_OutlinePointClamp);
    float4 _OutlineSeedSize, _OutlineSeedWork, _OutlineSeedWindow;
    float _OutlineJump, _OutlineRadius;
    struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
    Varyings Vert(uint id:SV_VertexID) { Varyings output; output.positionCS=GetFullScreenTriangleVertexPosition(id); output.uv=GetFullScreenTriangleTexCoord(id); return output; }
    // Mask and seed textures are 1:1 pixel grids. Sample exact texels, including on GLES.
    float4 Seed(Varyings input):SV_Target {
        int2 pixel=int2(input.positionCS.xy);
        float2 center=(float2(pixel)+.5)*_OutlineSeedSize.zw;
        float mask=LOAD_TEXTURE2D(_OutlineSeedSource,pixel).r;
        return float4(mask>.5 ? center : float2(-1,-1),0,1);
    }
    // Interior pixels have a complete 3x3 neighbourhood. Specialize both
    // paths so only boundary pixels need a range check at every texture load.
    float2 NearestAt(int2 local,bool interior) {
        int2 pixel=local+int2(_OutlineSeedWindow.xy);
        float2 best=float2(-1,-1); float distance=1e30;
        [unroll] for (int y=-1;y<=1;++y) [unroll] for (int x=-1;x<=1;++x) {
            int2 p=local+int2(x,y)*(int)_OutlineJump;
            if (interior || (all(p>=0) && all(p<int2(_OutlineSeedWindow.zw)))) {
                float2 seed=LOAD_TEXTURE2D(_OutlineSeedSource,p).rg;
                float2 delta=seed*_OutlineSeedSize.xy-(float2(pixel)+.5);
                float d=dot(delta,delta);
                if (seed.x>0 && d<distance) { distance=d; best=seed; }
            }
        }
        return best;
    }
    float2 NearestSeed(int2 local) {
        int stride=(int)_OutlineJump;
        UNITY_BRANCH if(all(local>=stride) && all(local+stride<int2(_OutlineSeedWindow.zw)))
            return NearestAt(local,true);
        return NearestAt(local,false);
    }
    float4 Jump(Varyings input):SV_Target { return float4(NearestSeed(int2(input.positionCS.xy)),0,1); }
    // Only the final refinement writes offsets. All seed comparisons, including
    // ties, still use the original RG32 float coordinates. Zero means no rim.
    float JumpPacked(Varyings input):SV_Target {
        float2 best=NearestSeed(int2(input.positionCS.xy)-int2(_OutlineSeedWindow.xy));
        int2 delta=int2(best*_OutlineSeedSize.xy)-int2(input.positionCS.xy);
        if (best.x<0 || all(delta==0) || any(abs(delta)>7)) return 0;
        return float((delta.x+8)+16*(delta.y+8))*(1.0/255.0);
    }
    // Exactly Seed(mask) followed by the first Jump, without the intermediate RG32
    // texture/pass. Preserve the original y/x tie order and the original seed-UV
    // float roundtrip when comparing distances. Work-boundary texels were invalid
    // in the materialized seed pass and must remain invalid here.
    bool HasSeed(int2 pixel,bool fromDepth) {
        float value=LOAD_TEXTURE2D(_OutlineSeedSource,pixel).r;
        // R32 is capped below one. Packed depth stores floor(raw * 255) / 255
        // in red, so its maximum red byte is 254. Both formats clear to white.
        return fromDepth ? value<1.0 : value>.5;
    }
    // The first jump reads full-size coverage, so test the work bounds here.
    // FirstJump already checked the center and returned for a covered pixel.
    float4 SearchFirst(int2 pixel,bool fromDepth,bool interior) {
        float2 best=float2(-1,-1);float distance=1e30;
        [unroll] for(int y=-1;y<=1;++y) [unroll] for(int x=-1;x<=1;++x) {
            int2 p=pixel+int2(x,y)*(int)_OutlineJump;
            if ((x!=0 || y!=0) && (interior || (all(p>=int2(_OutlineSeedWork.xy)) && all(p<int2(_OutlineSeedWork.zw))))) {
                bool covered=HasSeed(p,fromDepth);
                float2 seed=(float2(p)+.5)*_OutlineSeedSize.zw;
                float2 delta=seed*_OutlineSeedSize.xy-(float2(pixel)+.5);
                float d=dot(delta,delta);
                if(covered && d<distance){distance=d;best=seed;}
            }
        }
        return float4(best,0,1);
    }
    float4 FirstJump(Varyings input,bool fromDepth) {
        int2 pixel=int2(input.positionCS.xy)+int2(_OutlineSeedWindow.xy);
        UNITY_BRANCH if(HasSeed(pixel,fromDepth))
            return float4((float2(pixel)+.5)*_OutlineSeedSize.zw,0,1);
        int stride=(int)_OutlineJump;
        UNITY_BRANCH if(all(pixel-stride>=int2(_OutlineSeedWork.xy)) && all(pixel+stride<int2(_OutlineSeedWork.zw)))
            return SearchFirst(pixel,fromDepth,true);
        return SearchFirst(pixel,fromDepth,false);
    }
    float4 SeedFirstJump(Varyings input):SV_Target { return FirstJump(input,false); }
    float4 DepthFirstJump(Varyings input):SV_Target { return FirstJump(input,true); }
    // Bounded Euclidean distance transform for depth-free coverage. The row
    // stores integer squared distances 0..36 or 49 (no seed) in one UNorm byte.
    // A clamped duplicate can never beat the in-bounds copy of the same seed.
    // Keep signed offsets in floating pixel space through the point sample on GLES.
    float ReadGrid(float2 p) {
        float2 uv=p*_OutlineSeedSize.zw;
        return SAMPLE_TEXTURE2D_LOD(_OutlineSeedSource,sampler_OutlinePointClamp,uv,0).r;
    }
    // In the exact path 4 < radius <= 6.5. An axis offset k with
    // k >= radius + .5 has zero coverage even when the other offset is zero.
    // The row field is private to this rebuild. Omitted seeds use sentinel 49.
    float RowPair(float2 p,float x) {
        float covered=max(ReadGrid(p-float2(x,0.0)),ReadGrid(p+float2(x,0.0)));
        return covered>.5 ? x*x : 49.0;
    }
    float RowDistance(Varyings input):SV_Target {
        float2 p=input.positionCS.xy;
        UNITY_BRANCH if (ReadGrid(p)>.5) return 0.0;
        float best=49.0;
        [unroll] for (int x=1;x<=4;++x) best=min(best,RowPair(p,float(x)));
        UNITY_BRANCH if (_OutlineRadius>4.5 && best==49.0) {
            best=RowPair(p,5.0);
            UNITY_BRANCH if (_OutlineRadius>5.5 && best==49.0) best=RowPair(p,6.0);
        }
        return best/255.0;
    }
    float ColumnPair(float2 p,float y) {
        float row=min(ReadGrid(p-float2(0.0,y)),ReadGrid(p+float2(0.0,y)));
        return row*255.0+y*y;
    }
    float ColumnCoverage(Varyings input):SV_Target {
        float2 p=input.positionCS.xy;
        float center=ReadGrid(p);
        float best=center*255.0;
        // Center zero is the original union. Distances 1..3 are fully
        // covered at every admitted radius, whatever the other rows contain.
        UNITY_BRANCH if (best<9.5) return center<.5/255.0 ? 0.0 : 1.0;
        [unroll] for (int y=1;y<=4;++y) best=min(best,ColumnPair(p,float(y)));
        // The next pair cannot improve a rounded minimum <= its own y*y.
        UNITY_BRANCH if (_OutlineRadius>4.5 && best>25.5) {
            best=min(best,ColumnPair(p,5.0));
            UNITY_BRANCH if (_OutlineRadius>5.5 && best>36.5) best=min(best,ColumnPair(p,6.0));
        }
        return saturate(_OutlineRadius+.5-sqrt(round(best)));
    }
    ENDHLSL
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Seed
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Jump
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment RowDistance
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment ColumnCoverage
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment SeedFirstJump
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment JumpPacked
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment DepthFirstJump
            ENDHLSL }
    }
}