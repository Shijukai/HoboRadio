#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using PackageSource = UnityEditor.PackageManager.PackageSource;

[InitializeOnLoad]
public class HoboRadio_VersionUpdater : AssetPostprocessor
{
    private const string PackageRoot = "Packages/com.shijukai.hoboradio";
    private const string PackageJsonPath = PackageRoot + "/package.json";
    private const string LastSyncedVersionKeyPrefix = "HoboRadio_LastSyncedPackageVersion_";

    private static bool _isSyncScheduled = false;

    [Serializable]
    private class PackageManifest
    {
        public string version;
    }

    static HoboRadio_VersionUpdater()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorSceneManager.sceneSaving += OnSceneSaving;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

        string currentVersion = GetFormattedPackageVersion();
        if (string.IsNullOrEmpty(currentVersion)) return;

        string prefKey = GetLastSyncedVersionPrefKey();
        string lastSyncedVersion = EditorPrefs.GetString(prefKey, "");
        if (lastSyncedVersion != currentVersion)
        {
            ScheduleSync(true);
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode) return;

        string versionText = GetFormattedPackageVersion();
        if (string.IsNullOrEmpty(versionText)) return;

        int updated = ApplyVersionToOpenScenes(versionText);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] Play Mode移行時にバージョン表記を {versionText} に同期しました（{updated}件）。");
        }
    }

    private static void OnSceneSaving(Scene scene, string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        string versionText = GetFormattedPackageVersion();
        if (string.IsNullOrEmpty(versionText)) return;

        int updated = ApplyVersionToScene(scene, versionText, false, true);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] シーン保存時にバージョン表記を {versionText} に同期しました（{updated}件）。");
        }
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        string versionText = GetFormattedPackageVersion();
        if (string.IsNullOrEmpty(versionText)) return;

        int updated = ApplyVersionToScene(scene, versionText, true, true);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] シーン開封時にバージョン表記を {versionText} に同期しました（{updated}件）。");
        }
    }

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (ContainsPackageJson(importedAssets) || ContainsPackageJson(movedAssets))
        {
            ScheduleSync(true);
        }
    }

    [MenuItem("Tools/Shijukai/HoboRadio_SyncVersion", true)]
    private static bool ValidateSyncVersionTextsManually()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer;
    }

    [MenuItem("Tools/Shijukai/HoboRadio_SyncVersion")]
    public static void SyncVersionTextsManually()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        SyncPackagePrefabsAndOpenScenes(true);
    }

    private static bool ContainsPackageJson(string[] assetPaths)
    {
        if (assetPaths == null) return false;

        for (int i = 0; i < assetPaths.Length; i++)
        {
            if (string.Equals(assetPaths[i], PackageJsonPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void ScheduleSync(bool forceSavePref)
    {
        if (_isSyncScheduled) return;
        _isSyncScheduled = true;

        EditorApplication.delayCall += () =>
        {
            _isSyncScheduled = false;
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            {
                return;
            }

            SyncPackagePrefabsAndOpenScenes(forceSavePref);
        };
    }

    private static void SyncPackagePrefabsAndOpenScenes(bool updatePref)
    {
        string versionText = GetFormattedPackageVersion();
        if (string.IsNullOrEmpty(versionText)) return;

        int updatedPrefabs = 0;
        if (IsPackageWritable())
        {
            updatedPrefabs = ApplyVersionToPackagePrefabs(versionText);
        }

        int updatedSceneTexts = ApplyVersionToOpenScenes(versionText);

        if (updatePref)
        {
            EditorPrefs.SetString(GetLastSyncedVersionPrefKey(), versionText);
        }

        if (updatedPrefabs > 0 || updatedSceneTexts > 0)
        {
            Debug.Log($"[HoboRadio] バージョン表記を {versionText} に同期しました（Prefab: {updatedPrefabs}件, Scene: {updatedSceneTexts}件）。");
        }
    }

    private static int ApplyVersionToOpenScenes(string versionText)
    {
        int updatedSceneTexts = 0;
        int sceneCount = SceneManager.sceneCount;
        for (int i = 0; i < sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            updatedSceneTexts += ApplyVersionToScene(scene, versionText, true, true);
        }

        return updatedSceneTexts;
    }

    private static int ApplyVersionToPackagePrefabs(string versionText)
    {
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { PackageRoot });
        if (prefabGuids == null || prefabGuids.Length == 0) return 0;

        int updatedPrefabCount = 0;
        List<TMP_Text> targets = new List<TMP_Text>();
        PackageInfo packageInfo = PackageInfo.FindForAssetPath(PackageJsonPath);

        for (int i = 0; i < prefabGuids.Length; i++)
        {
            string prefabPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
            if (string.IsNullOrEmpty(prefabPath)) continue;

            string fullPath = ResolvePhysicalAssetPath(prefabPath, packageInfo);
            if (!File.Exists(fullPath) || (File.GetAttributes(fullPath) & FileAttributes.ReadOnly) != 0)
            {
                continue;
            }

            GameObject prefabRoot = null;
            try
            {
                prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
                if (prefabRoot == null) continue;

                targets.Clear();
                CollectVersionTexts(prefabRoot, targets);
                if (targets.Count == 0) continue;

                bool modified = false;
                for (int j = 0; j < targets.Count; j++)
                {
                    TMP_Text tmp = targets[j];
                    if (tmp == null || tmp.text == versionText) continue;

                    tmp.text = versionText;
                    EditorUtility.SetDirty(tmp);
                    modified = true;
                }

                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath, out bool success);
                    if (success)
                    {
                        updatedPrefabCount++;
                    }
                    else
                    {
                        Debug.LogWarning($"[HoboRadio] Prefabバージョン同期の保存に失敗しました ({prefabPath})");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HoboRadio] Prefabバージョン同期に失敗しました ({prefabPath}): {ex.Message}");
            }
            finally
            {
                if (prefabRoot != null)
                {
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
            }
        }

        if (updatedPrefabCount > 0)
        {
            AssetDatabase.SaveAssets();
        }

        return updatedPrefabCount;
    }

    internal static int ApplyVersionToScene(Scene scene, string versionText, bool recordUndo, bool recordPrefabModifications)
    {
        if (!scene.IsValid() || !scene.isLoaded) return 0;

        GameObject[] rootObjects = scene.GetRootGameObjects();
        if (rootObjects == null || rootObjects.Length == 0) return 0;

        List<TMP_Text> targets = new List<TMP_Text>();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            CollectVersionTexts(rootObjects[i], targets);
        }

        int updatedCount = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            TMP_Text tmp = targets[i];
            if (tmp == null || tmp.text == versionText) continue;

            bool revertedToPrefab = false;
            if (recordPrefabModifications && PrefabUtility.IsPartOfPrefabInstance(tmp))
            {
                TMP_Text sourceTmp = PrefabUtility.GetCorrespondingObjectFromSource(tmp);
                if (sourceTmp != null && sourceTmp.text == versionText)
                {
                    SerializedObject tmpSO = new SerializedObject(tmp);
                    SerializedProperty textProp = tmpSO.FindProperty("m_text");
                    if (textProp != null && textProp.prefabOverride)
                    {
                        InteractionMode mode = recordUndo ? InteractionMode.UserAction : InteractionMode.AutomatedAction;
                        PrefabUtility.RevertPropertyOverride(textProp, mode);
                        revertedToPrefab = tmp.text == versionText;
                    }
                }
            }

            if (!revertedToPrefab)
            {
                if (recordUndo)
                {
                    Undo.RecordObject(tmp, "Sync HoboRadio Version Text");
                }

                tmp.text = versionText;
                EditorUtility.SetDirty(tmp);

                if (recordPrefabModifications)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(tmp);
                }
            }

            updatedCount++;
        }

        if (recordUndo && updatedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        return updatedCount;
    }

    /// <summary>
    /// バージョン表示先のTMP_Textを収集します。
    /// 将来、情報端末やサイネージ等へバージョン表示を追加する場合はここに追記します。
    /// </summary>
    private static void CollectVersionTexts(GameObject root, List<TMP_Text> results)
    {
        if (root == null || results == null) return;

        HoboRadio_Controller[] controllers = root.GetComponentsInChildren<HoboRadio_Controller>(true);
        for (int i = 0; i < controllers.Length; i++)
        {
            HoboRadio_Controller controller = controllers[i];
            if (controller != null && controller.versionText != null && !results.Contains(controller.versionText))
            {
                results.Add(controller.versionText);
            }
        }
    }

    private static bool IsPackageWritable()
    {
        PackageInfo info = PackageInfo.FindForAssetPath(PackageJsonPath);
        if (info != null)
        {
            return info.source == PackageSource.Embedded || info.source == PackageSource.Local;
        }

        string fullPath = Path.GetFullPath(PackageJsonPath);
        return File.Exists(fullPath) && (File.GetAttributes(fullPath) & FileAttributes.ReadOnly) == 0;
    }

    private static string ResolvePhysicalAssetPath(string assetPath, PackageInfo packageInfo)
    {
        if (packageInfo != null && !string.IsNullOrEmpty(packageInfo.resolvedPath))
        {
            string prefix = PackageRoot + "/";
            if (assetPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string relativePath = assetPath.Substring(prefix.Length).Replace('/', Path.DirectorySeparatorChar);
                return Path.Combine(packageInfo.resolvedPath, relativePath);
            }
        }

        return Path.GetFullPath(assetPath);
    }

    public static string GetFormattedPackageVersion()
    {
        string rawVersion = null;

        PackageInfo info = PackageInfo.FindForAssetPath(PackageJsonPath);
        string fullPath = (info != null && !string.IsNullOrEmpty(info.resolvedPath))
            ? Path.Combine(info.resolvedPath, "package.json")
            : Path.GetFullPath(PackageJsonPath);

        if (File.Exists(fullPath))
        {
            try
            {
                string json = File.ReadAllText(fullPath);
                PackageManifest manifest = JsonUtility.FromJson<PackageManifest>(json);
                if (manifest != null && !string.IsNullOrEmpty(manifest.version))
                {
                    rawVersion = manifest.version.Trim();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HoboRadio] package.json の読み込みに失敗しました: {ex.Message}");
            }
        }

        if (string.IsNullOrEmpty(rawVersion) && info != null && !string.IsNullOrEmpty(info.version))
        {
            rawVersion = info.version.Trim();
        }

        if (string.IsNullOrEmpty(rawVersion)) return "";
        if (rawVersion.StartsWith("v", StringComparison.OrdinalIgnoreCase)) return rawVersion;

        return "v" + rawVersion;
    }

    private static string GetLastSyncedVersionPrefKey()
    {
        return LastSyncedVersionKeyPrefix + Hash128.Compute(Application.dataPath).ToString();
    }
}

public class HoboRadio_VersionSceneProcessor : IProcessSceneWithReport
{
    public int callbackOrder => -2048;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        string versionText = HoboRadio_VersionUpdater.GetFormattedPackageVersion();
        if (string.IsNullOrEmpty(versionText)) return;

        int updated = HoboRadio_VersionUpdater.ApplyVersionToScene(scene, versionText, false, false);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] ビルド/実行シーンのバージョン表記を {versionText} に反映しました（{updated}件）。");
        }
    }
}
#endif
