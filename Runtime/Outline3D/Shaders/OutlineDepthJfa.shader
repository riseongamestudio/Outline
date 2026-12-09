Shader "Hidden/RiseOn/Outline/DepthJfa" {
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_OutlineSeedSource); SAMPLER(sampler_OutlinePointClamp);
    float4 _OutlineSeedSize;
    float _OutlineJump;
    struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
    Varyings Vert(uint id:SV_VertexID) { Varyings output; output.positionCS=GetFullScreenTriangleVertexPosition(id); output.uv=GetFullScreenTriangleTexCoord(id); return output; }
    float2 Seed(Varyings input):SV_Target {
        return SAMPLE_TEXTURE2D_LOD(_OutlineSeedSource,sampler_OutlinePointClamp,input.uv,0).r>.5 ? input.uv : float2(-1,-1);
    }
    float2 Jump(Varyings input):SV_Target {
        float2 best=float2(-1,-1); float distance=1e30;
        for (int y=-1;y<=1;++y) for (int x=-1;x<=1;++x) {
            float2 uv=input.uv+float2(x,y)*_OutlineSeedSize.zw*_OutlineJump;
            if (any(uv<0)||any(uv>1)) continue;
            float2 seed=SAMPLE_TEXTURE2D_LOD(_OutlineSeedSource,sampler_OutlinePointClamp,uv,0).rg;
            if (seed.x<0) continue;
            float2 delta=(seed-input.uv)*_OutlineSeedSize.xy; float d=dot(delta,delta);
            if (d<distance) { distance=d; best=seed; }
        }
        return best;
    }
    ENDHLSL
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass { HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Seed
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Jump
            ENDHLSL }
    }
}
