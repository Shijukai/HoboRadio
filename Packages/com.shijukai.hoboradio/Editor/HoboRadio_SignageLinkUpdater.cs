#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class HoboRadio_SignageLinkUpdater
{
    static HoboRadio_SignageLinkUpdater()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorSceneManager.sceneSaving += OnSceneSaving;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.delayCall += OnInitialDelayCall;
    }

    private static void OnInitialDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        int updated = SyncOpenScenes(true, true);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] 既存のRadio_Information内蔵サイネージへラジオ参照を自動補完しました（{updated}件）。");
        }
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        int updated = SyncScene(scene, true, true);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] シーン開封時にRadio_Information内蔵サイネージへラジオ参照を自動補完しました（{updated}件）。");
        }
    }

    private static void OnSceneSaving(Scene scene, string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        int updated = SyncScene(scene, false, true);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] シーン保存時にRadio_Information内蔵サイネージへラジオ参照を自動補完しました（{updated}件）。");
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode) return;

        int updated = SyncOpenScenes(true, true);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] Play Mode移行時にRadio_Information内蔵サイネージへラジオ参照を自動補完しました（{updated}件）。");
        }
    }

    private static int SyncOpenScenes(bool recordUndo, bool recordPrefabModifications)
    {
        int totalUpdated = 0;
        int sceneCount = SceneManager.sceneCount;
        for (int i = 0; i < sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            totalUpdated += SyncScene(scene, recordUndo, recordPrefabModifications);
        }

        return totalUpdated;
    }

    internal static int SyncScene(Scene scene, bool recordUndo, bool recordPrefabModifications)
    {
        if (!scene.IsValid() || !scene.isLoaded || scene.name == "Preview Scene")
        {
            return 0;
        }

        GameObject[] rootObjects = scene.GetRootGameObjects();
        if (rootObjects == null || rootObjects.Length == 0) return 0;

        int updatedCount = 0;
        for (int i = 0; i < rootObjects.Length; i++)
        {
            RadioInfoFetcher[] fetchers = rootObjects[i].GetComponentsInChildren<RadioInfoFetcher>(true);
            for (int j = 0; j < fetchers.Length; j++)
            {
                if (TryComplementSignageLink(fetchers[j], recordUndo, recordPrefabModifications))
                {
                    updatedCount++;
                }
            }
        }

        if (recordUndo && updatedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        return updatedCount;
    }

    private static bool TryComplementSignageLink(RadioInfoFetcher fetcher, bool recordUndo, bool recordPrefabModifications)
    {
        if (fetcher == null) return false;
        if (PrefabUtility.IsPartOfPrefabAsset(fetcher.gameObject) || EditorUtility.IsPersistent(fetcher.gameObject))
        {
            return false;
        }

        SerializedObject fetcherSO = new SerializedObject(fetcher);
        SerializedProperty radioProp = fetcherSO.FindProperty("radioController");
        SerializedProperty signageProp = fetcherSO.FindProperty("signage");
        if (radioProp == null || signageProp == null) return false;

        HoboRadio_Controller targetRadio = radioProp.objectReferenceValue as HoboRadio_Controller;
        HoboRadio_Signage linkedSignage = signageProp.objectReferenceValue as HoboRadio_Signage;
        if (targetRadio == null || linkedSignage == null) return false;
        if (PrefabUtility.IsPartOfPrefabAsset(linkedSignage.gameObject) || EditorUtility.IsPersistent(linkedSignage.gameObject))
        {
            return false;
        }

        SerializedObject signageSO = new SerializedObject(linkedSignage);
        SerializedProperty disableLinkProp = signageSO.FindProperty("disableRadioLink");
        if (disableLinkProp != null && disableLinkProp.boolValue)
        {
            return false;
        }

        SerializedProperty signageRadioProp = signageSO.FindProperty("radioController");
        if (signageRadioProp == null || signageRadioProp.objectReferenceValue != null)
        {
            return false;
        }

        signageRadioProp.objectReferenceValue = targetRadio;
        if (recordUndo)
        {
            signageSO.ApplyModifiedProperties();
        }
        else
        {
            signageSO.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(linkedSignage);
        if (recordPrefabModifications)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(linkedSignage);
        }
        return true;
    }
}

public class HoboRadio_SignageLinkSceneProcessor : IProcessSceneWithReport
{
    public int callbackOrder => -2048;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        int updated = HoboRadio_SignageLinkUpdater.SyncScene(scene, false, false);
        if (updated > 0)
        {
            Debug.Log($"[HoboRadio] ビルド/実行シーンのRadio_Information内蔵サイネージへラジオ参照を補完しました（{updated}件）。");
        }
    }
}
#endif
