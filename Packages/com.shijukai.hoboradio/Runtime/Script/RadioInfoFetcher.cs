using System;
using UdonSharp;
using UnityEngine;
using VRC.SDK3.StringLoading;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;
using TMPro;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class RadioInfoFetcher : UdonSharpBehaviour
{
    [Header("Settings")]
    [SerializeField] private VRCUrl[] infoUrls;
    [SerializeField] private TextMeshProUGUI masterTmp;
    [SerializeField] private HoboRadio_Controller radioController;
    [SerializeField] private float refreshInterval = 300f;

    [Header("Display Control")]
    [SerializeField] private GameObject displayRoot;
    [SerializeField] private GameObject scrollingRoot;
    [SerializeField] private UdonBehaviour scrollUdon;

    [Header("Options")]
    [SerializeField] private bool showClockWhenOff = false;

    [Header("Signage Control")]
    [Tooltip("連携する HoboRadio_Signage スクリプト（状態リセット用）")]
    [SerializeField] private HoboRadio_Signage signage;
    [Tooltip("ホログラム展開・表示切替の対象オブジェクト（例: HoboRadio_Signage/Object/Signage）")]
    [SerializeField] private Transform signageVisualRoot;
    [Tooltip("任意のフェード用 CanvasGroup（未設定時は signageVisualRoot 配下から自動取得を試みます。Canvas 側へのアタッチを推奨）")]
    [SerializeField] private CanvasGroup signageCanvasGroup;
    [Tooltip("情報端末側のサイネージ開閉インタラクト用オブジェクト（自動接近表示 ON 時は自動で非表示にします）")]
    [SerializeField] private GameObject signageToggleInteractTarget;
    [Tooltip("有効時は接近距離に入ると自動でサイネージを展開表示し、情報端末側のインタラクト判定を無効化します")]
    [SerializeField] private bool autoShowSignageOnApproach = false;
    [Tooltip("自動接近表示が有効なときにサイネージを展開する距離（m）")]
    [SerializeField] private float signageAutoShowDistance = 2.5f;
    [Tooltip("サイネージを自動で非表示にする離脱距離（m）")]
    [SerializeField] private float signageExitDistance = 4.0f;
    [Tooltip("プレイヤー距離を計測する間隔（秒）")]
    [SerializeField] private float signageDistanceCheckInterval = 0.3f;
    [Tooltip("距離計測の基準Transform（未設定時はサイネージの親オブジェクトまたは自身の位置を使用）")]
    [SerializeField] private Transform signageDistanceOrigin;
    [Tooltip("ホログラム展開アニメーション時間（秒）")]
    [SerializeField] private float signageOpenDuration = 0.3f;
    [Tooltip("ホログラム収納アニメーション時間（秒）")]
    [SerializeField] private float signageCloseDuration = 0.25f;
    [Tooltip("展開時に下から浮き上がる距離（m）")]
    [SerializeField] private float signageHologramRiseOffset = 0.05f;

    private float lastRequestTime = -10f;
    private bool isWaitingForRetry = false;
    private int lastClockSecond = -1;
    private bool isAutoRefreshScheduled = false; //AutoRefreshスケジュール管理用

    private bool _hasInitialized = false;

    // Signage Popup & Hologram State
    private Vector3 _signageBaseLocalPos;
    private Vector3 _signageBaseLocalScale = Vector3.one;
    private bool _isSignageOpen = false;
    private bool _isSignageAnimating = false;
    private float _signageAnimProgress = 0f;
    private float _signageNextDistanceCheckTime = 0f;
    private float _signageActiveExitDistance = 0f;

    void Start()
    {
        InitializeFetcher();
    }

    private void InitializeFetcher()
    {
        if (_hasInitialized) return;
        _hasInitialized = true;

        if (masterTmp != null) masterTmp.text = "";
        if (scrollUdon != null) scrollUdon.SendCustomEvent("ResetScroll");

        bool isPowerOn = radioController != null && radioController.radioPowerOn;
        if (!isPowerOn) ClearDisplay();

        InitializeSignage();
    }

    void Update()
    {
        UpdateSignageDistance();
        UpdateSignageAnimation();

        if (radioController == null) return;

        bool isPowerOn = radioController != null && radioController.radioPowerOn;
        if (!isPowerOn && showClockWhenOff && masterTmp != null)
        {
            DateTime jstTime = Networking.GetNetworkDateTime().AddHours(9);
            if (jstTime.Second != lastClockSecond)
            {
                lastClockSecond = jstTime.Second;
                masterTmp.text = $"{jstTime:HH:mm:ss}";
            }
        }
    }

    private void SetMasterAlpha(float alpha)
    {
        if (masterTmp != null)
        {
            Color c = masterTmp.color;
            c.a = alpha;
            masterTmp.color = c;
        }
    }

    public void ClearDisplay()
    {
        InitializeFetcher();

        if (showClockWhenOff)
        {
            if (displayRoot != null) displayRoot.SetActive(true);
            if (scrollingRoot != null) scrollingRoot.SetActive(false);

            if (masterTmp != null) masterTmp.gameObject.SetActive(true);
            SetMasterAlpha(1.0f);
        }
        else
        {
            if (displayRoot != null) displayRoot.SetActive(false);
        }
    }

    public void RequestUpdate()
    {
        InitializeFetcher();

        if (radioController == null || masterTmp == null) return;

        bool isPowerOn = radioController != null && radioController.radioPowerOn;
        if (!isPowerOn)
        {
            ClearDisplay();
            return;
        }

        // テープモード時の表示切り替え
        if (radioController.currentMode == 1)
        {
            UpdateTapeDisplay();
            return;
        }

        // 1. まずMasterを透明化（時計表示からの残像を防ぐ）
        SetMasterAlpha(0.0f);

        bool isWakingUp = (scrollingRoot != null && !scrollingRoot.activeSelf);

        // 2. 透明にした後に文字を更新
        masterTmp.text = " CONNECTING ... ";

        if (isWakingUp)
        {
            // 3. 表示ルートを有効化
            if (displayRoot != null) displayRoot.SetActive(true);
            if (scrollingRoot != null) scrollingRoot.SetActive(true);

            // 4. スクロール側にリセット命令（この中で A/B に文字がコピーされる）
            if (scrollUdon != null) scrollUdon.SendCustomEvent("ResetScroll");
        }

        if (infoUrls == null) return;

        if (Time.timeSinceLevelLoad - lastRequestTime < 5.5f)
        {
            if (!isWaitingForRetry)
            {
                isWaitingForRetry = true;
                SendCustomEventDelayedSeconds(nameof(RequestUpdate), 6f);
            }
            return;
        }

        isWaitingForRetry = false;
        lastRequestTime = Time.timeSinceLevelLoad;

        int currentIndex = radioController != null ? radioController.currentChannelIndex : -1;
        if (currentIndex >= 0 && currentIndex < infoUrls.Length)
        {
            VRCStringDownloader.LoadUrl(infoUrls[currentIndex], (IUdonEventReceiver)this);
        }

        //AutoRefreshがスケジュールされていない場合のみスケジュール
        if (!isAutoRefreshScheduled)
        {
            isAutoRefreshScheduled = true;
            SendCustomEventDelayedSeconds(nameof(AutoRefresh), refreshInterval);
        }
    }

    public void AutoRefresh()
    {
        isAutoRefreshScheduled = false;
        RequestUpdate();
    }

    public void UpdateTapeDisplay()
    {
        SetMasterAlpha(0.0f);

        HoboTape tape = radioController != null ? radioController.insertedTape : null;
        string title = (tape != null && !string.IsNullOrEmpty(tape.tapeTitle)) ? tape.tapeTitle : "Unknown Title";
        string artist = (tape != null && !string.IsNullOrEmpty(tape.tapeArtist)) ? tape.tapeArtist : "Unknown Group";

        masterTmp.text = $"[TAPE ] {title} - {artist} - Thank you for listening ! -";

        if (displayRoot != null) displayRoot.SetActive(true);
        if (scrollingRoot != null) scrollingRoot.SetActive(true);

        if (scrollUdon != null) scrollUdon.SendCustomEvent("ResetScroll");
    }

    public override void OnStringLoadSuccess(IVRCStringDownload result)
    {
        if (radioController != null && radioController.radioPowerOn)
        {
            string safeText = result.Result.Replace("\n", "").Replace("\r", "").Trim();

            if (masterTmp != null) masterTmp.text = $"[ON AIR ] {safeText} - Thank you for listening ! -";
        }
    }

    public override void OnStringLoadError(IVRCStringDownload result)
    {
        if (radioController != null && radioController.radioPowerOn)
        {
            if (masterTmp != null) masterTmp.text = " LOADING ERROR ... ";
        }
    }

    public void OnSignageToggle()
    {
        InitializeFetcher();

        if (autoShowSignageOnApproach || signageVisualRoot == null) return;

        SetSignageOpen(!_isSignageOpen);
    }

    private void InitializeSignage()
    {
        if (signageToggleInteractTarget != null)
        {
            signageToggleInteractTarget.SetActive(!autoShowSignageOnApproach);
        }

        if (signageVisualRoot == null) return;

        _signageBaseLocalPos = signageVisualRoot.localPosition;
        _signageBaseLocalScale = signageVisualRoot.localScale;

        if (signageCanvasGroup == null)
        {
            signageCanvasGroup = signageVisualRoot.GetComponentInChildren<CanvasGroup>(true);
        }

        _isSignageOpen = false;
        _isSignageAnimating = false;
        _signageAnimProgress = 0f;
        _signageActiveExitDistance = 0f;

        ApplySignageHologramPose(0f);
        signageVisualRoot.gameObject.SetActive(false);
        if (signage != null)
        {
            signage.SetSignageVisible(false);
        }
    }

    private void SetSignageOpen(bool open)
    {
        if (signageVisualRoot == null || _isSignageOpen == open) return;

        _isSignageOpen = open;
        _isSignageAnimating = true;

        if (open)
        {
            float baseExit = GetSignageEffectiveExitDistance();
            float distSqr = GetSignagePlayerDistanceSqr();
            if (distSqr >= 0f)
            {
                _signageActiveExitDistance = Mathf.Max(baseExit, Mathf.Sqrt(distSqr) + 1.0f);
            }
            else
            {
                _signageActiveExitDistance = baseExit;
            }

            if (!signageVisualRoot.gameObject.activeSelf)
            {
                ApplySignageHologramPose(_signageAnimProgress);
                signageVisualRoot.gameObject.SetActive(true);
            }
            if (signage != null)
            {
                signage.SetSignageVisible(true);
            }
        }
        else
        {
            _signageActiveExitDistance = 0f;
            if (signage != null)
            {
                signage.SetSignageVisible(false);
            }
        }
    }

    private void UpdateSignageDistance()
    {
        if (signageVisualRoot == null) return;
        if (!autoShowSignageOnApproach && !_isSignageOpen) return;

        float now = Time.timeSinceLevelLoad;
        if (now < _signageNextDistanceCheckTime) return;
        _signageNextDistanceCheckTime = now + Mathf.Max(0.1f, signageDistanceCheckInterval);

        float distSqr = GetSignagePlayerDistanceSqr();
        if (distSqr < 0f) return;

        float baseExit = GetSignageEffectiveExitDistance();

        if (_isSignageOpen)
        {
            float activeExit = Mathf.Max(baseExit, _signageActiveExitDistance);
            if (distSqr > activeExit * activeExit)
            {
                SetSignageOpen(false);
                return;
            }
        }

        if (autoShowSignageOnApproach)
        {
            float enterDist = Mathf.Max(0.1f, signageAutoShowDistance);
            if (!_isSignageOpen && distSqr <= enterDist * enterDist)
            {
                SetSignageOpen(true);
            }
        }
    }

    private void UpdateSignageAnimation()
    {
        if (!_isSignageAnimating || signageVisualRoot == null) return;

        if (_isSignageOpen)
        {
            float duration = Mathf.Max(0.05f, signageOpenDuration);
            _signageAnimProgress = Mathf.MoveTowards(_signageAnimProgress, 1f, Time.deltaTime / duration);
            ApplySignageHologramPose(_signageAnimProgress);

            if (_signageAnimProgress >= 1f)
            {
                _isSignageAnimating = false;
            }
        }
        else
        {
            float duration = Mathf.Max(0.05f, signageCloseDuration);
            _signageAnimProgress = Mathf.MoveTowards(_signageAnimProgress, 0f, Time.deltaTime / duration);
            ApplySignageHologramPose(_signageAnimProgress);

            if (_signageAnimProgress <= 0f)
            {
                _isSignageAnimating = false;
                signageVisualRoot.gameObject.SetActive(false);
                if (signage != null)
                {
                    signage.SetSignageVisible(false);
                }
            }
        }
    }

    private void ApplySignageHologramPose(float t)
    {
        if (signageVisualRoot == null) return;

        float clampedT = Mathf.Clamp01(t);

        if (clampedT >= 1f)
        {
            signageVisualRoot.localPosition = _signageBaseLocalPos;
            signageVisualRoot.localScale = _signageBaseLocalScale;
            if (signageCanvasGroup != null) signageCanvasGroup.alpha = 1f;
            return;
        }

        const float split = 0.35f;
        float xPhase = Mathf.Clamp01(clampedT / split);
        float yPhase = Mathf.Clamp01((clampedT - split) / (1f - split));

        float xInv = 1f - xPhase;
        float yInv = 1f - yPhase;
        float tInv = 1f - clampedT;

        float xEase = 1f - xInv * xInv * xInv;
        float yEase = 1f - yInv * yInv * yInv;
        float riseEase = 1f - tInv * tInv * tInv;

        float scaleX = Mathf.Lerp(0.02f, 1f, xEase);
        float scaleY = Mathf.Lerp(0.02f, 1f, yEase);

        signageVisualRoot.localScale = new Vector3(
            _signageBaseLocalScale.x * scaleX,
            _signageBaseLocalScale.y * scaleY,
            _signageBaseLocalScale.z
        );

        Vector3 pos = _signageBaseLocalPos;
        pos.y -= signageHologramRiseOffset * (1f - riseEase);
        signageVisualRoot.localPosition = pos;

        if (signageCanvasGroup != null)
        {
            signageCanvasGroup.alpha = clampedT <= 0f ? 0f : Mathf.Clamp01(clampedT * 1.4f);
        }
    }

    private float GetSignageEffectiveExitDistance()
    {
        float exitDist = Mathf.Max(0.5f, signageExitDistance);
        if (autoShowSignageOnApproach)
        {
            float minExit = Mathf.Max(0.1f, signageAutoShowDistance) + 0.5f;
            if (exitDist < minExit) exitDist = minExit;
        }
        return exitDist;
    }

    private float GetSignagePlayerDistanceSqr()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (!Utilities.IsValid(localPlayer)) return -1f;

        Vector3 playerPos = localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        Vector3 originPos = signageDistanceOrigin != null
            ? signageDistanceOrigin.position
            : (signageVisualRoot != null && signageVisualRoot.parent != null
                ? signageVisualRoot.parent.position
                : transform.position);

        return (playerPos - originPos).sqrMagnitude;
    }
}
