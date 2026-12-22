// Upgrade NOTE: replaced 'mul(UNITY_MATRIX_MVP,*)' with 'UnityObjectToClipPos(*)'

// Unity built-in shader source. Copyright (c) 2016 Unity Technologies. MIT license (see license.txt)

Shader "PeopleFun/UI/FrostedGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SampleTex ("Sample Texture", 2D) = "white" {}
        _SampleScaleX ("Sample Scale X", Float) = 1
        _SampleScaleY ("Sample Scale Y", Float) = 1
        _Color ("Tint", Color) = (1,1,1,1)
        _OverlayColor ("OverlayColor", Color) = (1,1,1,0)

        _Hue ("Hue", Range(-360, 360)) = 0.
        _Brightness ("Brightness", Range(-1, 1)) = 0.
        _Contrast("Contrast", Range(0, 2)) = 1
        _Saturation("Saturation", Range(0, 2)) = 1

        [Toggle(MASK_WITH_IMAGE_ALPHA)]
        _MaskWithImageAlpha ("Mask With Image Alpha", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15
        _SoftMask  ("Mask", 2D) = "white" {}

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "UIFrostedGlass"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #pragma shader_feature MASK_WITH_IMAGE_ALPHA
            #pragma multi_compile __ SOFTMASK_SIMPLE SOFTMASK_SLICED SOFTMASK_TILED
            #include "Assets/SoftMask/Shaders/SoftMask.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord  : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 uvgrab : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
                SOFTMASK_COORDS(6)
            };

            sampler2D _MainTex;
            sampler2D _SampleTex;
            fixed4 _Color;
            fixed4 _OverlayColor;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float4 _SampleTex_ST;
            float _SampleScaleX;
            float _SampleScaleY;
            float _Hue;
            float _Brightness;
            float _Contrast;
            float _Saturation;

            half4 GrabPixel(sampler2D tex, float4 uv)
            {
                half4 pixel = tex2Dproj(tex, UNITY_PROJ_COORD(uv));
                return half4(pixel.rgb, 1);
            }

            inline float3 applyHue(float3 aColor, float aHue)
            {
                float angle = radians(aHue);
                float3 k = float3(0.57735, 0.57735, 0.57735);
                float cosAngle = cos(angle);
                //Rodrigues' rotation formula
                return aColor * cosAngle + cross(k, aColor) * sin(angle) + k * dot(k, aColor) * (1 - cosAngle);
            }

            inline float4 applyHSBEffect(float4 startColor)
            {
                float4 outputColor = startColor;
                outputColor.rgb = applyHue(outputColor.rgb, _Hue);
                outputColor.rgb = (outputColor.rgb - 0.5f) * (_Contrast)+0.5f;
                outputColor.rgb = outputColor.rgb + _Brightness;
                float3 intensity = dot(outputColor.rgb, float3(0.299, 0.587, 0.114));
                outputColor.rgb = lerp(intensity, outputColor.rgb, _Saturation);
                return outputColor;
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);

                float2 uv = (float2(OUT.vertex.x * _SampleScaleX, OUT.vertex.y * _SampleScaleY) + OUT.vertex.w) * 0.5;

//                #if UNITY_UV_STARTS_AT_TOP
//                    uv.y = 1-uv.y;
//                #endif

                OUT.uvgrab.xy = uv;
                OUT.uvgrab.zw = OUT.vertex.zw;

                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);

                OUT.color = v.color * _Color;

                OUT.color = OUT.color;

                SOFTMASK_CALCULATE_COORDS(OUT, v.vertex);

                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 color = (GrabPixel(_SampleTex, IN.uvgrab) + _TextureSampleAdd) * IN.color;

                color = applyHSBEffect(color);

                #ifdef MASK_WITH_IMAGE_ALPHA
                    color.a *= tex2D(_MainTex, IN.texcoord).a;
                #endif

                #ifdef UNITY_UI_CLIP_RECT
                    color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                    clip (color.a - 0.001);
                #endif

                if(color.a > 0)
                {
                    color.a *= SOFTMASK_GET_MASK(IN);

                    float inverseOverlayAlpha = 1 - _OverlayColor.a;
                    color.r = color.r * inverseOverlayAlpha + _OverlayColor.r * _OverlayColor.a;
                    color.g = color.g * inverseOverlayAlpha + _OverlayColor.g * _OverlayColor.a;
                    color.b = color.b * inverseOverlayAlpha + _OverlayColor.b * _OverlayColor.a;
                }

                return color;
            }
        ENDCG
        }
    }
}