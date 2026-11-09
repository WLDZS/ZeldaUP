using UnityEngine;

namespace Zelda.OriginalPreview
{
    /// <summary>
    /// AglShader scene_shading_analyzer STEP0: cubemap to SceneShadingInfo[36..42].
    /// Defaults are the native 0xc3e890 constructor, uploaded unchanged at 0x844748.
    /// Sky visibility starts at 1 in the native constructor; the original compute
    /// pass subsequently updates it from scene shadow statistics. It is not a
    /// proven constant for every outdoor frame.
    /// </summary>
    public static class OriginalActorLighting
    {
        static readonly Vector3 LuminanceWeights = new(.298900008f, .586600006f, .114399999f);

        public readonly struct Result
        {
            public readonly Vector3 Top;
            public readonly Vector3 Bottom;
            public readonly Vector3 CubeMean;
            public readonly float MeanLuminance;

            internal Result(Vector3 top, Vector3 bottom, Vector3 cubeMean, float meanLuminance)
            {
                Top = top;
                Bottom = bottom;
                CubeMean = cubeMean;
                MeanLuminance = meanLuminance;
            }
        }

        public readonly struct BackgroundResult
        {
            public readonly Vector4 Factors;
            public readonly Vector3 Top;
            public readonly Vector3 Bottom;

            internal BackgroundResult(Vector4 factors, Vector3 top, Vector3 bottom)
            {
                Factors = factors;
                Top = top;
                Bottom = bottom;
            }
        }

        /// <summary>
        /// The caller supplies the equivalent of native cGSysCtxInvView.
        /// Using Camera.cameraToWorldMatrix is a Unity camera carrier; it does
        /// not claim that the original game's runtime camera matrix was captured.
        /// The cubemap must be readable, linear HDR, with mip 3 already generated.
        /// </summary>
        public static Result EvaluateCubemap(Cubemap cube, Matrix4x4 sourceInverseView,
            float sourceSkyVisibility = 1f)
        {
            // Preserve the observed NVN direction expression, including its
            // common cubemap-coordinate scale. Context[11] is InvView row 0;
            // Context[13] is InvView row 2 (reflection byte offset 176).
            float inverseLength = 1f / Mathf.Sqrt(sourceInverseView.m02 * sourceInverseView.m02
                + sourceInverseView.m22 * sourceInverseView.m22 + 1f);
            float x = inverseLength * sourceInverseView.m02;
            float z = inverseLength * sourceInverseView.m22;
            float faceScale = 1f / Mathf.Max(Mathf.Abs(z), Mathf.Max(inverseLength, Mathf.Abs(x)));
            Vector3 topDirection = new(x * faceScale, inverseLength * faceScale, -z * faceScale);
            Vector3 bottomDirection = new(x * faceScale, -inverseLength * faceScale, -z * faceScale);

            Vector3 mean = CubeMean(cube, 3);
            return EvaluateSamples(SampleCube(cube, topDirection), SampleCube(cube, bottomDirection),
                mean, sourceSkyVisibility, Vector3.one);
        }

        /// <summary>
        /// scene_shading_analyzer STEP0 float24..34, consumed by
        /// environment_renderer_env STEP1. Uses original constructor defaults,
        /// including grayscale hemisphere mode P7.y=1. This is background
        /// diffuse normalization, not the Actor's 1.75 scale or Unity SH.
        /// The readable linear HDR cubemap must include mips 3 and 4.
        /// </summary>
        public static BackgroundResult EvaluateBackground(Cubemap cube, float visibility = 1f)
        {
            float luminance = Vector3.Dot(CubeMean(cube, 3), LuminanceWeights);
            float q = visibility * visibility * visibility;
            float intensity = 1f / (luminance + Mathf.LerpUnclamped(.1f, .5f, q));
            float saturationMinimum = Mathf.Clamp01(CubeMean(cube, 4).x * 4f)
                * Mathf.LerpUnclamped(.8f, 1f, q);
            float hemisphereScale = 1f / (luminance + 1f);
            float top = Vector3.Dot(SampleCube(cube, Vector3.up), LuminanceWeights) * hemisphereScale;
            float bottom = Vector3.Dot(SampleCube(cube, Vector3.down), LuminanceWeights) * hemisphereScale;
            return new BackgroundResult(new Vector4(intensity, .5f, saturationMinimum, 0f),
                Vector3.one * top, Vector3.one * bottom);
        }

        public static Result EvaluateSamples(Vector3 cubeTop, Vector3 cubeBottom, Vector3 cubeMean,
            float sourceSkyVisibility, Vector3 sourceAmbientScale)
        {
            float luminance = Vector3.Dot(cubeMean, LuminanceWeights);
            float q = sourceSkyVisibility * sourceSkyVisibility * sourceSkyVisibility;
            // P1.y=.75, P2.w=.1, P3.x=.5, P3.y=1.75, P5.w=1.
            float saturationMinimum = Mathf.LerpUnclamped(.75f, 1f, q);
            float intensity = 1.75f / (luminance + Mathf.LerpUnclamped(.1f, .5f, q));
            Vector3 top = Compose(cubeTop, saturationMinimum, intensity, sourceAmbientScale);
            Vector3 bottom = Compose(cubeBottom, saturationMinimum, intensity, sourceAmbientScale);
            return new Result(top, bottom, cubeMean, luminance);
        }

        static Vector3 Compose(Vector3 color, float saturationMinimum, float intensity, Vector3 scale)
        {
            float maximum = Mathf.Max(color.x, Mathf.Max(color.y, color.z));
            float minimum = Mathf.Min(color.x, Mathf.Min(color.y, color.z));
            float saturation = 1f - minimum / (maximum + 1e-10f);
            // P1.x=.5, so pow(saturation, P1.x-1) has exponent -.5.
            float chroma = saturationMinimum * Mathf.Pow(Mathf.Max(saturation, 1e-10f), -.5f);
            Vector3 adjusted = (Vector3.one * maximum + (color - Vector3.one * maximum) * chroma)
                * intensity;
            return Vector3.Scale(adjusted, scale);
        }

        static Vector3 CubeMean(Cubemap cube, int mip)
        {
            return (SampleCube(cube, Vector3.right, mip) + SampleCube(cube, Vector3.left, mip)
                + SampleCube(cube, Vector3.up, mip) + SampleCube(cube, Vector3.down, mip)
                + SampleCube(cube, Vector3.forward, mip) + SampleCube(cube, Vector3.back, mip)) / 6f;
        }

        // Bilinear cubemap lookup is the Unity texture carrier for textureLod.
        // The normalization and character-color expression above are native;
        // CPU face selection/filtering does not reproduce NVN seam filtering.
        static Vector3 SampleCube(Cubemap cube, Vector3 direction, int mip = 3)
        {
            float ax = Mathf.Abs(direction.x);
            float ay = Mathf.Abs(direction.y);
            float az = Mathf.Abs(direction.z);
            CubemapFace face;
            float u;
            float v;
            if (ax >= ay && ax >= az)
            {
                face = direction.x >= 0f ? CubemapFace.PositiveX : CubemapFace.NegativeX;
                u = (direction.x >= 0f ? -direction.z : direction.z) / ax;
                v = -direction.y / ax;
            }
            else if (ay >= az)
            {
                face = direction.y >= 0f ? CubemapFace.PositiveY : CubemapFace.NegativeY;
                u = direction.x / ay;
                v = (direction.y >= 0f ? direction.z : -direction.z) / ay;
            }
            else
            {
                face = direction.z >= 0f ? CubemapFace.PositiveZ : CubemapFace.NegativeZ;
                u = (direction.z >= 0f ? direction.x : -direction.x) / az;
                v = -direction.y / az;
            }

            int size = Mathf.Max(1, cube.width >> mip);
            float px = (u * .5f + .5f) * size - .5f;
            float py = (v * .5f + .5f) * size - .5f;
            int x0 = Mathf.FloorToInt(px);
            int y0 = Mathf.FloorToInt(py);
            int x1 = Mathf.Clamp(x0 + 1, 0, size - 1);
            int y1 = Mathf.Clamp(y0 + 1, 0, size - 1);
            float tx = px - x0;
            float ty = py - y0;
            x0 = Mathf.Clamp(x0, 0, size - 1);
            y0 = Mathf.Clamp(y0, 0, size - 1);
            Color a = Color.LerpUnclamped(cube.GetPixel(face, x0, y0, mip), cube.GetPixel(face, x1, y0, mip), tx);
            Color b = Color.LerpUnclamped(cube.GetPixel(face, x0, y1, mip), cube.GetPixel(face, x1, y1, mip), tx);
            Color result = Color.LerpUnclamped(a, b, ty);
            return new Vector3(result.r, result.g, result.b);
        }
    }
}
