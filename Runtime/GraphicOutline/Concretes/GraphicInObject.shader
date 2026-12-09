// Draws the ring in the same Canvas slot as a Simple Image.
Shader "RiseOn/Outline/GraphicInObject"
{
    Properties
    {
        _OutlineField ("Outline field",2D)="black" {}
        _C1Active ("Outline active",Float)=0
        [HideInInspector] _C1Owner ("Outline owner",Float)=0
        _C1FieldUV ("Outline field UV",Vector)=(0,0,0,0)
        _C1FieldSize ("Outline field size",Float)=1
        _C1Radius ("Outline radius",Float)=1
        _C1Color ("Outline color",Color)=(1,1,1,1)
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "../../Shaders/OutlineRing.hlsl"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float4 texcoord : TEXCOORD0;
                float4 mask : TEXCOORD1;
                float2 artUv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Full precision: the field holds distances in texels, far beyond what a fixed sampler holds on mobile.
            sampler2D_float _MainTex;
            sampler2D_float _OutlineField;
            float4 _C1FieldUV, _C1Color, _C1Extent;
            float _C1Active, _C1Radius, _C1FieldSize;
            float4 _ClipRect;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;
            int _UIVertexColorAlwaysGammaSpace;

            v2f vert (appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float4 vPosition = UnityObjectToClipPos(v.vertex);
                OUT.vertex = vPosition;

                float2 pixelSize = vPosition.w;
                pixelSize /= float2(1, 1) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));

                float4 clampedRect = clamp(_ClipRect, -2e10, 2e10);
                OUT.mask = float4(v.vertex.xy * 2 - clampedRect.xy - clampedRect.zw, 0.25 / (0.25 * half2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize.xy)));
                OUT.artUv=v.texcoord.xy;
                float2 field = v.texcoord.xy * _C1FieldUV.xy + _C1FieldUV.zw;
                OUT.texcoord = float4(field, _C1Radius, _C1FieldSize);
                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                {
                    v.color.rgb = UIGammaToLinear(v.color.rgb);
                }

                OUT.color = v.color;
                return OUT;
            }

            float4 frag (v2f input) : SV_Target
            {
                const half alphaPrecision = half(0xff);
                const half invAlphaPrecision = half(1.0 / alphaPrecision);
                input.color.a = round(input.color.a * alphaPrecision) * invAlphaPrecision;

                half4 art = tex2D(_MainTex, input.artUv) * input.color;
                half4 ring = _C1Color;
                ring.a = round(ring.a * alphaPrecision) * invAlphaPrecision;
                float2 texels = input.texcoord.xy * input.texcoord.w;
                float aa = OutlinePixelWidth(texels);
                float distance = tex2D(_OutlineField, input.texcoord.xy).r;
                ring.a *= OutlineOuter(distance, input.texcoord.z, aa) * OutlineInner(distance, 0.5, aa);
                ring.a *= _C1Active * OutlineInsideFrame(texels, _C1Extent.xy);

                #ifdef UNITY_UI_CLIP_RECT
                half2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
                art.a *= mask.x * mask.y;
                ring.a *= mask.x * mask.y;
                #endif

                // The Separate ring is a child Graphic, so the Canvas submits it after its owner.
                float4 color = OutlineOver(OutlinePremultiply(ring), OutlinePremultiply(art));
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
