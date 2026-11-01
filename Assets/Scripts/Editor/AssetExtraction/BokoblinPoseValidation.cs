using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copy into an Editor folder after the current import finishes, then call Run().
// The comparison includes full matrices, so leaf-bone scale and SSC helpers are checked.
public static class BokoblinPoseValidation
{
#pragma warning disable CS0649
    [Serializable] private class Bone { public string name; public float[] position, matrix; }
    [Serializable] private class BindFile { public Bone[] bones; }
    [Serializable] private class PoseSample { public int frame; public float time; public Bone[] bones; }
    [Serializable] private class SourceClip { public string name, file; public PoseSample[] samples; }
    [Serializable] private class PoseFile { public SourceClip[] clips; }
#pragma warning restore CS0649
    [Serializable] private class Basis
    {
        public string bone;
        public float[] blenderBind, unityBind, rightBasis;
    }
    [Serializable] private class BoneError
    {
        public string name;
        public float matrixError, positionErrorMeters, axisLengthError;
        public Vector3 expectedAxisLengths, actualAxisLengths;
    }
    [Serializable] private class SampleReport
    {
        public int frame;
        public float time, maximumMatrixError;
        public string worstBone;
        public float[] expectedWorstMatrix, actualWorstMatrix;
        public List<BoneError> bones = new List<BoneError>();
    }
    [Serializable] private class ClipReport
    {
        public string name, asset, assetSha256;
        public float maximumMatrixError, maximumPositionErrorMeters, maximumAxisLengthError;
        public List<SampleReport> samples = new List<SampleReport>();
    }
    [Serializable] private class Report
    {
        public bool passed;
        public string unityVersion, model, modelSha256, sourceBindSha256, sourcePoseSha256, error;
        public string coordinateMapping, method = "ExpectedUnityPose = A * BlenderPose * (BlenderBind.inverse * A.inverse * UnityBind)";
        public float tolerance = 0.001f, bindPositionRmsMeters, bindPositionMaximumMeters, nextBestBindRmsMeters;
        public float maximumMatrixError, maximumPositionErrorMeters, maximumAxisLengthError;
        public int boneCount, clipCount, comparedBoneMatrices, coordinateCandidates;
        public float[] leftBasis;
        public List<Basis> boneBases = new List<Basis>();
        public List<ClipReport> clips = new List<ClipReport>();
    }

    public static void Run()
    {
        const string modelPath = "Assets/Characters/Bokoblin/Models/Bokoblin.fbx";
        const string clipsRoot = "Assets/Characters/Bokoblin/Animations/Clips";
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Bokoblin"));
        string bindPath = Path.Combine(output, "ExpectedModelBindPose.json");
        string posePath = Path.Combine(output, "ExpectedUnityPoseSamples.json");
        string reportPath = Path.Combine(output, "UnityPoseValidation.json");
        var report = new Report { unityVersion = Application.unityVersion, model = modelPath };
        var scene = EditorSceneManager.NewPreviewScene();
        GameObject instance = null;
        try
        {
            report.modelSha256 = Hash(modelPath);
            report.sourceBindSha256 = Hash(bindPath);
            report.sourcePoseSha256 = Hash(posePath);
            var bind = JsonUtility.FromJson<BindFile>(File.ReadAllText(bindPath));
            var poses = JsonUtility.FromJson<PoseFile>(File.ReadAllText(posePath));
            if (bind?.bones == null || bind.bones.Length != 80 || poses?.clips == null)
                throw new InvalidDataException("Expected the exported 80-bone Bokoblin bind pose and pose samples.");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) throw new FileNotFoundException("Bokoblin model was not imported", modelPath);
            instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true))
            { animator.enabled = false; animator.applyRootMotion = false; }
            var transforms = instance.GetComponentsInChildren<Transform>(true);
            var bones = new Dictionary<string, Transform>();
            var sourceBind = new Dictionary<string, Matrix4x4>();
            var unityBind = new Dictionary<string, Matrix4x4>();
            foreach (var bone in bind.bones)
            {
                var matches = transforms.Where(t => t.name == bone.name).ToArray();
                if (matches.Length != 1) throw new InvalidDataException("Expected one Unity bone named " + bone.name + ", found " + matches.Length);
                bones.Add(bone.name, matches[0]);
                sourceBind.Add(bone.name, Matrix(bone.matrix));
                unityBind.Add(bone.name, instance.transform.worldToLocalMatrix * matches[0].localToWorldMatrix);
            }
            report.boneCount = bones.Count;
            Matrix4x4 left = Matrix4x4.identity;
            double bestSquared = double.PositiveInfinity, nextSquared = double.PositiveInfinity;
            foreach (int[] permutation in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } })
                for (int mask = 0; mask < 8; mask++)
                {
                    var candidate = Matrix4x4.zero; candidate[3, 3] = 1;
                    for (int row = 0; row < 3; row++) candidate[row, permutation[row]] = (mask & (1 << row)) == 0 ? 1 : -1;
                    double squared = 0;
                    float maximum = 0;
                    foreach (string name in bones.Keys)
                    {
                        Vector3 expected = candidate.MultiplyPoint3x4(sourceBind[name].GetColumn(3));
                        Vector3 actual = unityBind[name].GetColumn(3);
                        float error = Vector3.Distance(expected, actual);
                        squared += error * error; maximum = Mathf.Max(maximum, error);
                    }
                    report.coordinateCandidates++;
                    if (squared < bestSquared)
                    {
                        nextSquared = bestSquared; bestSquared = squared; left = candidate;
                        report.bindPositionMaximumMeters = maximum;
                        report.coordinateMapping = "Unity XYZ = " + string.Join(",", Enumerable.Range(0, 3).Select(row =>
                            ((mask & (1 << row)) == 0 ? "+" : "-") + "XYZ"[permutation[row]]));
                    }
                    else if (squared < nextSquared) nextSquared = squared;
                }
            report.leftBasis = Array(left);
            report.bindPositionRmsMeters = (float)Math.Sqrt(bestSquared / bones.Count);
            report.nextBestBindRmsMeters = (float)Math.Sqrt(nextSquared / bones.Count);
            if (report.bindPositionMaximumMeters >= report.tolerance)
                throw new InvalidDataException("No signed axis permutation matches the Unity bind positions: " + report.bindPositionMaximumMeters);
            var rightBases = new Dictionary<string, Matrix4x4>();
            foreach (string name in bones.Keys)
            {
                var right = sourceBind[name].inverse * left.inverse * unityBind[name];
                rightBases.Add(name, right);
                report.boneBases.Add(new Basis { bone = name, blenderBind = Array(sourceBind[name]), unityBind = Array(unityBind[name]), rightBasis = Array(right) });
            }
            var assets = AssetDatabase.FindAssets("t:AnimationClip", new[] { clipsRoot }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            var sourceClips = poses.clips.Where(c => !c.name.EndsWith("_RootMotion", StringComparison.Ordinal)
                && !c.file.Contains("_RootMotion")).ToArray();
            if (sourceClips.Length != 9) throw new InvalidDataException("Expected exactly nine standard animation clips.");
            foreach (var source in sourceClips)
            {
                var matchingAssets = assets.Where(path => Path.GetFileNameWithoutExtension(path) == source.name).ToArray();
                if (matchingAssets.Length != 1) throw new InvalidDataException("Expected one independent .anim for " + source.name);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(matchingAssets[0]);
                var clipReport = new ClipReport { name = source.name, asset = matchingAssets[0], assetSha256 = Hash(matchingAssets[0]) };
                report.clips.Add(clipReport);
                foreach (var sample in source.samples)
                {
                    if (sample.bones == null || sample.bones.Length != bones.Count || sample.bones.Select(b => b.name).Distinct().Count() != bones.Count)
                        throw new InvalidDataException("A pose sample does not contain all 80 distinct bones: " + source.name);
                    clip.SampleAnimation(instance, sample.time);
                    var sampleReport = new SampleReport { frame = sample.frame, time = sample.time };
                    clipReport.samples.Add(sampleReport);
                    foreach (var sourceBone in sample.bones)
                    {
                        Matrix4x4 expected = left * Matrix(sourceBone.matrix) * rightBases[sourceBone.name];
                        Matrix4x4 actual = instance.transform.worldToLocalMatrix * bones[sourceBone.name].localToWorldMatrix;
                        float maximum = 0;
                        for (int row = 0; row < 4; row++) for (int column = 0; column < 4; column++)
                        {
                            float difference = Mathf.Abs(expected[row, column] - actual[row, column]);
                            if (float.IsNaN(difference) || float.IsInfinity(difference)) throw new InvalidDataException("Non-finite pose matrix: " + sourceBone.name);
                            maximum = Mathf.Max(maximum, difference);
                        }
                        Vector3 expectedAxes = AxisLengths(expected), actualAxes = AxisLengths(actual);
                        float axisError = Mathf.Max(Mathf.Abs(expectedAxes.x - actualAxes.x), Mathf.Abs(expectedAxes.y - actualAxes.y), Mathf.Abs(expectedAxes.z - actualAxes.z));
                        float positionError = Vector3.Distance(expected.GetColumn(3), actual.GetColumn(3));
                        sampleReport.bones.Add(new BoneError { name = sourceBone.name, matrixError = maximum, positionErrorMeters = positionError,
                            axisLengthError = axisError, expectedAxisLengths = expectedAxes, actualAxisLengths = actualAxes });
                        if (sampleReport.worstBone == null || maximum > sampleReport.maximumMatrixError)
                        {
                            sampleReport.maximumMatrixError = maximum; sampleReport.worstBone = sourceBone.name;
                            sampleReport.expectedWorstMatrix = Array(expected); sampleReport.actualWorstMatrix = Array(actual);
                        }
                        clipReport.maximumMatrixError = Mathf.Max(clipReport.maximumMatrixError, maximum);
                        clipReport.maximumPositionErrorMeters = Mathf.Max(clipReport.maximumPositionErrorMeters, positionError);
                        clipReport.maximumAxisLengthError = Mathf.Max(clipReport.maximumAxisLengthError, axisError);
                        report.comparedBoneMatrices++;
                    }
                }
                report.clipCount++;
                report.maximumMatrixError = Mathf.Max(report.maximumMatrixError, clipReport.maximumMatrixError);
                report.maximumPositionErrorMeters = Mathf.Max(report.maximumPositionErrorMeters, clipReport.maximumPositionErrorMeters);
                report.maximumAxisLengthError = Mathf.Max(report.maximumAxisLengthError, clipReport.maximumAxisLengthError);
            }
            if (report.maximumMatrixError >= report.tolerance)
                throw new InvalidDataException("Bokoblin Unity pose matrices differ from the source; maximum error=" + report.maximumMatrixError + ". See " + reportPath);
            report.passed = true;
            Debug.Log("Bokoblin pose fidelity verified: " + report.comparedBoneMatrices + " bone matrices, maximum error=" + report.maximumMatrixError);
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally
        {
            if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
            EditorSceneManager.ClosePreviewScene(scene);
            Directory.CreateDirectory(output);
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true) + "\n");
        }
    }
    private static Matrix4x4 Matrix(float[] values)
    {
        if (values == null || values.Length != 16) throw new InvalidDataException("Expected a row-major 4x4 matrix.");
        var matrix = Matrix4x4.zero;
        for (int row = 0; row < 4; row++) for (int column = 0; column < 4; column++) matrix[row, column] = values[row * 4 + column];
        return matrix;
    }
    private static float[] Array(Matrix4x4 matrix)
    {
        var values = new float[16];
        for (int row = 0; row < 4; row++) for (int column = 0; column < 4; column++) values[row * 4 + column] = matrix[row, column];
        return values;
    }
    private static Vector3 AxisLengths(Matrix4x4 matrix) => new Vector3(((Vector3)matrix.GetColumn(0)).magnitude,
        ((Vector3)matrix.GetColumn(1)).magnitude, ((Vector3)matrix.GetColumn(2)).magnitude);
    private static string Hash(string path)
    {
        using (var algorithm = SHA256.Create()) using (var stream = File.OpenRead(path))
            return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
}
