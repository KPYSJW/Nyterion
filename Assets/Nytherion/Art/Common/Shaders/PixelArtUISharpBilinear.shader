Shader "Nytherion/UI/PixelArtSharpBilinear"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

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
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 texSize = _MainTex_TexelSize.zw;
                float2 invTexSize = _MainTex_TexelSize.xy;
                float2 texel = IN.texcoord * texSize;

                // 화면 1픽셀당 텍셀 폭을 구해 경계 1픽셀 구간에서만 보간한다.
                float2 fw = max(fwidth(texel), float2(1e-5, 1e-5));
                float2 p = texel - 0.5;
                float2 f = floor(p);
                float2 fracP = p - f;
                float2 t = saturate((fracP - 0.5) / fw + 0.5);

                float2 halfTexel = 0.5 * invTexSize;
                float2 maxUv = 1.0 - halfTexel;
                float2 uv0 = clamp((f + 0.5) * invTexSize, halfTexel, maxUv);
                float2 uv1 = clamp((f + 1.5) * invTexSize, halfTexel, maxUv);

                // Point 필터 텍스처에서도 동작하도록 4개 텍셀을 직접 샘플링한다.
                half4 c00 = tex2Dlod(_MainTex, float4(uv0.x, uv0.y, 0, 0));
                half4 c10 = tex2Dlod(_MainTex, float4(uv1.x, uv0.y, 0, 0));
                half4 c01 = tex2Dlod(_MainTex, float4(uv0.x, uv1.y, 0, 0));
                half4 c11 = tex2Dlod(_MainTex, float4(uv1.x, uv1.y, 0, 0));

                // Premultiplied Alpha로 보간해 투명 경계 색 번짐을 방지한다.
                half4 p00 = half4(c00.rgb * c00.a, c00.a);
                half4 p10 = half4(c10.rgb * c10.a, c10.a);
                half4 p01 = half4(c01.rgb * c01.a, c01.a);
                half4 p11 = half4(c11.rgb * c11.a, c11.a);

                half4 px0 = lerp(p00, p10, t.x);
                half4 px1 = lerp(p01, p11, t.x);
                half4 premul = lerp(px0, px1, t.y);

                half4 color = half4(premul.a > 1e-4h ? premul.rgb / premul.a : half3(0, 0, 0), premul.a);
                color = (color + _TextureSampleAdd) * IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
