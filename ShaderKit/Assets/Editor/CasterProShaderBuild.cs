using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds casterpro.shaders: URP's post-processing data (with every post shader it points to: UberPost, Bloom,
/// depth of field, motion blur, LUT builder, final post...) and the Caster Pro uber grade shader, as one asset bundle
/// for 64-bit Windows. The game strips URP's post shaders from its build; the mod loads this bundle and hands the
/// post-processing data to the game's renderer so native URP effects work.
///
/// Menu: Caster Pro > Build shader pack. Batch: Unity -batchmode -quit -projectPath ShaderKit -executeMethod CasterProShaderBuild.Build
/// Must be built with the game's exact Unity version (6000.2.9f1).
/// </summary>
public static class CasterProShaderBuild
{
    private const string Folder = "Assets/CasterPro";
    private const string DataPath = Folder + "/CasterProPostProcessData.asset";
    private const string PipelinePath = Folder + "/BuildPipeline.asset";
    private const string RendererPath = Folder + "/BuildRenderer.asset";
    private const string UberPath = Folder + "/CasterProUber.shader";
    private const string BundleName = "casterpro.shaders";

    [MenuItem("Caster Pro/Build shader pack")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder);
        var data = MakePostProcessData();
        if (data == null) throw new Exception("Couldn't create URP's post-processing data. Is the URP package installed?");
        MakePipeline(data);
        KeepPostVariants();

        var shaders = PostShaders(data);
        Debug.Log("[Caster Pro] Post shaders in the pack: " + string.Join(", ", shaders.Select(s => s.name)));

        var assets = new[] { DataPath, UberPath }.Concat(shaders.Select(AssetDatabase.GetAssetPath).Where(p => !string.IsNullOrEmpty(p))).Distinct().ToArray();
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build"));
        Directory.CreateDirectory(outDir);
        var build = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets };
        var manifest = BuildPipeline.BuildAssetBundles(outDir, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new Exception("The asset bundle build failed (see the log above).");

        string built = Path.Combine(outDir, BundleName);
        string dist = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "dist", BundleName));
        Directory.CreateDirectory(Path.GetDirectoryName(dist));
        File.Copy(built, dist, true);
        Debug.Log($"[Caster Pro] Shader pack built: {dist} ({new FileInfo(dist).Length / 1024} KB)");
    }

    /// <summary>A copy of URP's default post-processing data, with all its shaders filled in.</summary>
    private static PostProcessData MakePostProcessData()
    {
        var existing = AssetDatabase.LoadAssetAtPath<PostProcessData>(DataPath);
        if (existing != null) return existing;
        const string packaged = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";
        if (AssetDatabase.LoadAssetAtPath<PostProcessData>(packaged) != null && AssetDatabase.CopyAsset(packaged, DataPath))
        {
            AssetDatabase.ImportAsset(DataPath);
            return AssetDatabase.LoadAssetAtPath<PostProcessData>(DataPath);
        }
        // Fallback: a new one, filled in by the render pipeline's own resource loader.
        var data = ScriptableObject.CreateInstance<PostProcessData>();
        AssetDatabase.CreateAsset(data, DataPath);
        try
        {
            var reloader = Type.GetType("UnityEngine.Rendering.ResourceReloader, Unity.RenderPipelines.Core.Runtime");
            var m = reloader?.GetMethod("TryReloadAllNullIn", BindingFlags.Public | BindingFlags.Static);
            m?.Invoke(null, new object[] { data, "Packages/com.unity.render-pipelines.universal" });
        }
        catch (Exception e) { Debug.LogWarning("[Caster Pro] Resource reload: " + e.Message); }
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        return data;
    }

    /// <summary>A URP asset whose renderer has post-processing on, set as the project's pipeline, so URP's shader stripping keeps the post variants.</summary>
    private static void MakePipeline(PostProcessData data)
    {
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, RendererPath);
        }
        renderer.postProcessData = data;
        EditorUtility.SetDirty(renderer);

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
        }
        pipeline.supportsHDR = true;
        EditorUtility.SetDirty(pipeline);
        AssetDatabase.SaveAssets();

        GraphicsSettings.defaultRenderPipeline = pipeline;
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = pipeline;
        }
    }

    /// <summary>Turns off URP's "strip unused variants" switches for this build (by name, so it builds on any 17.x).</summary>
    private static void KeepPostVariants()
    {
        try
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEngine.Rendering.Universal.URPShaderStrippingSetting")).FirstOrDefault(t => t != null);
            if (type == null) return;
            var get = typeof(GraphicsSettings).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "GetRenderPipelineSettings" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            var settings = get?.MakeGenericMethod(type).Invoke(null, null);
            if (settings == null) return;
            foreach (var name in new[] { "stripUnusedPostProcessingVariants", "stripUnusedVariants" })
            {
                var p = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.CanWrite) p.SetValue(settings, false);
            }
            Debug.Log("[Caster Pro] URP variant stripping relaxed for the pack.");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Caster Pro] Couldn't relax variant stripping: " + e.Message);
        }
    }

    /// <summary>Every shader the post-processing data points to.</summary>
    private static Shader[] PostShaders(PostProcessData data)
    {
        var found = new System.Collections.Generic.List<Shader>();
        void Walk(object o, int depth)
        {
            if (o == null || depth > 3) return;
            foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                var v = f.GetValue(o);
                if (v is Shader s && s != null) found.Add(s);
                else if (v != null && !f.FieldType.IsPrimitive && f.FieldType != typeof(string) && !(v is UnityEngine.Object) && !f.FieldType.IsArray) Walk(v, depth + 1);
            }
            foreach (var p in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.PropertyType != typeof(Shader) || p.GetIndexParameters().Length > 0) continue;
                try { if (p.GetValue(o) is Shader s && s != null) found.Add(s); } catch { }
            }
        }
        Walk(data, 0);
        return found.Distinct().ToArray();
    }
}
