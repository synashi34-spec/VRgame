Shader "Custom/LocalFocusFog"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _FogColor ("Fog Color", Color) = (0.6, 0.65, 0.7, 1)
        _BaseFogAmount ("Base Fog Amount (0-1)", Range(0, 1)) = 1.0

        [Header(Player Feet Fog Settings)]
        _PlayerClearRadius ("Player Feet Radius", Float) = 1.2
        _PlayerEdgeSoftness ("Player Feet Softness", Float) = 1.0

        [Header(Speaker Fog Settings)]
        _ClearRadius ("Speaker Clear Radius", Float) = 2.5
        _EdgeSoftness ("Speaker Edge Softness", Float) = 2.5

        [Header(Item Path Fog Settings)]
        _ItemClearRadius ("Item Path Radius", Float) = 0.8
        _ItemEdgeSoftness ("Item Path Softness", Float) = 1.5
        _ItemMaxReveal ("Item Path Visibility (0-1)", Range(0, 1)) = 0.65
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _FogColor;
            float _BaseFogAmount;

            float _PlayerClearRadius;
            float _PlayerEdgeSoftness;

            float _ClearRadius;
            float _EdgeSoftness;

            float _ItemClearRadius;
            float _ItemEdgeSoftness;
            float _ItemMaxReveal;

            float4 _PlayerPos;
            float4 _SpeakerPos;
            float4 _ItemPos;

            float DistanceToSegment(float3 p, float3 a, float3 b)
            {
                float3 ab = b - a;
                float lenSq = dot(ab, ab);
                if (lenSq < 0.0001) return distance(p, a);
                float t = saturate(dot(p - a, ab) / lenSq);
                float3 projection = a + t * ab;
                return distance(p, projection);
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 lightDir = normalize(float3(0.5, 1.0, 0.3));
                float ndotl = max(0.3, dot(normalize(i.worldNormal), lightDir));

                fixed4 col = tex2D(_MainTex, i.uv) * _Color;
                col.rgb *= ndotl;

                // 0. プレイヤーの足元（水平距離 X, Z）の霧を常になくす
                // ※高さを無視して水平距離だけで測ることで、頭(Main Camera)の位置から足元の床まで確実に晴れる
                float dPlayerXZ = distance(i.worldPos.xz, _PlayerPos.xz);
                float playerReveal = 1.0 - smoothstep(_PlayerClearRadius, _PlayerClearRadius + _PlayerEdgeSoftness, dPlayerXZ);

                // 1. 話者の霧の晴れ具合
                float speakerReveal = 0.0;
                if (_SpeakerPos.w > 0.001)
                {
                    float dSpeaker = DistanceToSegment(i.worldPos, _PlayerPos.xyz, _SpeakerPos.xyz);
                    float spatialFade = 1.0 - smoothstep(_ClearRadius, _ClearRadius + _EdgeSoftness, dSpeaker);
                    speakerReveal = spatialFade * _SpeakerPos.w;
                }

                // 2. みかん（依頼物）までの道の霧の晴れ具合
                float itemReveal = 0.0;
                if (_ItemPos.w > 0.001)
                {
                    float dItem = DistanceToSegment(i.worldPos, _PlayerPos.xyz, _ItemPos.xyz);
                    float itemFade = 1.0 - smoothstep(_ItemClearRadius, _ItemClearRadius + _ItemEdgeSoftness, dItem);
                    itemReveal = itemFade * _ItemPos.w * _ItemMaxReveal;
                }

                // 足元・話者・みかんの3つのうち最も晴れている度合いを採用
                float totalReveal = max(playerReveal, max(speakerReveal, itemReveal));
                float fogFactor = (1.0 - totalReveal) * _BaseFogAmount;

                col.rgb = lerp(col.rgb, _FogColor.rgb, fogFactor);
                return col;
            }
            ENDCG
        }
    }
}