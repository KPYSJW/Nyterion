Shader "Nytherion/Followers/Palette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Enum(Lightning,0,Light,1)] _FollowerPalette ("Palette", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment PaletteFrag
            #include "UnitySprites.cginc"
            half _FollowerPalette;

            half4 PaletteFrag(v2f input) : SV_Target
            {
                half4 pixel = SampleSpriteTexture(input.texcoord);
                half3 source = pixel.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                source = LinearToGammaSpace(source);
                #endif
                // 원본 픽셀의 명암 단계와 검은 외곽선은 유지합니다.
                half3 tone;
                if (_FollowerPalette < 0.5h)
                {
                    // 풀멘의 청색 그림자, 청록 전류, 흰 중심부를 번개 팔레트에 대응합니다.
                    tone = source.g < 0.39h ? half3(171, 99, 3) :
                           source.g < 0.65h ? half3(217, 154, 5) :
                           source.r < 0.48h ? half3(255, 216, 34) :
                           source.r < 0.84h ? half3(255, 244, 199) : half3(255, 255, 250);
                }
                else
                {
                    // 루멘은 은색 그림자에서 백색 중심부로 밝아집니다.
                    tone = source.g < 0.5h ? half3(96, 114, 151) :
                           source.g < 0.76h ? half3(154, 181, 212) :
                           source.g < 0.87h ? half3(199, 220, 241) :
                           source.g < 0.97h ? half3(232, 244, 255) : half3(255, 255, 255);
                }
                tone /= 255.0h;
                if (max(source.r, max(source.g, source.b)) < 0.18h) tone = source;
                #ifndef UNITY_COLORSPACE_GAMMA
                tone = GammaToLinearSpace(tone);
                #endif
                half4 result = half4(tone, pixel.a) * input.color;
                result.rgb *= result.a;
                return result;
            }
            ENDCG
        }
    }
}
