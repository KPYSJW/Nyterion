Shader "Nytherion/Skills/Lifesteal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("외곽선 색상", Color) = (0.86,0.08,0.12,1)
        [PerRendererData] _ParticlesOnly ("입자만 표시", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnitySprites.cginc"

            float4 _MainTex_TexelSize;
            fixed4 _OutlineColor;
            float _ParticlesOnly;

            fixed4 frag(v2f input) : SV_Target
            {
                float2 uv = input.texcoord;
                fixed4 source = tex2D(_MainTex, uv);
                if (_ParticlesOnly > 0.5)
                {
                    // 8×2 시트의 8번째와 15번째 프레임에 공통으로 남는 픽셀이 고정 윤곽선입니다.
                    float2 grid = float2(8, 2);
                    float2 localUV = frac(uv * grid);
                    fixed mask = min(tex2D(_MainTex, (localUV + float2(7, 1)) / grid).a,
                                     tex2D(_MainTex, (localUV + float2(6, 0)) / grid).a);
                    fixed4 particle = source * input.color;
                    particle.a *= 1 - mask;
                    particle.rgb *= particle.a;
                    return particle;
                }

                // 현재 동작의 불투명 픽셀에 닿은 바깥 한 픽셀만 그립니다.
                float2 dx = float2(_MainTex_TexelSize.x, 0);
                float2 dy = float2(0, _MainTex_TexelSize.y);
                fixed edge = max(tex2D(_MainTex, uv + dx).a, tex2D(_MainTex, uv - dx).a);
                edge = max(edge, max(tex2D(_MainTex, uv + dy).a, tex2D(_MainTex, uv - dy).a));
                edge = max(edge, max(tex2D(_MainTex, uv + dx + dy).a, tex2D(_MainTex, uv - dx - dy).a));
                edge = max(edge, max(tex2D(_MainTex, uv + dx - dy).a, tex2D(_MainTex, uv - dx + dy).a));
                fixed alpha = edge * (1 - source.a) * _OutlineColor.a * input.color.a;
                return fixed4(_OutlineColor.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
