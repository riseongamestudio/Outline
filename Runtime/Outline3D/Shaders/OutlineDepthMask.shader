Shader "Hidden/RiseOn/Outline/DepthMask" {
    Properties { [Enum(UnityEngine.Rendering.CullMode)] _OutlineCull("Cull",Float)=2 }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_OutlineAlphaTex); SAMPLER(sampler_OutlineAlphaTex);
    float4 _OutlineAlphaST, _OutlineClip;
    float4x4 _OutlineMVP;
    struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; };
    struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
    Varyings Vert(Attributes input) {
        Varyings output;
        output.positionCS=mul(_OutlineMVP,float4(input.positionOS,1));
        output.uv=input.uv*_OutlineAlphaST.xy+_OutlineAlphaST.zw;
        return output;
    }
    void ClipCoverage(Varyings input) {
        if (_OutlineClip.x>0) clip(SAMPLE_TEXTURE2D(_OutlineAlphaTex,sampler_OutlineAlphaTex,input.uv).a*_OutlineClip.z-_OutlineClip.y);
    }
    struct MaskOutput { float4 mask:SV_Target0; float4 depth:SV_Target1; };
    MaskOutput FragDepth(Varyings input) {
        ClipCoverage(input);
        MaskOutput output; output.mask=1;
        float raw=min(input.positionCS.z,0.99999994);
        float4 encoded=frac(raw*float4(1,255,65025,16581375));
        encoded-=encoded.yzww*float4(1.0/255,1.0/255,1.0/255,0);
        output.depth=_OutlineClip.w>.5 ? encoded : raw;
        return output;
    }
    float4 FragDepthOnly(Varyings input):SV_Target {
        return FragDepth(input).depth;
    }
    float FragCoverage(Varyings input):SV_Target {
        ClipCoverage(input);
        return 1;
    }
    ENDHLSL
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass {
            Name "NearestTargetDepth"
            ZWrite On ZTest LEqual Cull [_OutlineCull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "CoverageOnly"
            ZWrite Off ZTest Always Cull [_OutlineCull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragCoverage
            #pragma target 3.0
            ENDHLSL
        }
        Pass {
            Name "NearestDepthOnly"
            ZWrite On ZTest LEqual Cull [_OutlineCull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepthOnly
            #pragma target 3.0
            ENDHLSL
        }
    }
}