Shader /*ase_name*/ "Hidden/Atomic/UI_Button" /*end*/
{
    Properties
    {
        _Size ("Logical size", Vector) = (128,128,0,0)
        _Radius ("Corner radius", Float) = 13
        _State ("Variant", Range(0,2)) = 0
        _Padding ("Effect padding", Float) = 0
        _Rarity ("Selection colour", Vector) = (1,.73,.18,1)
        _Hover ("Hover", Range(0,1)) = 0
        _Press ("Press", Range(0,1)) = 0
        /*ase_props*/
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 0
        /*ase_pass*/
        Pass
        {
            Name "Surface"
            Cull Off
            ZTest Always
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #define ATOMIC_BUTTON 1
            #include "Assets/Shaders/Atomic/AtomicSurface.cginc"
            /*ase_pragma*/
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                /*ase_vdata:p=p;uv0=tc0*/
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                /*ase_interp(1,):sp=sp.xyzw;uv0=tc0.xy*/
            };
            /*ase_globals*/
            /*ase_funcs*/
            v2f vert(appdata v /*ase_vert_input*/)
            {
                v2f o;
                /*ase_vert_code:v=appdata;o=v2f*/
                float3 delta = /*ase_vert_out:Offset;Float3*/float3(0,0,0)/*end*/;
                o.pos = UnityObjectToClipPos(v.vertex.xyz + delta);
                o.uv = v.uv;
                return o;
            }
            float4 frag(v2f IN /*ase_frag_input*/) : SV_Target
            {
                /*ase_frag_code:IN=v2f*/
                float lighting = /*ase_frag_out:Edge Light;Float*/1.0/*end*/;
                float relief = /*ase_frag_out:Relief;Float*/1.0/*end*/;
                float grain = /*ase_frag_out:Grain;Float*/1.0/*end*/;
                return atomicSurface(IN.uv,lighting,relief,grain);
            }
            ENDCG
        }
    }
}

