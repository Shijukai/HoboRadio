using UnityEngine;
using UnityEditor;

public static class Menu_Shijukai_Hoboradio
{
    // --- GUID定義 ---
    private const string GUID_GLOBAL = "222e3ff0c0a19b4489da092102f0744b";
    private const string GUID_GLOBAL_UI = "d944dba58ccf4b34fbff0783c8f57422";
    private const string GUID_LOCAL = "9ceb1a35aad7f114aa5acc520e50f4f8";
    private const string GUID_LOCAL_UI = "b6c378c68dde3af4d9f8acfc4dedc578";
    private const string GUID_INFO = "722f3715e10fc76409088b329bc2ab68";
    private const string GUID_SIGNAGE = "8cb6cab1725230b459a8180940d3392a";

    // Item List Global===========================================
    [MenuItem("GameObject/HoboRadio/Global/Radio_Global", false, 10)]
    static void Create_Global_Radio(MenuCommand cmd)
        => Create(cmd, GUID_GLOBAL);

    [MenuItem("GameObject/HoboRadio/Global/Radio_Global_UI", false, 11)]
    static void Create_Global_Radio_UI(MenuCommand cmd)
        => Create(cmd, GUID_GLOBAL_UI);

    // Item List Local=============================================
    [MenuItem("GameObject/HoboRadio/Local/Radio_Local", false, 20)]
    static void Create_Local_Radio(MenuCommand cmd)
        => Create(cmd, GUID_LOCAL);

    [MenuItem("GameObject/HoboRadio/Local/Radio_Local_UI", false, 21)]
    static void Create_Local_Radio_UI(MenuCommand cmd)
        => Create(cmd, GUID_LOCAL_UI);

    // Item List Information=======================================
    [MenuItem("GameObject/HoboRadio/Radio_Information", false, 30)]
    static void Create_Radio_Information(MenuCommand cmd)
    {
        // Hierarchyで選択されているオブジェクトを取得
        GameObject selectedObj = cmd.context as GameObject ?? Selection.activeGameObject;

        if (selectedObj == null)
        {
            EditorUtility.DisplayDialog("HoboRadio", "Hierarchy上でラジオ本体を選択した状態で実行してください。", "OK");
            return;
        }

        if (!TryFindRadioTarget(selectedObj, out GameObject radioContainer, out HoboRadio_Controller targetController))
        {
            EditorUtility.DisplayDialog("HoboRadio", "HoboRadio_Controllerが見つかりませんでした。ラジオ本体を選択してください。", "OK");
            return;
        }

        // プレハブの生成
        string path = AssetDatabase.GUIDToAssetPath(GUID_INFO);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError("Prefab not found: " + path);
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);

        // Radio_Globalと同じ階層に配置し、位置と回転を合わせる
        Transform finalParent = radioContainer.transform.parent;
        GameObjectUtility.SetParentAndAlign(instance, finalParent != null ? finalParent.gameObject : null);
        instance.transform.position = radioContainer.transform.position;
        instance.transform.rotation = radioContainer.transform.rotation;

        Undo.RegisterCreatedObjectUndo(instance, "Create Radio_Information");

        // --- 相互アタッチ処理 ---
        // 1. 配下の全コンポーネント（RadioInfoFetcher / HoboRadio_Signage）-> Radio_Root へ一括アタッチ
        int linkedToRadioCount = LinkRadioControllers(instance, targetController);
        bool linkedToRadio = linkedToRadioCount > 0;
        bool linkedToInfo = false;

        // 2. Radio_Root(Controller) -> OLED(RadioInfoFetcher) へのアタッチ
        Component infoUdon = null;
        RadioInfoFetcher fetcher = instance.GetComponentInChildren<RadioInfoFetcher>(true);
        if (fetcher != null)
        {
            infoUdon = fetcher.gameObject.GetComponent("UdonBehaviour");
        }

        // 予備として固定パスから取得
        if (infoUdon == null)
        {
            Transform fetcherTransform = instance.transform.Find("Script/Root");
            if (fetcherTransform != null)
            {
                infoUdon = fetcherTransform.GetComponent("UdonBehaviour");
            }
        }

        if (infoUdon != null)
        {
            SerializedObject soRadio = new SerializedObject(targetController);
            SerializedProperty propFetcher = soRadio.FindProperty("infoFetcher");

            if (propFetcher != null)
            {
                propFetcher.objectReferenceValue = infoUdon;
                soRadio.ApplyModifiedProperties();
                linkedToInfo = true;
            }
        }

        // 実行結果のログ出力
        if (linkedToRadio && linkedToInfo)
        {
            Debug.Log($"<color=cyan>[HoboRadio]</color> {radioContainer.name} と {instance.name} の相互アタッチが完了しました（radioController: {linkedToRadioCount}件）。");
        }
        else
        {
            Debug.LogWarning($"[HoboRadio] アタッチ不完全: Radio->Info({linkedToInfo}), Info->Radio({linkedToRadioCount}件)");
        }

        Selection.activeObject = instance;
    }

    [MenuItem("GameObject/HoboRadio/Radio_Signage", false, 31)]
    static void Create_Radio_Signage(MenuCommand cmd)
    {
        string path = AssetDatabase.GUIDToAssetPath(GUID_SIGNAGE);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError($"[HoboRadio] Prefab not found for GUID: {GUID_SIGNAGE}. 名前変更ではなく「削除して作り直し」をしていませんか？");
            return;
        }

        GameObject selectedObj = cmd.context as GameObject ?? Selection.activeGameObject;
        bool hasRadio = TryFindRadioTarget(selectedObj, out GameObject radioContainer, out HoboRadio_Controller targetController);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);

        if (hasRadio)
        {
            Transform finalParent = radioContainer.transform.parent;
            GameObjectUtility.SetParentAndAlign(instance, finalParent != null ? finalParent.gameObject : null);
            instance.transform.position = radioContainer.transform.position;
            instance.transform.rotation = radioContainer.transform.rotation;

            Undo.RegisterCreatedObjectUndo(instance, "Create Radio_Signage");

            int linkedCount = LinkRadioControllers(instance, targetController);
            if (linkedCount > 0)
            {
                Debug.Log($"<color=cyan>[HoboRadio]</color> {radioContainer.name} に {instance.name} をリンクして配置しました。");
            }
            else
            {
                Debug.LogWarning($"[HoboRadio] {instance.name} に radioController を持つコンポーネントが見つかりませんでした。");
            }
        }
        else
        {
            GameObjectUtility.SetParentAndAlign(instance, cmd.context as GameObject);
            Undo.RegisterCreatedObjectUndo(instance, "Create Radio_Signage");
            Debug.Log($"<color=cyan>[HoboRadio]</color> {instance.name} を未接続（常時オフライン表示）状態で配置しました。ラジオと連動させる場合は Inspector から連動するラジオ本体を設定してください。");
        }

        Selection.activeObject = instance;
    }

    private static bool TryFindRadioTarget(GameObject selectedObj, out GameObject radioContainer, out HoboRadio_Controller targetController)
    {
        radioContainer = null;
        targetController = null;

        if (selectedObj == null) return false;

        HoboRadio_Controller directController = selectedObj.GetComponent<HoboRadio_Controller>();
        if (directController != null)
        {
            targetController = directController;
            radioContainer = selectedObj.transform.parent != null ? selectedObj.transform.parent.gameObject : selectedObj;
            return true;
        }

        Transform rootTrans = selectedObj.transform.Find("Radio_Root");
        if (rootTrans != null)
        {
            HoboRadio_Controller rootController = rootTrans.GetComponent<HoboRadio_Controller>();
            if (rootController != null)
            {
                targetController = rootController;
                radioContainer = selectedObj;
                return true;
            }
        }

        foreach (Transform child in selectedObj.transform)
        {
            HoboRadio_Controller childController = child.GetComponent<HoboRadio_Controller>();
            if (childController != null)
            {
                targetController = childController;
                radioContainer = selectedObj;
                return true;
            }
        }

        return false;
    }

    private static int LinkRadioControllers(GameObject instance, HoboRadio_Controller targetController)
    {
        if (instance == null || targetController == null) return 0;

        int linkedCount = 0;
        var monos = instance.GetComponentsInChildren<MonoBehaviour>(true);
        foreach (var mono in monos)
        {
            if (mono == null) continue;
            SerializedObject so = new SerializedObject(mono);
            SerializedProperty prop = so.FindProperty("radioController");
            if (prop != null)
            {
                prop.objectReferenceValue = targetController;
                so.ApplyModifiedProperties();
                linkedCount++;
            }
        }

        return linkedCount;
    }

    // 汎用生成処理
    static void Create(MenuCommand cmd, string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError($"[HoboRadio] Prefab not found for GUID: {guid}. 名前変更ではなく「削除して作り直し」をしていませんか？");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        GameObjectUtility.SetParentAndAlign(instance, cmd.context as GameObject);
        Undo.RegisterCreatedObjectUndo(instance, "Create hoboradio Prefab");
        Selection.activeObject = instance;
    }
}