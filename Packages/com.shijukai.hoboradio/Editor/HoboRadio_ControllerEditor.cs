#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

[CustomEditor(typeof(HoboRadio_Controller))]
public class HoboRadio_ControllerEditor : Editor
{
    // 開発時にすべてのエディターで内部設定を表示したい場合は true に書き換えます
    public static bool isDebugMode = false;

    private Texture2D logoTexture;

    private void OnEnable()
    {
        logoTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.shijukai.hoboradio/Runtime/Material/UI/HoboRadio_Logo.png");
    }

    public static void DrawLogo(Texture2D logoTexture, string fallbackTitle)
    {
        EditorGUILayout.Space(5);
        if (logoTexture != null)
        {
            float cropTop = 0.15f;
            float cropBottom = 0.2f;
            float croppedHeightRatio = 1f - cropTop - cropBottom;

            float aspect = (float)logoTexture.width / (logoTexture.height * croppedHeightRatio);
            float maxHeight = 120f;

            Rect totalRect = GUILayoutUtility.GetRect(EditorGUIUtility.currentViewWidth - 30f, maxHeight);

            float drawHeight = totalRect.height;
            float drawWidth = drawHeight * aspect;

            if (drawWidth > totalRect.width)
            {
                drawWidth = totalRect.width;
                drawHeight = drawWidth / aspect;
            }

            float drawX = totalRect.x + (totalRect.width - drawWidth) * 0.5f;
            float drawY = totalRect.y + (totalRect.height - drawHeight) * 0.5f;
            Rect drawRect = new Rect(drawX, drawY, drawWidth, drawHeight);

            Rect texCoords = new Rect(0f, cropBottom, 1f, croppedHeightRatio);
            GUI.DrawTextureWithTexCoords(drawRect, logoTexture, texCoords);
        }
        else
        {
            EditorGUILayout.LabelField(fallbackTitle, EditorStyles.boldLabel);
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // ヘッダー・ロゴ表示
        DrawLogo(logoTexture, "Hobo Radio Controller");

        EditorGUILayout.Space(10);

        // カード風ボックスUI領域
        EditorGUILayout.BeginVertical(GUI.skin.box);
        EditorGUILayout.LabelField("基本設定 (Basic Settings)", EditorStyles.boldLabel);
        EditorGUILayout.Space(2);

        EditorGUI.BeginChangeCheck();
        SerializedProperty isGlobalProp = serializedObject.FindProperty("isGlobal");
        EditorGUILayout.PropertyField(isGlobalProp);
        bool isGlobalChanged = EditorGUI.EndChangeCheck();

        EditorGUILayout.PropertyField(serializedObject.FindProperty("radioPowerOn"));
        SerializedProperty channelProp = serializedObject.FindProperty("currentChannelIndex");
        if (channelProp != null)
        {
            int maxChannel = Mathf.Max(1, HoboRadio_Controller.ChannelCount);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("--- デフォルトチャンネル設定 ---", EditorStyles.boldLabel);

            Rect rect = EditorGUILayout.GetControlRect();
            GUIContent label = new GUIContent("Current Channel", channelProp.tooltip);
            label = EditorGUI.BeginProperty(rect, label, channelProp);
            bool prevMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = channelProp.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int displayChannel = EditorGUI.IntSlider(rect, label, channelProp.intValue + 1, 1, maxChannel);
            if (EditorGUI.EndChangeCheck())
            {
                channelProp.intValue = Mathf.Clamp(displayChannel - 1, 0, maxChannel - 1);
            }
            EditorGUI.showMixedValue = prevMixed;
            EditorGUI.EndProperty();
        }
        EditorGUILayout.PropertyField(serializedObject.FindProperty("masterVolume"));
        EditorGUILayout.EndVertical();

        // 開発者モード時のみ内部設定を表示
        if (isDebugMode)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox("開発者モードが有効です。", MessageType.Info);
            DrawPropertiesExcluding(serializedObject, "m_Script", "isGlobal", "radioPowerOn", "currentChannelIndex", "masterVolume");
        }

        serializedObject.ApplyModifiedProperties();

        if (isGlobalChanged)
        {
            HoboRadio_HierarchyMonitor.CheckSyncState(HoboRadio_SyncSettingsWindow.TriggerType.Changed);
        }
    }
}

[CustomEditor(typeof(HoboTape))]
public class HoboTapeEditor : Editor
{
    private static bool showDeveloperSettings = false;
    private Texture2D logoTexture;

    private void OnEnable()
    {
        logoTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.shijukai.hoboradio/Runtime/Material/UI/HoboRadio_Logo.png");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        HoboRadio_ControllerEditor.DrawLogo(logoTexture, "Hobo Tape");

        EditorGUILayout.Space(10);

        SerializedProperty titleProp = serializedObject.FindProperty("tapeTitle");
        SerializedProperty artistProp = serializedObject.FindProperty("tapeArtist");
        SerializedProperty urlProp = serializedObject.FindProperty("tapeUrl");

        // 通常表示領域（表示専用・URL非表示）
        EditorGUILayout.BeginVertical(GUI.skin.box);
        EditorGUILayout.LabelField("テープ情報 (Tape Info)", EditorStyles.boldLabel);
        EditorGUILayout.Space(2);

        EditorGUILayout.LabelField("タイトル", string.IsNullOrEmpty(titleProp.stringValue) ? "(未設定)" : titleProp.stringValue);
        EditorGUILayout.LabelField("サークル・制作団体", string.IsNullOrEmpty(artistProp.stringValue) ? "(未設定)" : artistProp.stringValue);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // 配布団体用プルダウン領域
        showDeveloperSettings = EditorGUILayout.Foldout(showDeveloperSettings, "Developer Only", true);
        if (showDeveloperSettings)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(titleProp, new GUIContent("タイトル"));
            EditorGUILayout.PropertyField(artistProp, new GUIContent("サークル・制作団体"));
            EditorGUILayout.PropertyField(urlProp, new GUIContent("テープURL"));
            EditorGUI.indentLevel--;
        }

        // 一括デバッグモード有効時のみ完全隠蔽パラメータを表示
        if (HoboRadio_ControllerEditor.isDebugMode)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox("開発者モードが有効です。", MessageType.Info);
            DrawPropertiesExcluding(serializedObject, "m_Script", "tapeTitle", "tapeArtist", "tapeUrl");
        }

        serializedObject.ApplyModifiedProperties();
    }
}

[CustomEditor(typeof(HoboRadio_Signage))]
public class HoboRadio_SignageEditor : Editor
{
    private Texture2D logoTexture;

    private void OnEnable()
    {
        logoTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.shijukai.hoboradio/Runtime/Material/UI/HoboRadio_Logo.png");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        HoboRadio_ControllerEditor.DrawLogo(logoTexture, "Hobo Radio Signage");

        EditorGUILayout.Space(10);

        SerializedProperty radioControllerProp = serializedObject.FindProperty("radioController");
        SerializedProperty disableRadioLinkProp = serializedObject.FindProperty("disableRadioLink");
        SerializedProperty enableApproachProp = serializedObject.FindProperty("enableApproachHighRes");
        SerializedProperty approachDistProp = serializedObject.FindProperty("approachHighResDistance");
        SerializedProperty exitDistProp = serializedObject.FindProperty("exitDistance");
        SerializedProperty maxCacheProp = serializedObject.FindProperty("maxHighResCache");

        // 基本設定ボックス
        EditorGUILayout.BeginVertical(GUI.skin.box);
        EditorGUILayout.LabelField("基本設定 (Basic Settings)", EditorStyles.boldLabel);
        EditorGUILayout.Space(2);

        bool isLinkDisabled = false;
        if (disableRadioLinkProp != null)
        {
            EditorGUILayout.PropertyField(disableRadioLinkProp, new GUIContent("ラジオ連動を無効化", disableRadioLinkProp.tooltip));
            isLinkDisabled = !disableRadioLinkProp.hasMultipleDifferentValues && disableRadioLinkProp.boolValue;
        }

        if (radioControllerProp != null)
        {
            EditorGUI.BeginDisabledGroup(isLinkDisabled);
            EditorGUILayout.PropertyField(radioControllerProp, new GUIContent("連動するラジオ本体", radioControllerProp.tooltip));
            EditorGUI.EndDisabledGroup();

            if (isLinkDisabled)
            {
                EditorGUILayout.HelpBox("ラジオ連動が無効化されているため、常時オフライン表示（番組表一覧など）として動作します。", MessageType.Info);
            }
            else if (!radioControllerProp.hasMultipleDifferentValues && radioControllerProp.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox("ラジオ本体が未設定のため、常時オフライン表示（番組表一覧など）として動作します。", MessageType.Info);
            }
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(6);

        // 表示・距離設定ボックス
        EditorGUILayout.BeginVertical(GUI.skin.box);
        EditorGUILayout.LabelField("表示・距離設定 (Display & Distance)", EditorStyles.boldLabel);
        EditorGUILayout.Space(2);

        bool showApproachDist = false;
        if (enableApproachProp != null)
        {
            EditorGUILayout.PropertyField(enableApproachProp, new GUIContent("接近時に自動で高画質化", enableApproachProp.tooltip));
            showApproachDist = enableApproachProp.boolValue;
        }

        if (showApproachDist && approachDistProp != null)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(approachDistProp, new GUIContent("高画質化する接近距離 (m)", approachDistProp.tooltip));
            EditorGUI.indentLevel--;
        }

        if (exitDistProp != null)
        {
            EditorGUILayout.PropertyField(exitDistProp, new GUIContent("離脱距離 (m)", exitDistProp.tooltip));
        }

        if (maxCacheProp != null)
        {
            EditorGUILayout.PropertyField(maxCacheProp, new GUIContent("高画質キャッシュ上限枚数", maxCacheProp.tooltip));
        }
        EditorGUILayout.EndVertical();

        // 開発者モード時のみ内部設定を表示
        if (HoboRadio_ControllerEditor.isDebugMode)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox("開発者モードが有効です。", MessageType.Info);
            if (!showApproachDist && approachDistProp != null)
            {
                EditorGUILayout.PropertyField(approachDistProp);
            }
            DrawPropertiesExcluding(
                serializedObject,
                "m_Script",
                "radioController",
                "disableRadioLink",
                "enableApproachHighRes",
                "approachHighResDistance",
                "exitDistance",
                "maxHighResCache"
            );
        }

        serializedObject.ApplyModifiedProperties();
    }
}

[CustomEditor(typeof(RadioInfoFetcher))]
public class RadioInfoFetcherEditor : Editor
{
    private Texture2D logoTexture;

    private void OnEnable()
    {
        logoTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.shijukai.hoboradio/Runtime/Material/UI/HoboRadio_Logo.png");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        HoboRadio_ControllerEditor.DrawLogo(logoTexture, "Radio Info Fetcher");

        EditorGUILayout.Space(10);

        SerializedProperty radioControllerProp = serializedObject.FindProperty("radioController");
        SerializedProperty showClockProp = serializedObject.FindProperty("showClockWhenOff");
        SerializedProperty autoShowProp = serializedObject.FindProperty("autoShowSignageOnApproach");
        SerializedProperty autoShowDistProp = serializedObject.FindProperty("signageAutoShowDistance");
        SerializedProperty exitDistProp = serializedObject.FindProperty("signageExitDistance");

        // 基本設定ボックス
        EditorGUILayout.BeginVertical(GUI.skin.box);
        EditorGUILayout.LabelField("基本設定 (Basic Settings)", EditorStyles.boldLabel);
        EditorGUILayout.Space(2);

        bool radioControllerChanged = false;
        if (radioControllerProp != null)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(radioControllerProp, new GUIContent("連動するラジオ本体", radioControllerProp.tooltip));
            radioControllerChanged = EditorGUI.EndChangeCheck();
        }

        if (showClockProp != null)
        {
            EditorGUILayout.PropertyField(showClockProp, new GUIContent("電源OFF時に時計を表示", showClockProp.tooltip));
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(6);

        // サイネージ表示設定ボックス
        EditorGUILayout.BeginVertical(GUI.skin.box);
        EditorGUILayout.LabelField("サイネージ表示設定 (Signage Settings)", EditorStyles.boldLabel);
        EditorGUILayout.Space(2);

        bool showAutoDist = false;
        if (autoShowProp != null)
        {
            EditorGUILayout.PropertyField(autoShowProp, new GUIContent("接近時にサイネージを自動表示", autoShowProp.tooltip));
            showAutoDist = autoShowProp.boolValue;
        }

        if (showAutoDist)
        {
            if (autoShowDistProp != null)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(autoShowDistProp, new GUIContent("自動表示する接近距離 (m)", autoShowDistProp.tooltip));
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.HelpBox("接近自動表示が有効なため、情報端末側のサイネージ開閉インタラクト判定は実行時に自動で無効化されます。", MessageType.Info);
        }

        if (exitDistProp != null)
        {
            EditorGUILayout.PropertyField(exitDistProp, new GUIContent("サイネージを閉じる離脱距離 (m)", exitDistProp.tooltip));
        }

        List<UnityEngine.Object> linkedSignages = new List<UnityEngine.Object>();
        for (int i = 0; i < targets.Length; i++)
        {
            RadioInfoFetcher fetcher = targets[i] as RadioInfoFetcher;
            if (fetcher == null) continue;
            SerializedObject fetcherSO = new SerializedObject(fetcher);
            SerializedProperty targetSignageProp = fetcherSO.FindProperty("signage");
            if (targetSignageProp != null)
            {
                HoboRadio_Signage linkedSignage = targetSignageProp.objectReferenceValue as HoboRadio_Signage;
                if (linkedSignage != null && !linkedSignages.Contains(linkedSignage))
                {
                    linkedSignages.Add(linkedSignage);
                }
            }
        }

        if (linkedSignages.Count > 0)
        {
            SerializedObject signageSO = new SerializedObject(linkedSignages.ToArray());
            signageSO.Update();
            SerializedProperty disableLinkProp = signageSO.FindProperty("disableRadioLink");
            if (disableLinkProp != null)
            {
                EditorGUILayout.PropertyField(disableLinkProp, new GUIContent("内蔵サイネージのラジオ連動を無効化", disableLinkProp.tooltip));
                bool applied = signageSO.ApplyModifiedProperties();

                if (!disableLinkProp.hasMultipleDifferentValues && disableLinkProp.boolValue)
                {
                    EditorGUILayout.HelpBox("内蔵サイネージのラジオ連動が無効化されているため、サイネージは常時オフライン表示（番組表一覧など）として動作します。", MessageType.Info);
                }
                else if (applied && !disableLinkProp.hasMultipleDifferentValues && !disableLinkProp.boolValue)
                {
                    for (int i = 0; i < targets.Length; i++)
                    {
                        RadioInfoFetcher fetcher = targets[i] as RadioInfoFetcher;
                        if (fetcher == null) continue;
                        SerializedObject fetcherSO = new SerializedObject(fetcher);
                        SerializedProperty fRadioProp = fetcherSO.FindProperty("radioController");
                        SerializedProperty fSignageProp = fetcherSO.FindProperty("signage");
                        HoboRadio_Controller targetRadio = fRadioProp != null ? fRadioProp.objectReferenceValue as HoboRadio_Controller : null;
                        HoboRadio_Signage linkedSignage = fSignageProp != null ? fSignageProp.objectReferenceValue as HoboRadio_Signage : null;
                        if (targetRadio == null || linkedSignage == null) continue;

                        SerializedObject singleSignageSO = new SerializedObject(linkedSignage);
                        SerializedProperty sRadioProp = singleSignageSO.FindProperty("radioController");
                        if (sRadioProp != null && sRadioProp.objectReferenceValue == null)
                        {
                            sRadioProp.objectReferenceValue = targetRadio;
                            singleSignageSO.ApplyModifiedProperties();
                        }
                    }
                }
            }
        }
        EditorGUILayout.EndVertical();

        // 開発者モード時のみ内部設定を表示
        if (HoboRadio_ControllerEditor.isDebugMode)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox("開発者モードが有効です。", MessageType.Info);
            if (!showAutoDist && autoShowDistProp != null)
            {
                EditorGUILayout.PropertyField(autoShowDistProp);
            }
            DrawPropertiesExcluding(
                serializedObject,
                "m_Script",
                "radioController",
                "showClockWhenOff",
                "autoShowSignageOnApproach",
                "signageAutoShowDistance",
                "signageExitDistance"
            );
        }

        HoboRadio_Controller[] previousRadios = null;
        if (radioControllerChanged && radioControllerProp != null)
        {
            previousRadios = new HoboRadio_Controller[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                RadioInfoFetcher fetcher = targets[i] as RadioInfoFetcher;
                if (fetcher == null) continue;
                SerializedObject fetcherSO = new SerializedObject(fetcher);
                SerializedProperty prevProp = fetcherSO.FindProperty("radioController");
                if (prevProp != null)
                {
                    previousRadios[i] = prevProp.objectReferenceValue as HoboRadio_Controller;
                }
            }
        }

        serializedObject.ApplyModifiedProperties();

        if (radioControllerChanged && radioControllerProp != null && previousRadios != null)
        {
            HoboRadio_Controller nextRadio = radioControllerProp.objectReferenceValue as HoboRadio_Controller;

            for (int i = 0; i < targets.Length; i++)
            {
                RadioInfoFetcher fetcher = targets[i] as RadioInfoFetcher;
                if (fetcher == null) continue;

                SerializedObject fetcherSO = new SerializedObject(fetcher);
                SerializedProperty targetSignageProp = fetcherSO.FindProperty("signage");
                if (targetSignageProp != null)
                {
                    HoboRadio_Signage linkedSignage = targetSignageProp.objectReferenceValue as HoboRadio_Signage;
                    if (linkedSignage != null)
                    {
                        SerializedObject signageSO = new SerializedObject(linkedSignage);
                        SerializedProperty signageRadioProp = signageSO.FindProperty("radioController");
                        if (signageRadioProp != null)
                        {
                            signageRadioProp.objectReferenceValue = nextRadio;
                            signageSO.ApplyModifiedProperties();
                        }
                    }
                }

                HoboRadio_Controller prevRadio = previousRadios[i];
                if (prevRadio == nextRadio) continue;

                Component fetcherUdon = fetcher.gameObject.GetComponent("UdonBehaviour");
                if (fetcherUdon == null) continue;

                if (prevRadio != null)
                {
                    SerializedObject prevRadioSO = new SerializedObject(prevRadio);
                    SerializedProperty prevFetcherProp = prevRadioSO.FindProperty("infoFetcher");
                    if (prevFetcherProp != null && prevFetcherProp.objectReferenceValue == fetcherUdon)
                    {
                        prevFetcherProp.objectReferenceValue = null;
                        prevRadioSO.ApplyModifiedProperties();
                    }
                }

                if (nextRadio != null)
                {
                    SerializedObject nextRadioSO = new SerializedObject(nextRadio);
                    SerializedProperty nextFetcherProp = nextRadioSO.FindProperty("infoFetcher");
                    if (nextFetcherProp != null && nextFetcherProp.objectReferenceValue != fetcherUdon)
                    {
                        nextFetcherProp.objectReferenceValue = fetcherUdon;
                        nextRadioSO.ApplyModifiedProperties();
                    }
                }
            }
        }
    }
}

[InitializeOnLoad]
public static class HoboRadio_HierarchyMonitor
{
    private static HashSet<int> knownInstanceIDs = new HashSet<int>();
    private static bool isInitialized = false;
    private static bool isCheckPending = false;

    static HoboRadio_HierarchyMonitor()
    {
        EditorApplication.hierarchyChanged += OnHierarchyChanged;
        UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode += (c, n) => ResetMonitor();
        UnityEditor.SceneManagement.EditorSceneManager.newSceneCreated += (s, st, m) => ResetMonitor();
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += (s, m) => ResetMonitor();
    }

    private static void ResetMonitor()
    {
        knownInstanceIDs.Clear();
        List<HoboRadio_Controller> validRadios = GetValidObjects<HoboRadio_Controller>();
        List<HoboTape> validTapes = GetValidObjects<HoboTape>();

        foreach (var r in validRadios) knownInstanceIDs.Add(r.gameObject.GetInstanceID());
        foreach (var t in validTapes) knownInstanceIDs.Add(t.gameObject.GetInstanceID());

        isInitialized = true;
    }

    public static List<T> GetValidObjects<T>() where T : Component
    {
        T[] rawObjects = Object.FindObjectsOfType<T>(true);
        List<T> validObjects = new List<T>();
        foreach (var obj in rawObjects)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(obj.gameObject)) continue;
            if (EditorUtility.IsPersistent(obj.gameObject)) continue;
            if ((obj.gameObject.hideFlags & HideFlags.HideInHierarchy) != 0) continue;
            if (!obj.gameObject.scene.IsValid() || !obj.gameObject.scene.isLoaded) continue;
            if (obj.gameObject.scene.name == "Preview Scene") continue;
            validObjects.Add(obj);
        }
        return validObjects;
    }

    private static void OnHierarchyChanged()
    {
        if (Application.isPlaying) return;
        if (isCheckPending) return;

        isCheckPending = true;
        EditorApplication.update += MonitorDragAndDrop;
    }

    private static void MonitorDragAndDrop()
    {
        // ドラッグ＆ドロップ中はプレビュー用の仮オブジェクトが存在するため、操作の完了（参照クリア）を待機する
        if (DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0)
        {
            return;
        }

        // D&Dが完全に終了したら監視を解除し、判定処理を実行
        EditorApplication.update -= MonitorDragAndDrop;

        PerformHierarchyCheck();
    }

    private static void PerformHierarchyCheck()
    {
        isCheckPending = false;

        List<HoboRadio_Controller> validRadios = GetValidObjects<HoboRadio_Controller>();
        List<HoboTape> validTapes = GetValidObjects<HoboTape>();

        List<GameObject> validObjects = new List<GameObject>();
        foreach (var r in validRadios) validObjects.Add(r.gameObject);
        foreach (var t in validTapes) validObjects.Add(t.gameObject);

        // 初回ロード時は現在のオブジェクトIDを記録して終了
        if (!isInitialized)
        {
            foreach (var go in validObjects)
            {
                knownInstanceIDs.Add(go.GetInstanceID());
            }
            isInitialized = true;
            return;
        }

        bool hasNewPlaced = false;
        HashSet<int> currentIDs = new HashSet<int>();

        foreach (var go in validObjects)
        {
            int id = go.GetInstanceID();

            if (!knownInstanceIDs.Contains(id))
            {
                if (IsSelectedOrChildOfSelected(go))
                {
                    hasNewPlaced = true;
                }
                // 選択状態に関わらず、一度検出したオブジェクトは既知として登録し後からの誤発火を防ぐ
                currentIDs.Add(id);
            }
            else
            {
                currentIDs.Add(id);
            }
        }

        knownInstanceIDs = currentIDs;

        if (hasNewPlaced)
        {
            CheckSyncState(HoboRadio_SyncSettingsWindow.TriggerType.Placed);
        }
    }

    private static bool IsSelectedOrChildOfSelected(GameObject go)
    {
        GameObject[] selectedObjects = Selection.gameObjects;
        if (selectedObjects == null || selectedObjects.Length == 0) return false;

        Transform t = go.transform;
        while (t != null)
        {
            foreach (var sel in selectedObjects)
            {
                if (t.gameObject == sel) return true;
            }
            t = t.parent;
        }
        return false;
    }

    public static GameObject GetSyncTarget(HoboTape tape)
    {
        SerializedObject tapeSO = new SerializedObject(tape);
        SerializedProperty targetProp = tapeSO.FindProperty("targetTransform");

        if (targetProp != null && targetProp.objectReferenceValue != null)
        {
            Transform t = targetProp.objectReferenceValue as Transform;
            return t.gameObject;
        }

        return tape.gameObject;
    }

    public static void CheckSyncState(HoboRadio_SyncSettingsWindow.TriggerType triggerType)
    {
        List<HoboRadio_Controller> radios = GetValidObjects<HoboRadio_Controller>();
        List<HoboTape> tapes = GetValidObjects<HoboTape>();

        if (radios.Count == 0) return;

        bool hasGlobal = false;
        bool hasLocal = false;

        foreach (var r in radios)
        {
            SerializedObject radioSO = new SerializedObject(r);
            SerializedProperty isGlobalProp = radioSO.FindProperty("isGlobal");
            if (isGlobalProp != null)
            {
                if (isGlobalProp.boolValue) hasGlobal = true;
                else hasLocal = true;
            }
        }

        List<HoboTape> targetTapes = new List<HoboTape>();

        if (hasGlobal && hasLocal)
        {
            targetTapes.AddRange(tapes);

            if (targetTapes.Count > 0)
            {
                HoboRadio_SyncSettingsWindow.ShowWindow(true, targetTapes, true, triggerType);
            }
            else if (EditorWindow.HasOpenInstances<HoboRadio_SyncSettingsWindow>())
            {
                EditorWindow.GetWindow<HoboRadio_SyncSettingsWindow>().Close();
            }
        }
        else
        {
            bool isGlobal = hasGlobal;
            foreach (var t in tapes)
            {
                GameObject syncTarget = GetSyncTarget(t);
                VRC.SDK3.Components.VRCObjectSync syncComp = syncTarget.GetComponent<VRC.SDK3.Components.VRCObjectSync>();

                if ((isGlobal && syncComp == null) || (!isGlobal && syncComp != null))
                {
                    targetTapes.Add(t);
                }
            }

            if (targetTapes.Count > 0)
            {
                HoboRadio_SyncSettingsWindow.ShowWindow(isGlobal, targetTapes, false, triggerType);
            }
            else if (EditorWindow.HasOpenInstances<HoboRadio_SyncSettingsWindow>())
            {
                EditorWindow.GetWindow<HoboRadio_SyncSettingsWindow>().Close();
            }
        }
    }
}
#endif
