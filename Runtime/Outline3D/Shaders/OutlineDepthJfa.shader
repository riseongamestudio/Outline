Shader "Hidden/RiseOn/Outline/DepthJfa" {
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D_FLOAT(_OutlineSeedSource); SAMPLER(sampler_OutlinePointClamp);
    float4 _OutlineSeedSize;
    float _OutlineJump;
    struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
    Varyings Vert(uint id:SV_VertexID) { Varyings output; output.positionCS=GetFullScreenTriangleVertexPosition(id); output.uv=GetFullScreenTriangleTexCoord(id); return output; }
    // Mask and seed textures are 1:1 pixel grids. Sample exact texels, including on GLES.
    float4 Seed(Varyings input):SV_Target {
        int2 pixel=int2(input.positionCS.xy);
        float2 center=(float2(pixel)+.5)*_OutlineSeedSize.zw;
        float mask=LOAD_TEXTURE2D(_OutlineSeedSource,pixel).r;
        return float4(mask>.5 ? center : float2(-1,-1),0,1);
    }
    float4 Jump(Varyings input):SV_Target {
        int2 pixel=int2(input.positionCS.xy);
        float2 best=float2(-1,-1); float distance=1e30;
        [unroll] for (int y=-1;y<=1;++y) [unroll] for (int x=-1;x<=1;++x) {
            int2 p=pixel+int2(x,y)*(int)_OutlineJump;
            if (all(p>=0) && all(p<int2(_OutlineSeedSize.xy))) {
                float2 seed=LOAD_TEXTURE2D(_OutlineSeedSource,p).rg;
                float2 delta=seed*_OutlineSeedSize.xy-(float2(pixel)+.5);
                float d=dot(delta,delta);
                if (seed.x>0 && d<distance) { distance=d; best=seed; }
            }
        }
        return float4(best,0,1);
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
    }
}