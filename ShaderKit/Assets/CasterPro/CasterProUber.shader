// Caster Pro uber grade v2: one full-screen pass over the stream camera's picture.
// Order: lens distortion / CRT curve -> chromatic aberration -> sharpen, clarity, fake HDR, toon edges -> exposure
// (manual + auto) / white balance -> channel mixer -> lift-gamma-gain -> contrast (log, around mid grey) ->
// saturation / vibrance / hue -> Technicolor -> split toning -> shadows-mids-highlights -> tonemap -> Cineon/DPX ->
// 3D LUT -> duotone -> posterize -> vignette -> CRT scanlines -> grain -> dither. Everything is uniforms (no keywords), so it's a single variant: fast to load, nothing to strip.
Shader "Hidden/CasterPro/Uber"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float  _Exposure;      // EV stops
            float  _Temperature;   // -1 .. 1
            float  _TintShift;     // -1 .. 1 (green / magenta)
            float4 _Lift;          // rgb + master
            float4 _Gamma;
            float4 _Gain;
            float  _Contrast;      // -1 .. 1
            float  _Pivot;         // mid grey for contrast
            float  _Saturation;    // -1 .. 1
            float  _Vibrance;      // -1 .. 1
            float  _Hue;           // degrees
            float4 _SplitShadows;  // rgb, a = strength
            float4 _SplitHighs;    // rgb, a = strength
            float  _SplitBalance;  // -1 .. 1
            float4 _Shadows;       // rgb multiplier for shadows
            float4 _Mids;
            float4 _Highs;
            float  _Tonemap;       // 0 none, 1 ACES, 2 AgX, 3 Filmic (Hable), 4 Neutral
            float  _Sharpen;       // 0 .. 1
            float  _Aberration;    // 0 .. 1
            float4 _VigColor;
            float  _VigAmount;
            float  _VigSmooth;
            float  _VigRound;
            float  _Grain;
            float  _GrainSize;
            float  _GrainLuma;     // how much grain fades in the brights
            float  _Dither;
            float  _Seed;
            // v2
            float  _Distort;       // -1 pincushion .. 1 barrel
            float  _DistortZoom;   // 0.5 .. 1.5
            float  _Clarity;       // -1 .. 1 local contrast
            float  _FakeHdr;       // 0 .. 1 wide local tone mapping
            float  _Toon;          // 0 .. 1 ink edges
            float4 _MixR;          // channel mixer rows (out = dot(row, in))
            float4 _MixG;
            float4 _MixB;
            float  _Technicolor;   // 0 .. 1
            float  _Dpx;           // 0 .. 1 Cineon / DPX film print look
            sampler3D _Lut;
            float  _LutAmount;     // 0 .. 1
            float  _LutSize;
            float4 _DuoDark;       // duotone shadow color
            float4 _DuoLight;      // duotone highlight color
            float  _Duotone;       // 0 .. 1
            float  _Posterize;     // 0 off, else levels
            float  _Crt;           // 0 .. 1 scanlines + mask
            float  _CrtCurve;      // 0 .. 1 screen curvature

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

            float Hash(float2 p)
            {
                p = frac(p * float2(443.897, 441.423));
                p += dot(p, p.yx + 19.19);
                return frac((p.x + p.y) * p.x);
            }

            // Fast white balance: warm/cool on the blue-orange axis, tint on the green-magenta axis.
            float3 WhiteBalance(float3 c, float temp, float tint)
            {
                float3 w = float3(1.0 + temp * 0.18, 1.0 - tint * 0.12, 1.0 - temp * 0.22);
                return c * w;
            }

            float3 HueRotate(float3 c, float deg)
            {
                float a = radians(deg);
                float s = sin(a), k = cos(a);
                // Rotation around the grey axis.
                float3x3 m = float3x3(
                    0.299 + 0.701 * k + 0.168 * s, 0.587 - 0.587 * k + 0.330 * s, 0.114 - 0.114 * k - 0.497 * s,
                    0.299 - 0.299 * k - 0.328 * s, 0.587 + 0.413 * k + 0.035 * s, 0.114 - 0.114 * k + 0.292 * s,
                    0.299 - 0.300 * k + 1.250 * s, 0.587 - 0.588 * k - 1.050 * s, 0.114 + 0.886 * k - 0.203 * s);
                return mul(m, c);
            }

            float3 Aces(float3 x)
            {
                return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
            }

            float3 HableCurve(float3 x)
            {
                const float A = 0.15, B = 0.50, C = 0.10, D = 0.20, E = 0.02, F = 0.30;
                return ((x * (A * x + C * B) + D * E) / (x * (A * x + B) + D * F)) - E / F;
            }

            float3 Hable(float3 x)
            {
                return saturate(HableCurve(x * 2.0) / HableCurve(11.2));
            }

            // AgX-style: a gentle log-encoded sigmoid that desaturates brights naturally.
            float3 AgX(float3 c)
            {
                c = max(c, 1e-6);
                float3 l = saturate((log2(c) + 12.47393) / 16.5);
                float3 l2 = l * l, l4 = l2 * l2;
                return saturate(15.5 * l4 * l2 - 40.14 * l4 * l + 31.96 * l4 - 6.868 * l2 * l + 0.4298 * l2 + 0.1191 * l - 0.00232);
            }

            float3 Neutral(float3 c)
            {
                return c / (1.0 + Luma(c) * 0.85);
            }

            // Blurred luminance around a point: an 8-tap ring, cheap and smooth enough for local contrast.
            float RingLuma(float2 uv, float2 r)
            {
                float s = 0.0;
                s += Luma(tex2D(_MainTex, uv + float2( r.x, 0)).rgb);
                s += Luma(tex2D(_MainTex, uv + float2(-r.x, 0)).rgb);
                s += Luma(tex2D(_MainTex, uv + float2(0,  r.y)).rgb);
                s += Luma(tex2D(_MainTex, uv + float2(0, -r.y)).rgb);
                s += Luma(tex2D(_MainTex, uv + r * 0.7071).rgb);
                s += Luma(tex2D(_MainTex, uv - r * 0.7071).rgb);
                s += Luma(tex2D(_MainTex, uv + float2(r.x, -r.y) * 0.7071).rgb);
                s += Luma(tex2D(_MainTex, uv + float2(-r.x, r.y) * 0.7071).rgb);
                return s * 0.125;
            }

            // Three-strip Technicolor: each channel rebuilt from the other two, like the dye-transfer process.
            float3 Technicolor(float3 c)
            {
                float3 neg = 1.0 - c;
                float3 t;
                t.r = 1.0 - neg.r * (neg.g + neg.b) * 0.5;
                t.g = 1.0 - neg.g * (neg.r + neg.b) * 0.5;
                t.b = 1.0 - neg.b * (neg.r + neg.g) * 0.5;
                return saturate(t * float3(1.04, 0.98, 0.96));
            }

            // Cineon / DPX print: log-encode, then a print-film S-curve with warm highlights and dense blacks.
            float3 Dpx(float3 c)
            {
                float3 l = saturate((log10(max(c, 1e-4)) * 0.3 + 0.62));
                float3 s = l * l * (3.0 - 2.0 * l);
                s = pow(s, float3(1.05, 1.0, 1.1));
                return saturate(s * float3(1.02, 1.0, 0.95) + float3(0.012, 0.008, 0.02));
            }

            float3 SampleLut(float3 c)
            {
                float n = max(_LutSize, 2.0);
                float3 uvw = saturate(c) * ((n - 1.0) / n) + 0.5 / n;
                return tex3D(_Lut, uvw).rgb;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = _MainTex_TexelSize.xy;

                // Lens distortion (barrel / pincushion) and CRT curvature bend the lookup, not the screen.
                float2 d0 = uv - 0.5;
                float rr = dot(d0, d0);
                float k = _Distort * 0.35 + _CrtCurve * 0.25;
                if (abs(k) > 0.0001 || abs(_DistortZoom - 1.0) > 0.0001)
                {
                    d0 *= (1.0 + k * rr) / max(_DistortZoom, 0.25);
                    uv = d0 + 0.5;
                }
                bool outside = any(uv < 0.0) || any(uv > 1.0);
                float2 fromCenter = uv - 0.5;

                // Chromatic aberration: red and blue pulled apart towards the edges.
                float3 c;
                if (_Aberration > 0.0001)
                {
                    float2 off = fromCenter * dot(fromCenter, fromCenter) * _Aberration * 0.06;
                    c.r = tex2D(_MainTex, uv - off).r;
                    c.g = tex2D(_MainTex, uv).g;
                    c.b = tex2D(_MainTex, uv + off).b;
                }
                else c = tex2D(_MainTex, uv).rgb;

                // Sharpen: a small unsharp mask on luminance only, so edges get crisp without color fringes.
                if (_Sharpen > 0.0001)
                {
                    float3 n = tex2D(_MainTex, uv + float2(0, px.y)).rgb + tex2D(_MainTex, uv - float2(0, px.y)).rgb +
                               tex2D(_MainTex, uv + float2(px.x, 0)).rgb + tex2D(_MainTex, uv - float2(px.x, 0)).rgb;
                    float edge = Luma(c) - Luma(n * 0.25);
                    c += edge * _Sharpen * 1.5;
                }

                // Clarity: local contrast in the midtones (a 6 px ring). Fake HDR: a much wider ring that lifts
                // dark areas and tames bright ones, like a tone-mapped HDR photo.
                if (abs(_Clarity) > 0.0001)
                {
                    float y0 = Luma(c);
                    float blur = RingLuma(uv, px * 6.0);
                    float mid = 1.0 - abs(saturate(y0) * 2.0 - 1.0);
                    c *= 1.0 + (y0 - blur) / max(y0, 0.02) * _Clarity * mid * 0.9;
                }
                if (_FakeHdr > 0.0001)
                {
                    float y0 = max(Luma(c), 1e-4);
                    float wide = (RingLuma(uv, px * 18.0) + RingLuma(uv, px * 42.0)) * 0.5;
                    float target = lerp(y0, y0 / (wide + 0.25) * 0.45, _FakeHdr * 0.65);
                    c *= target / y0;
                    c = lerp(c, c * (1.0 + (y0 - wide) * 1.5), _FakeHdr * 0.5);
                }
                // Toon: dark ink lines where luminance jumps (Sobel).
                float ink = 0.0;
                if (_Toon > 0.0001)
                {
                    float tl = Luma(tex2D(_MainTex, uv + px * float2(-1, 1)).rgb), t = Luma(tex2D(_MainTex, uv + px * float2(0, 1)).rgb), tr = Luma(tex2D(_MainTex, uv + px * float2(1, 1)).rgb);
                    float l = Luma(tex2D(_MainTex, uv + px * float2(-1, 0)).rgb), r = Luma(tex2D(_MainTex, uv + px * float2(1, 0)).rgb);
                    float bl = Luma(tex2D(_MainTex, uv + px * float2(-1, -1)).rgb), b = Luma(tex2D(_MainTex, uv + px * float2(0, -1)).rgb), br = Luma(tex2D(_MainTex, uv + px * float2(1, -1)).rgb);
                    float gx = (tr + 2 * r + br) - (tl + 2 * l + bl);
                    float gy = (tl + 2 * t + tr) - (bl + 2 * b + br);
                    ink = saturate((sqrt(gx * gx + gy * gy) - 0.12) * 4.0) * _Toon;
                }

                c = max(c, 0.0);
                c *= exp2(_Exposure);
                c = WhiteBalance(c, _Temperature, _TintShift);
                c = float3(dot(_MixR.rgb, c), dot(_MixG.rgb, c), dot(_MixB.rgb, c));
                c = max(c, 0.0);

                // Lift / gamma / gain (ASC CDL style), each with a master offset in .w.
                float3 lift = (_Lift.rgb - 0.5) * 0.4 + _Lift.w * 0.2;
                float3 gain = 1.0 + (_Gain.rgb - 0.5) * 0.8 + _Gain.w;
                float3 gam = 1.0 / max(1.0 + (_Gamma.rgb - 0.5) * 0.8 + _Gamma.w, 0.05);
                c = c * gain + lift * (1.0 - saturate(c));
                c = pow(max(c, 0.0), gam);

                // Contrast in log space around the pivot, so it never clips harshly.
                if (abs(_Contrast) > 0.0001)
                {
                    float pivot = max(_Pivot, 0.01);
                    float3 lc = log2(max(c, 1e-5) / pivot);
                    c = pivot * exp2(lc * (1.0 + _Contrast));
                }

                // Saturation, vibrance (boosts the dull colors more than the vivid ones) and hue.
                float y = Luma(c);
                c = lerp(y.xxx, c, 1.0 + _Saturation);
                if (abs(_Vibrance) > 0.0001)
                {
                    float mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
                    float sat = (mx - mn) / max(mx, 1e-4);
                    c = lerp(Luma(c).xxx, c, 1.0 + _Vibrance * (1.0 - sat));
                }
                if (abs(_Hue) > 0.01) c = HueRotate(c, _Hue);
                if (_Technicolor > 0.0001) c = lerp(c, Technicolor(saturate(c)) * max(Luma(c), 1.0), _Technicolor);

                // Split toning: one color into the shadows, another into the highlights.
                y = saturate(Luma(c));
                float bal = saturate(y + _SplitBalance * 0.5);
                c = lerp(c, c * (_SplitShadows.rgb * 2.0), _SplitShadows.a * (1.0 - bal));
                c = lerp(c, c * (_SplitHighs.rgb * 2.0), _SplitHighs.a * bal);

                // Shadows / midtones / highlights balance.
                float ws = 1.0 - smoothstep(0.0, 0.45, y);
                float wh = smoothstep(0.55, 1.0, y);
                float wm = 1.0 - ws - wh;
                c *= _Shadows.rgb * ws + _Mids.rgb * wm + _Highs.rgb * wh;

                // Tonemap.
                if (_Tonemap > 3.5) c = Neutral(c);
                else if (_Tonemap > 2.5) c = Hable(c);
                else if (_Tonemap > 1.5) c = AgX(c);
                else if (_Tonemap > 0.5) c = Aces(c);
                c = saturate(c);

                // Film print, a 3D LUT (.cube), duotone and posterize work on the display picture.
                if (_Dpx > 0.0001) c = lerp(c, Dpx(c), _Dpx);
                if (_LutAmount > 0.0001) c = lerp(c, SampleLut(c), _LutAmount);
                if (_Duotone > 0.0001)
                {
                    float yy = smoothstep(0.0, 1.0, Luma(c));
                    c = lerp(c, lerp(_DuoDark.rgb, _DuoLight.rgb, yy), _Duotone);
                }
                if (_Posterize > 1.5)
                {
                    float lv = _Posterize - 1.0;
                    c = floor(c * lv + 0.5) / lv;
                }
                c *= 1.0 - ink;

                // Vignette with roundness (1 = circle, 0 = follows the screen's shape) and softness.
                if (_VigAmount > 0.0001)
                {
                    float2 d = fromCenter;
                    d.x *= lerp(1.0, _ScreenParams.x / _ScreenParams.y, _VigRound);
                    float r = length(d) * 1.4142;
                    float v = smoothstep(1.0 - _VigSmooth, 1.0 + _VigSmooth * 0.25, r * (0.6 + _VigAmount * 0.6));
                    c = lerp(c, _VigColor.rgb, saturate(v * _VigAmount));
                }

                // CRT: scanlines, an aperture-grille mask and a little bloom of the bright lines.
                if (_Crt > 0.0001)
                {
                    float sl = sin(uv.y * _ScreenParams.y * 1.5708) * 0.5 + 0.5;
                    float scan = lerp(1.0, 0.65 + 0.35 * sl + Luma(c) * 0.25, _Crt);
                    int col = (int)fmod(floor(uv.x * _ScreenParams.x), 3.0);
                    float3 mask = col == 0 ? float3(1.0, 0.82, 0.82) : (col == 1 ? float3(0.82, 1.0, 0.82) : float3(0.82, 0.82, 1.0));
                    c *= scan * lerp(1.0.xxx, mask, _Crt * 0.8) * (1.0 + _Crt * 0.18);
                }

                // Film grain: animated, sized, and fading out in the brights like real film.
                if (_Grain > 0.0001)
                {
                    float2 g = floor(uv * _ScreenParams.xy / max(_GrainSize, 0.5));
                    float n = Hash(g + _Seed * 17.0) - 0.5;
                    float resp = lerp(1.0, 1.0 - Luma(c), _GrainLuma);
                    c += n * _Grain * 0.18 * resp;
                }

                // Dither away banding in smooth gradients (sky, fog).
                if (_Dither > 0.5) c += (Hash(uv * _ScreenParams.xy + _Seed) - 0.5) / 255.0;

                if (outside) c = 0.0;
                return float4(saturate(c), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
