Shader "Zelda/UI/Menu Frosted Glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Landscape", 2D) = "white" {}
        _WhiteMix ("White Tint at Far Edge", Range(0, 1)) = .67
        _BlurLOD ("Blur at Far Edge (Mip Level)", Range(1, 6)) = 4.75
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half _WhiteMix;
            float _BlurLOD;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 edges : TEXCOORD1;
                half4 tint : COLOR;
            };

            Varyings vert(appdata_full vertex)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex.vertex);
                o.uv = vertex.texcoord.xy;
                o.edges = vertex.texcoord1.xy;
                o.tint = vertex.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half curtain = smoothstep(0.0, 1.0, i.edges.y);
                half depth = saturate(i.edges.x);
                half glass = smoothstep(0.0, .58, depth) * lerp(.78h, .95h, depth);
                half opacity = max(glass, curtain) * i.tint.a;
                clip(opacity - .001h);

                // Sample the same landscape crop at progressively coarser mip levels.
                float lod = lerp(1.0, _BlurLOD, smoothstep(0.0, .8, depth));
                float2 d = _MainTex_TexelSize.xy * exp2(lod - 1.0);
                half3 blur = tex2Dlod(_MainTex, float4(i.uv - d, 0, lod)).rgb;
                blur += tex2Dlod(_MainTex, float4(i.uv + d, 0, lod)).rgb;
                blur += tex2Dlod(_MainTex, float4(i.uv + float2(d.x, -d.y), 0, lod)).rgb;
                blur += tex2Dlod(_MainTex, float4(i.uv + float2(-d.x, d.y), 0, lod)).rgb;
                half milk = _WhiteMix * lerp(.35h, 1.0h, depth);
                half3 frosted = lerp(blur * .25h, i.tint.rgb, milk);
                float grain = frac(52.9829189 * frac(dot(floor(i.position.xy), float2(.06711056, .00583715)))) - .5;
                frosted += grain * (.007h * depth);
                return half4(lerp(frosted, i.tint.rgb, curtain), opacity);
            }
            ENDCG
        }
    }
}
