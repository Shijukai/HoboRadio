#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class HoboRadio_SignageLinkUpdater
{
    private static MethodInfo _copyProxyToUdonMethod;
    private static bool _copyProxyMethodSearched = false;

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

        SyncUdonProxy(linkedSignage);
        return true;
    }

    private static void SyncUdonProxy(Component behaviour)
    {
        if (behaviour == null) return;

        if (!_copyProxyMethodSearched)
        {
            _copyProxyMethodSearched = true;
            Type utilityType = Type.GetType("UdonSharpEditor.UdonSharpEditorUtility, UdonSharp.Editor");
            if (utilityType == null)
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    utilityType = assemblies[i].GetType("UdonSharpEditor.UdonSharpEditorUtility");
                    if (utilityType != null) break;
                }
            }

            if (utilityType != null)
            {
                MethodInfo[] methods = utilityType.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (method.Name != "CopyProxyToUdon") continue;

                    ParameterInfo[] parameters = method.GetParameters();
                    if (parameters.Length == 0) continue;
                    if (!parameters[0].ParameterType.IsAssignableFrom(behaviour.GetType())) continue;

                    bool allRemainingOptional = true;
                    for (int j = 1; j < parameters.Length; j++)
                    {
                        if (!parameters[j].IsOptional)
                        {
                            allRemainingOptional = false;
                            break;
                        }
                    }

                    if (allRemainingOptional)
                    {
                        _copyProxyToUdonMethod = method;
                        break;
                    }
                }
            }
        }

        if (_copyProxyToUdonMethod == null) return;

        try
        {
            ParameterInfo[] parameters = _copyProxyToUdonMethod.GetParameters();
            object[] args = new object[parameters.Length];
            args[0] = behaviour;
            for (int i = 1; i < parameters.Length; i++)
            {
                args[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : Type.Missing;
            }

            _copyProxyToUdonMethod.Invoke(null, args);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[HoboRadio] 内蔵サイネージのUdonプロキシ同期に失敗しました: {ex.Message}");
        }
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
