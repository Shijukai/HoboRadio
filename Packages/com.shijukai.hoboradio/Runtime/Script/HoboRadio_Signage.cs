using System;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using VRC.SDK3.Data;
using VRC.SDK3.Image;
using VRC.SDK3.StringLoading;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class HoboRadio_Signage : UdonSharpBehaviour
{
    private const int DefaultSlotCount = 18;
    private const int DefaultChannelCount = 5;
    private const int OfflineStateIndex = -1;
    private const float JsonInFlightTimeout = 60.0f;
    private const int MaxJsonRetryCount = 3;
    private const string LoadingTextJson = "LOADING ...";
    private const string LoadingTextJsonFailed = "LOAD FAILED";
    private const string LoadingTextSdImage = "LOADING SD IMAGE...";
    private const string LoadingTextHdImage = "LOADING HD IMAGE...";

    [Header("--- 連携・表示UI設定 ---")]
    [SerializeField] private HoboRadio_Controller radioController;
    [Tooltip("有効時はラジオ本体が設定されていても連動を無効化し、常時オフライン表示（番組表一覧など）として動作します")]
    [SerializeField] private bool disableRadioLink = false;
    [SerializeField] private RawImage targetImage;
    [SerializeField] private Texture2D defaultFallbackTexture;
    [Tooltip("Allow Untrusted URLs がオフのため読み込みが拒否されたときに表示する案内画像（未設定時は defaultFallbackTexture を使用）")]
    [SerializeField] private Texture2D untrustedUrlTexture;
    [Tooltip("0以下の場合は起動時のRectTransform横幅を基準にします")]
    [SerializeField] private float fixedDisplayWidth = 0f;
    [Tooltip("基準枠の縦横比（幅÷高さ）。3:4基準枠は0.75。これより縦長な画像は基準枠の高さ上限に収めて左右余白を設けます")]
    [SerializeField] private float baseFrameAspect = 0.75f;
    [Tooltip("読み込み中表示の親オブジェクト（表示切り替え用。未設定時は loadingText の GameObject を使用）")]
    [SerializeField] private GameObject loadingRoot;
    [SerializeField] private TextMeshProUGUI loadingText;
    [Tooltip("手動操作モード中に表示する左右送りボタンの親オブジェクト（通常時は自動非表示）")]
    [SerializeField] private GameObject navigationRoot;
    [Tooltip("通常時にインタラクトを受け付けるオブジェクト（例: Col_Interact）。手動操作モード中は非表示にし、離脱時に再表示します")]
    [SerializeField] private GameObject interactTarget;

    [Header("--- 固定URL設定（最大18スロット） ---")]
    [SerializeField]
    private VRCUrl[] lowResUrls = new VRCUrl[]
    {
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/low/ch1.png"), // 0: CH1 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/low/ch2.png"), // 1: CH2 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/low/ch3.png"), // 2: CH3 番組表（予約枠）
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/low/ch4.png"), // 3: CH4 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/low/ch1.png"),     // 4: CH1 放送中ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/low/ch2.png"),     // 5: CH2 放送中ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/low/ch3.png"),     // 6: CH3 共通ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/low/ch4.png"),     // 7: CH4 放送中ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/low/1.png"),         // 8: 広告枠1
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/low/2.png"),         // 9: 広告枠2
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/low/3.png"),         // 10: 広告枠3
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/low/4.png"),         // 11: 広告枠4
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/low/1.png"),     // 12: 自由枠1
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/low/2.png"),     // 13: 自由枠2
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/low/3.png"),     // 14: 自由枠3
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/low/4.png"),     // 15: 自由枠4
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/low/ch5.png"), // 16: CH5 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/low/ch5.png"),     // 17: CH5 放送中ポスター
    };
    [Tooltip("未設定（空）または軽量版と同一URLの場合は軽量版テクスチャを共有します")]
    [SerializeField]
    private VRCUrl[] highResUrls = new VRCUrl[]
    {
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/ch1.png"),     // 0: CH1 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/ch2.png"),     // 1: CH2 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/ch3.png"),     // 2: CH3 番組表（予約枠）
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/ch4.png"),     // 3: CH4 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/ch1.png"),         // 4: CH1 放送中ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/ch2.png"),         // 5: CH2 放送中ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/ch3.png"),         // 6: CH3 共通ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/ch4.png"),         // 7: CH4 放送中ポスター
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/1.png"),             // 8: 広告枠1
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/2.png"),             // 9: 広告枠2
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/3.png"),             // 10: 広告枠3
        new VRCUrl("https://site.shijukairadio.com/media/world/ads/4.png"),             // 11: 広告枠4
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/1.png"),         // 12: 自由枠1
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/2.png"),         // 13: 自由枠2
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/3.png"),         // 14: 自由枠3
        new VRCUrl("https://site.shijukairadio.com/media/world/posters/4.png"),         // 15: 自由枠4
        new VRCUrl("https://site.shijukairadio.com/media/world/timetable/ch5.png"),     // 16: CH5 番組表
        new VRCUrl("https://site.shijukairadio.com/media/world/onair/ch5.png"),         // 17: CH5 放送中ポスター
    };

    [Header("--- JSONメタデータ連携（正式経路） ---")]
    [Tooltip("全チャンネル（ch1〜）およびofflineをまとめたJSONのURL")]
    [SerializeField] private VRCUrl signageJsonUrl = new VRCUrl("https://site.shijukairadio.com/media/world/signage.json");
    [SerializeField] private float defaultSlideInterval = 10.0f;
    [SerializeField] private float jsonFetchDelay = 3.0f;
    [Tooltip("signage.json の定期ポーリング間隔（秒）")]
    [SerializeField] private float jsonPollingInterval = 180.0f;

    [Header("--- 暫定制御設定（JSON未設定・暫定運用時） ---")]
    [Tooltip("有効時はJSON取得を行わず、以下のInspector設定を使用します（JSON URL未設定時も自動適用）")]
    [SerializeField] private bool useInspectorPreset = false;

    [SerializeField] private int[] ch1Slots = new int[] { 0 };
    [SerializeField] private int[] ch2Slots = new int[] { 1 };
    [SerializeField] private int[] ch3Slots = new int[] { 6 };
    [SerializeField] private int[] ch4Slots = new int[] { 3 };
    [SerializeField] private int[] ch5Slots = new int[] { 16 };

    [Tooltip("電源OFF・テープ再生時に表示するスロット番号（現在利用可能な1・2・4・5CH番組表）")]
    [SerializeField] private int[] offlineSlots = new int[] { 0, 1, 3, 16 };

    [Header("--- メモリ・通信・操作パラメータ ---")]
    [Tooltip("閲覧中にVRAMへ保持する高画質テクスチャの最大枚数")]
    [SerializeField] private int maxHighResCache = 8;
    [Tooltip("離脱後に高画質テクスチャを解放するまでの猶予時間（秒）。0以下で即時解放します")]
    [SerializeField] private float highResReleaseDelay = 5.0f;
    [SerializeField] private float imageDownloadInterval = 5.5f;

    [Header("--- 距離・接近判定設定 ---")]
    [Tooltip("有効時はプレイヤーが接近距離内に入ると自動で高画質版を読み込みます")]
    [SerializeField] private bool enableApproachHighRes = true;
    [Tooltip("接近時に高画質版を自動読み込みする距離（m）")]
    [SerializeField] private float approachHighResDistance = 2.5f;
    [Tooltip("離脱とみなす距離（m）。この距離より離れると手動モード解除・インタラクト復活・高画質解放を行います")]
    [SerializeField] private float exitDistance = 4.0f;
    [Tooltip("プレイヤー距離を計測する間隔（秒）")]
    [SerializeField] private float distanceCheckInterval = 0.3f;
    [Tooltip("距離計測の基準Transform（未設定時はTarget Imageの位置を使用）")]
    [SerializeField] private Transform distanceOrigin;

    // Slot Metadata & Image Cache
    private int _slotCount = DefaultSlotCount;
    private bool[] _slotAvailable;
    private string[] _slotKnownRevision;

    private Texture2D[] _lowResTextures;
    private IVRCImageDownload[] _lowResDownloads;
    private bool[] _lowResFailed;
    private bool[] _lowResTransientFailed;
    private bool[] _lowResNeedsRefresh;
    private float[] _lowResRefreshAt;

    private Texture2D[] _highResTextures;
    private IVRCImageDownload[] _highResDownloads;
    private float[] _highResLastUsedTime;
    private bool[] _highResFailed;
    private bool[] _highResTransientFailed;
    private float[] _highResRefreshAt;

    private VRCImageDownloader _imageDownloader;
    private IVRCImageDownload _activeImageDownload;
    private int _downloadingSlot = -1;
    private bool _downloadingHighRes = false;
    private string _downloadingRevision = "";
    private bool _isUntrustedProbeDownload = false;
    private float _lastImageRequestTime = -10f;

    // JSON Cache & Unified Scheduler
    private string _cachedJsonString = "";
    private bool _hasFetchedJson = false;
    private bool _hasLoadedSlotMetadata = false;
    private float _lastStringRequestTime = -10f;
    private bool _isJsonRequestPending = false;
    private bool _isJsonInFlight = false;
    private float _jsonInFlightStartTime = 0f;
    private float _jsonScheduledTime = 0f;
    private int _jsonRetryCount = 0;
    private bool _isJsonLoadFailed = false;
    private int _lastServerHour = -1;

    // Allow Untrusted URLs Block State
    private bool _isUntrustedBlocked = false;
    private bool _pendingUntrustedProbe = false;

    // Slide Rotation State
    private int[] _activeSlots = new int[0];
    private float[] _activeIntervals = new float[0];
    private int _currentSlideIndex = 0;
    private float _slideTimer = 0f;
    private float _initialWidth = 100f;

    // Radio & Interaction State
    private int _lastRadioStateIndex = -999;
    private bool _isPlayerNear = false;
    private bool _isManualMode = false;
    private bool _isSignageVisible = true;
    private float _lastInteractTime = -10f;
    private float _nextDistanceCheckTime = 0f;
    private float _manualExitDistance = 0f;
    private bool _isHighResReleasePending = false;
    private float _highResReleaseAt = 0f;

    private void Start()
    {
        InitializeSlotArrays();
        _imageDownloader = new VRCImageDownloader();

        if (targetImage != null)
        {
            _initialWidth = targetImage.rectTransform.sizeDelta.x;
            if (_initialWidth <= 0f) _initialWidth = 100f;
        }

        ApplyTextureToUI(defaultFallbackTexture);
        SetManualModeUi(false);

        DateTime serverTime = Networking.GetNetworkDateTime();
        _lastServerHour = serverTime.Hour;

        int initialState = GetCurrentRadioStateIndex();
        _lastRadioStateIndex = initialState;
        OnRadioStateChanged(initialState);
    }

    private void InitializeSlotArrays()
    {
        int lowLen = lowResUrls != null ? lowResUrls.Length : 0;
        int highLen = highResUrls != null ? highResUrls.Length : 0;
        _slotCount = Mathf.Max(DefaultSlotCount, Mathf.Max(lowLen, highLen));

        _slotAvailable = new bool[_slotCount];
        _slotKnownRevision = new string[_slotCount];

        _lowResTextures = new Texture2D[_slotCount];
        _lowResDownloads = new IVRCImageDownload[_slotCount];
        _lowResFailed = new bool[_slotCount];
        _lowResTransientFailed = new bool[_slotCount];
        _lowResNeedsRefresh = new bool[_slotCount];
        _lowResRefreshAt = new float[_slotCount];

        _highResTextures = new Texture2D[_slotCount];
        _highResDownloads = new IVRCImageDownload[_slotCount];
        _highResLastUsedTime = new float[_slotCount];
        _highResFailed = new bool[_slotCount];
        _highResTransientFailed = new bool[_slotCount];
        _highResRefreshAt = new float[_slotCount];

        for (int i = 0; i < _slotCount; i++)
        {
            _slotAvailable[i] = true;
            _slotKnownRevision[i] = "";
        }
    }

    private void OnDestroy()
    {
        if (_activeImageDownload != null)
        {
            _activeImageDownload.Dispose();
            _activeImageDownload = null;
        }

        DisposeAllHighRes();

        if (_lowResDownloads != null)
        {
            for (int i = 0; i < _lowResDownloads.Length; i++)
            {
                DisposeLowResSlot(i);
            }
        }

        if (_imageDownloader != null)
        {
            _imageDownloader.Dispose();
            _imageDownloader = null;
        }
    }

    private void Update()
    {
        // 0. 1時間ごとの定期更新監視（サーバー時刻の正時基準）
        DateTime serverTime = Networking.GetNetworkDateTime();
        int currentHr = serverTime.Hour;
        int currentMin = serverTime.Minute;

        if (_lastServerHour == -1)
        {
            _lastServerHour = currentHr;
        }

        if (currentMin == 0 && _lastServerHour != currentHr)
        {
            _lastServerHour = currentHr;
            if (!_isUntrustedBlocked)
            {
                ScheduleHourlyRefresh();
            }
        }

        // 1. ラジオ本体状態の監視（電源・モード・チャンネル）
        int currentState = GetCurrentRadioStateIndex();
        if (currentState != _lastRadioStateIndex)
        {
            _lastRadioStateIndex = currentState;
            OnRadioStateChanged(currentState);
        }

        // 2. プレイヤー距離による接近・離脱判定（0.3秒間隔で間引き計測）
        UpdatePlayerDistance();

        // 2.5. 離脱後の高画質キャッシュ遅延解放チェック
        if (_isHighResReleasePending && !_isPlayerNear && !_isManualMode && Time.timeSinceLevelLoad >= _highResReleaseAt)
        {
            DisposeAllHighRes();
        }

        // 3. JSON取得キューの処理（音声・文字情報通信優先のため遅延＋レート制限遵守）
        ProcessJsonQueue();

        // 4. 画像ダウンロードキューの処理（5.5秒間隔で1枚ずつ取得）
        ProcessImageQueue();

        // 5. 自動ローテーションタイマー
        if (!_isManualMode && _activeSlots.Length > 1)
        {
            _slideTimer += Time.deltaTime;
            float interval = (_currentSlideIndex < _activeIntervals.Length && _activeIntervals[_currentSlideIndex] > 0f)
                ? _activeIntervals[_currentSlideIndex]
                : defaultSlideInterval;

            if (_slideTimer >= interval)
            {
                _slideTimer = 0f;
                int nextIdx = FindNextDisplayableSlideIndex((_currentSlideIndex + 1) % _activeSlots.Length);
                if (nextIdx >= 0)
                {
                    _currentSlideIndex = nextIdx;
                }
                DisplayCurrentSlide();
            }
        }
    }

    public void OnSignageInteract()
    {
        if (!IsDisplayActive()) return;

        if (_isUntrustedBlocked)
        {
            if (Time.timeSinceLevelLoad - _lastInteractTime < imageDownloadInterval) return;
            _lastInteractTime = Time.timeSinceLevelLoad;
            RetryAfterUntrustedBlock();
            return;
        }

        if (_isJsonLoadFailed && !_hasFetchedJson)
        {
            if (_isJsonInFlight || Time.timeSinceLevelLoad - _lastInteractTime < imageDownloadInterval) return;
            _lastInteractTime = Time.timeSinceLevelLoad;
            RetryJsonFetchManually();
            return;
        }

        if (_activeSlots.Length == 0 || FindNextDisplayableSlideIndex(0) < 0) return;

        _isManualMode = true;
        _lastInteractTime = Time.timeSinceLevelLoad;
        _slideTimer = 0f;
        CancelHighResRelease();
        UpdateManualExitDistance();
        SetManualModeUi(true);
        DisplayCurrentSlide();
    }

    public void OnSignagePrev()
    {
        if (!IsDisplayActive() || _isUntrustedBlocked || !HasMultipleDisplayableSlides()) return;

        _isManualMode = true;
        _lastInteractTime = Time.timeSinceLevelLoad;
        _slideTimer = 0f;
        CancelHighResRelease();
        SetManualModeUi(true);

        int prevIdx = FindPrevDisplayableSlideIndex((_currentSlideIndex - 1 + _activeSlots.Length) % _activeSlots.Length);
        if (prevIdx >= 0)
        {
            _currentSlideIndex = prevIdx;
        }
        DisplayCurrentSlide();
    }

    public void OnSignageNext()
    {
        if (!IsDisplayActive() || _isUntrustedBlocked || !HasMultipleDisplayableSlides()) return;

        _isManualMode = true;
        _lastInteractTime = Time.timeSinceLevelLoad;
        _slideTimer = 0f;
        CancelHighResRelease();
        SetManualModeUi(true);

        int nextIdx = FindNextDisplayableSlideIndex((_currentSlideIndex + 1) % _activeSlots.Length);
        if (nextIdx >= 0)
        {
            _currentSlideIndex = nextIdx;
        }
        DisplayCurrentSlide();
    }

    public void ResetInteractionState()
    {
        ExitInteractionAndApproach();
    }

    public void SetSignageVisible(bool visible)
    {
        if (_isSignageVisible == visible) return;
        _isSignageVisible = visible;

        if (visible)
        {
            _nextDistanceCheckTime = 0f;
        }
        else if (_isPlayerNear || _isManualMode)
        {
            ExitInteractionAndApproach();
        }
        else
        {
            SetManualModeUi(false);
        }
    }

    private bool IsDisplayActive()
    {
        if (!_isSignageVisible) return false;
        if (targetImage != null && !targetImage.gameObject.activeInHierarchy) return false;
        return true;
    }

    private void ExitInteractionAndApproach()
    {
        bool changed = _isPlayerNear || _isManualMode;
        _isPlayerNear = false;
        _isManualMode = false;
        _manualExitDistance = 0f;
        SetManualModeUi(false);
        ScheduleHighResRelease();
        if (changed)
        {
            DisplayCurrentSlide();
        }
    }

    private void UpdatePlayerDistance()
    {
        if (!IsDisplayActive())
        {
            if (_isPlayerNear || _isManualMode)
            {
                ExitInteractionAndApproach();
            }
            return;
        }

        if (!enableApproachHighRes && !_isPlayerNear && !_isManualMode) return;

        float now = Time.timeSinceLevelLoad;
        if (now < _nextDistanceCheckTime) return;
        _nextDistanceCheckTime = now + Mathf.Max(0.1f, distanceCheckInterval);

        float distSqr = GetPlayerDistanceSqr();
        if (distSqr < 0f) return;

        float baseExit = GetEffectiveExitDistance();

        // 離脱判定（接近中または手動操作モード中）
        if (_isPlayerNear || _isManualMode)
        {
            float activeExit = _isManualMode ? Mathf.Max(baseExit, _manualExitDistance) : baseExit;
            if (distSqr > activeExit * activeExit)
            {
                ExitInteractionAndApproach();
                return;
            }
        }

        // 接近による自動高画質読み込み判定
        if (enableApproachHighRes)
        {
            float enterDist = Mathf.Max(0.1f, approachHighResDistance);
            if (!_isPlayerNear && distSqr <= enterDist * enterDist)
            {
                _isPlayerNear = true;
                CancelHighResRelease();
                DisplayCurrentSlide();
            }
        }
        else if (_isPlayerNear)
        {
            _isPlayerNear = false;
            if (!_isManualMode)
            {
                ScheduleHighResRelease();
            }
            DisplayCurrentSlide();
        }
    }

    private void UpdateManualExitDistance()
    {
        float baseExit = GetEffectiveExitDistance();
        float distSqr = GetPlayerDistanceSqr();
        if (distSqr >= 0f)
        {
            float currentDist = Mathf.Sqrt(distSqr);
            _manualExitDistance = Mathf.Max(baseExit, currentDist + 1.0f);
        }
        else
        {
            _manualExitDistance = baseExit;
        }
    }

    private float GetEffectiveExitDistance()
    {
        float exitDist = Mathf.Max(0.5f, exitDistance);
        if (enableApproachHighRes)
        {
            float minExit = Mathf.Max(0.1f, approachHighResDistance) + 0.5f;
            if (exitDist < minExit) exitDist = minExit;
        }
        return exitDist;
    }

    private float GetPlayerDistanceSqr()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (!Utilities.IsValid(localPlayer)) return -1f;

        Vector3 playerPos = localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        Vector3 originPos = distanceOrigin != null
            ? distanceOrigin.position
            : (targetImage != null ? targetImage.transform.position : transform.position);

        return (playerPos - originPos).sqrMagnitude;
    }

    private void SetManualModeUi(bool isManual)
    {
        bool showNavigation = isManual && HasMultipleDisplayableSlides();
        if (navigationRoot != null && navigationRoot.activeSelf != showNavigation)
        {
            navigationRoot.SetActive(showNavigation);
        }

        if (interactTarget != null && interactTarget.activeSelf == isManual)
        {
            interactTarget.SetActive(!isManual);
        }
    }

    private bool HasMultipleDisplayableSlides()
    {
        int count = _activeSlots.Length;
        if (count <= 1) return false;

        int firstSlot = -1;
        for (int i = 0; i < count; i++)
        {
            int slot = _activeSlots[i];
            if (!IsSlotDisplayable(slot)) continue;

            if (firstSlot < 0)
            {
                firstSlot = slot;
            }
            else if (slot != firstSlot)
            {
                return true;
            }
        }

        return false;
    }

    private int GetCurrentRadioStateIndex()
    {
        if (disableRadioLink || radioController == null || !radioController.radioPowerOn || radioController.currentMode != 0)
        {
            return OfflineStateIndex;
        }

        int ch = radioController.currentChannelIndex;
        int channelCount = (radioController.channels != null && radioController.channels.Length > 0)
            ? radioController.channels.Length
            : DefaultChannelCount;
        if (ch < 0 || ch >= channelCount) return OfflineStateIndex;
        return ch;
    }

    private void OnRadioStateChanged(int stateIndex)
    {
        bool hasValidJsonUrl = signageJsonUrl != null && !string.IsNullOrEmpty(signageJsonUrl.Get());

        if (useInspectorPreset || !hasValidJsonUrl)
        {
            _isJsonRequestPending = false;
            ApplyInspectorPreset(stateIndex);
            return;
        }

        // 取得済みJSONがあればローカルから該当系統を即座に適用
        if (!string.IsNullOrEmpty(_cachedJsonString))
        {
            TryApplyJsonForState(_cachedJsonString, stateIndex, false);
            return;
        }

        // 未取得時は暫定プリセットによるフライング取得を行わず、フォールバック表示のままJSON取得を待機
        SetSlideDeck(new int[0], new float[0]);

        if (!_hasFetchedJson && !_isJsonRequestPending && !_isJsonInFlight && !_isUntrustedBlocked)
        {
            float initialDelay = ComputeInitialJsonFetchDelay();
            ScheduleJsonFetch(Time.timeSinceLevelLoad + initialDelay, true);
            UpdateLoadingIndicator();
        }
    }

    private float ComputeInitialJsonFetchDelay()
    {
        float delay = Mathf.Max(0f, jsonFetchDelay);
        DateTime serverTime = Networking.GetNetworkDateTime();

        // 正時00分00〜14秒に入室した場合は、正時更新（6〜15秒後）と初回取得を1回に統合して取りこぼしを防止
        if (serverTime.Minute == 0 && serverTime.Second < 15)
        {
            float targetSec = UnityEngine.Random.Range(6f, 15f);
            float waitToHourly = targetSec - serverTime.Second;
            if (waitToHourly > delay)
            {
                delay = waitToHourly;
            }
        }

        return delay;
    }

    private void ScheduleHourlyRefresh()
    {
        bool hasValidJsonUrl = signageJsonUrl != null && !string.IsNullOrEmpty(signageJsonUrl.Get());
        if (!useInspectorPreset && hasValidJsonUrl)
        {
            // Controller/Fetcherの正時通信（0〜5秒）およびレート制限（5秒）との競合回避
            // 定期ポーリングより早い時刻へ上書きすることで重複リクエストを防止
            _isJsonRequestPending = false;
            ScheduleJsonFetch(Time.timeSinceLevelLoad + UnityEngine.Random.Range(6f, 15f), true);
            return;
        }

        // Inspectorプリセット運用時のみ全スロットの再取得を予約
        for (int i = 0; i < _slotCount; i++)
        {
            _lowResNeedsRefresh[i] = _lowResTextures[i] != null;
            _lowResRefreshAt[i] = 0f;
            _lowResFailed[i] = false;
            _lowResTransientFailed[i] = false;
        }
        DisposeAllHighRes();
        DisplayCurrentSlide();
    }

    private void ScheduleJsonFetch(float targetTime, bool resetRetry)
    {
        bool hasValidJsonUrl = signageJsonUrl != null && !string.IsNullOrEmpty(signageJsonUrl.Get());
        if (useInspectorPreset || !hasValidJsonUrl || _isUntrustedBlocked) return;

        if (resetRetry)
        {
            _jsonRetryCount = 0;
        }

        if (!_isJsonRequestPending || targetTime < _jsonScheduledTime)
        {
            _jsonScheduledTime = targetTime;
            _isJsonRequestPending = true;
        }
    }

    private void ScheduleNextPeriodicPolling()
    {
        float pollingInterval = Mathf.Max(30.0f, jsonPollingInterval);
        ScheduleJsonFetch(Time.timeSinceLevelLoad + pollingInterval, true);
    }

    private void ProcessJsonQueue()
    {
        if (_isUntrustedBlocked) return;

        if (_isJsonInFlight)
        {
            if (Time.timeSinceLevelLoad - _jsonInFlightStartTime >= JsonInFlightTimeout)
            {
                _isJsonInFlight = false;
                if (!_hasFetchedJson)
                {
                    _isJsonLoadFailed = true;
                }
                ScheduleNextPeriodicPolling();
                UpdateLoadingIndicator();
            }
            return;
        }

        if (!_isJsonRequestPending) return;
        if (Time.timeSinceLevelLoad < _jsonScheduledTime) return;
        if (Time.timeSinceLevelLoad - _lastStringRequestTime < 5.5f) return;

        if (signageJsonUrl == null || string.IsNullOrEmpty(signageJsonUrl.Get()))
        {
            _isJsonRequestPending = false;
            return;
        }

        // 正時直前（59分55秒以降）の定期ポーリングはスキップし、直後の正時再取得（00分6〜15秒）へ統合
        if (_hasFetchedJson)
        {
            DateTime serverTime = Networking.GetNetworkDateTime();
            if (serverTime.Minute == 59 && serverTime.Second >= 55)
            {
                _isJsonRequestPending = false;
                return;
            }
        }

        _isJsonRequestPending = false;
        _isJsonInFlight = true;
        _isJsonLoadFailed = false;
        _jsonInFlightStartTime = Time.timeSinceLevelLoad;
        _lastStringRequestTime = Time.timeSinceLevelLoad;
        UpdateLoadingIndicator();
        VRCStringDownloader.LoadUrl(signageJsonUrl, (IUdonEventReceiver)this);
    }

    public override void OnStringLoadSuccess(IVRCStringDownload result)
    {
        _isJsonInFlight = false;

        if (result == null || string.IsNullOrEmpty(result.Result))
        {
            Debug.LogWarning("[HoboRadio_Signage] JSON Load Error: empty response.");
            HandleJsonFetchFailure(false);
            return;
        }

        if (useInspectorPreset)
        {
            UpdateLoadingIndicator();
            return;
        }

        if (!TryApplyJsonForState(result.Result, _lastRadioStateIndex, true))
        {
            Debug.LogWarning("[HoboRadio_Signage] JSON Parse Error: invalid JSON response.");
            HandleJsonFetchFailure(false);
            return;
        }

        _hasFetchedJson = true;
        _isUntrustedBlocked = false;
        _isJsonLoadFailed = false;
        _pendingUntrustedProbe = false;
        _jsonRetryCount = 0;
        _cachedJsonString = result.Result;

        UpdateLoadingIndicator();
        ScheduleNextPeriodicPolling();
    }

    public override void OnStringLoadError(IVRCStringDownload result)
    {
        _isJsonInFlight = false;

        int errorCode = result != null ? result.ErrorCode : -1;
        string errorMessage = (result != null && result.Error != null) ? result.Error : "Unknown";
        Debug.LogWarning($"[HoboRadio_Signage] JSON Load Error: code={errorCode}, error={errorMessage}");

        if (IsStringAccessDenied(errorMessage))
        {
            SetUntrustedBlocked(true);
            return;
        }

        HandleJsonFetchFailure(errorCode == 0);
    }

    private void HandleJsonFetchFailure(bool allowUntrustedProbe)
    {
        bool hasValidJsonUrl = signageJsonUrl != null && !string.IsNullOrEmpty(signageJsonUrl.Get());
        if (!useInspectorPreset && hasValidJsonUrl)
        {
            if (_jsonRetryCount < MaxJsonRetryCount)
            {
                _jsonRetryCount++;
                _isJsonLoadFailed = false;
                ScheduleJsonFetch(Time.timeSinceLevelLoad + 10.0f, false);
            }
            else
            {
                // 公式ドキュメントにOnStringLoadErrorの文言仕様がないため、未取得かつHTTPコード0連続失敗時のみ画像1枚でAccessDeniedを検証
                if (!_hasFetchedJson && allowUntrustedProbe)
                {
                    _pendingUntrustedProbe = true;
                }
                if (!_hasFetchedJson)
                {
                    _isJsonLoadFailed = true;
                }
                ScheduleNextPeriodicPolling();
            }
        }

        UpdateLoadingIndicator();
    }

    private bool IsStringAccessDenied(string errorMessage)
    {
        if (string.IsNullOrEmpty(errorMessage)) return false;

        string lower = errorMessage.ToLower();
        return lower.Contains("untrusted")
            || lower.Contains("access denied")
            || lower.Contains("accessdenied")
            || lower.Contains("not allowed")
            || lower.Contains("denied");
    }

    private void SetUntrustedBlocked(bool blocked)
    {
        _isUntrustedBlocked = blocked;
        if (blocked)
        {
            _isJsonRequestPending = false;
            _isJsonLoadFailed = false;
            _pendingUntrustedProbe = false;
            _isManualMode = false;
            _manualExitDistance = 0f;
            SetManualModeUi(false);
            DisposeAllHighRes();
        }
        DisplayCurrentSlide();
    }

    private void RetryAfterUntrustedBlock()
    {
        _isUntrustedBlocked = false;
        _isJsonLoadFailed = false;
        _pendingUntrustedProbe = false;

        for (int i = 0; i < _slotCount; i++)
        {
            _lowResFailed[i] = false;
            _lowResTransientFailed[i] = false;
            _highResFailed[i] = false;
            _highResTransientFailed[i] = false;
        }

        bool hasValidJsonUrl = signageJsonUrl != null && !string.IsNullOrEmpty(signageJsonUrl.Get());
        if (!useInspectorPreset && hasValidJsonUrl)
        {
            ScheduleJsonFetch(Time.timeSinceLevelLoad, true);
        }
        DisplayCurrentSlide();
    }

    private void RetryJsonFetchManually()
    {
        _isJsonLoadFailed = false;
        _pendingUntrustedProbe = false;
        ScheduleJsonFetch(Time.timeSinceLevelLoad, true);
        UpdateLoadingIndicator();
    }

    private string GetStateJsonKey(int stateIndex)
    {
        if (stateIndex < 0) return "offline";
        return $"ch{stateIndex + 1}";
    }

    private bool TryApplyJsonForState(string jsonStr, int stateIndex, bool clearTransientFailures)
    {
        if (!VRCJson.TryDeserializeFromJson(jsonStr, out DataToken rootToken)) return false;
        if (rootToken.TokenType != TokenType.DataDictionary) return false;

        DataDictionary rootDict = rootToken.DataDictionary;
        float fallbackInterval = defaultSlideInterval;

        if (TryGetNumber(rootDict, "defaultInterval", out double defIntVal))
        {
            float parsedDef = (float)defIntVal;
            if (parsedDef > 0f) fallbackInterval = parsedDef;
        }

        // 1. トップレベル slots 配列から全スロットの available / revision / cacheSeconds を一括読み取り
        bool[] parsedAvailable = new bool[_slotCount];
        string[] parsedRevision = new string[_slotCount];
        float[] parsedCacheSeconds = new float[_slotCount];
        bool hasSlotsArray = rootDict.TryGetValue("slots", TokenType.DataList, out DataToken slotsToken);

        for (int i = 0; i < _slotCount; i++)
        {
            parsedAvailable[i] = !hasSlotsArray;
            parsedRevision[i] = "";
            parsedCacheSeconds[i] = 0f;
        }

        if (hasSlotsArray)
        {
            DataList slotsList = slotsToken.DataList;
            int metaCount = slotsList.Count;
            for (int i = 0; i < metaCount; i++)
            {
                if (!slotsList.TryGetValue(i, TokenType.DataDictionary, out DataToken metaToken)) continue;
                DataDictionary metaDict = metaToken.DataDictionary;

                if (!TryGetNumber(metaDict, "slot", out double slotNum)) continue;
                int slot = (int)slotNum;
                if (slot < 0 || slot >= _slotCount) continue;

                if (metaDict.TryGetValue("available", TokenType.Boolean, out DataToken availToken))
                {
                    parsedAvailable[slot] = availToken.Boolean;
                }

                string rev = ExtractRevisionString(metaDict, "revision");
                if (!string.IsNullOrEmpty(rev))
                {
                    parsedRevision[slot] = rev;
                }

                if (TryGetNumber(metaDict, "cacheSeconds", out double cacheNum) && cacheNum >= 0.0)
                {
                    parsedCacheSeconds[slot] = (float)cacheNum;
                }
            }
        }

        // 2. 現在系統の表示配列を読み取り、表示配列側の revision / cacheSeconds があれば上書き優先
        string stateKey = GetStateJsonKey(stateIndex);
        if (!rootDict.TryGetValue(stateKey, TokenType.DataList, out DataToken slidesToken))
        {
            ApplyParsedSlotMetadata(parsedAvailable, parsedRevision, parsedCacheSeconds, clearTransientFailures);
            SetSlideDeck(new int[0], new float[0]);
            return true;
        }

        DataList slidesList = slidesToken.DataList;
        int rawCount = slidesList.Count;
        int[] tempSlots = new int[rawCount];
        float[] tempIntervals = new float[rawCount];
        int validCount = 0;

        for (int i = 0; i < rawCount; i++)
        {
            if (!slidesList.TryGetValue(i, TokenType.DataDictionary, out DataToken itemToken)) continue;
            DataDictionary itemDict = itemToken.DataDictionary;

            if (!TryGetNumber(itemDict, "slot", out double slotNum)) continue;
            int slot = (int)slotNum;
            if (slot < 0 || slot >= _slotCount) continue;

            // 表示配列側に revision / cacheSeconds がある場合は上書き優先
            string slideRev = ExtractRevisionString(itemDict, "revision");
            if (!string.IsNullOrEmpty(slideRev))
            {
                parsedRevision[slot] = slideRev;
            }
            if (TryGetNumber(itemDict, "cacheSeconds", out double slideCacheNum) && slideCacheNum >= 0.0)
            {
                parsedCacheSeconds[slot] = (float)slideCacheNum;
            }

            // available: false のスロットは取得・表示対象外としてガード
            if (!parsedAvailable[slot]) continue;

            float interval = fallbackInterval;
            if (TryGetNumber(itemDict, "interval", out double intVal))
            {
                float parsedInt = (float)intVal;
                if (parsedInt > 0f) interval = parsedInt;
            }

            tempSlots[validCount] = slot;
            tempIntervals[validCount] = interval;
            validCount++;
        }

        // 3. 全スロットのメタデータ差分・キャッシュ待機・破棄を反映してからデッキを適用
        ApplyParsedSlotMetadata(parsedAvailable, parsedRevision, parsedCacheSeconds, clearTransientFailures);

        int[] finalSlots = new int[validCount];
        float[] finalIntervals = new float[validCount];
        if (validCount > 0)
        {
            Array.Copy(tempSlots, finalSlots, validCount);
            Array.Copy(tempIntervals, finalIntervals, validCount);
        }

        SetSlideDeck(finalSlots, finalIntervals);
        return true;
    }

    private void ApplyParsedSlotMetadata(bool[] parsedAvailable, string[] parsedRevision, float[] parsedCacheSeconds, bool clearTransientFailures)
    {
        float now = Time.timeSinceLevelLoad;

        for (int i = 0; i < _slotCount; i++)
        {
            bool prevAvailable = _slotAvailable[i];
            bool nextAvailable = parsedAvailable[i];
            string prevRev = _slotKnownRevision[i];
            string nextRev = parsedRevision[i];
            float cacheSec = Mathf.Max(0f, parsedCacheSeconds[i]);

            _slotAvailable[i] = nextAvailable;

            if (!nextAvailable)
            {
                _slotKnownRevision[i] = "";
                _lowResNeedsRefresh[i] = false;
                _lowResRefreshAt[i] = 0f;
                _lowResFailed[i] = false;
                _lowResTransientFailed[i] = false;
                _highResTransientFailed[i] = false;
                _highResRefreshAt[i] = 0f;
                DisposeHighResSlot(i);
                DisposeLowResSlot(i);
                continue;
            }

            bool revisionChanged = !string.IsNullOrEmpty(prevRev)
                && !string.IsNullOrEmpty(nextRev)
                && prevRev != nextRev;

            if (revisionChanged)
            {
                // revision変化時は高画質キャッシュを破棄し、失敗フラグをリセットしてcacheSeconds後に再取得
                DisposeHighResSlot(i);
                _lowResFailed[i] = false;
                _lowResTransientFailed[i] = false;
                _highResFailed[i] = false;
                _highResTransientFailed[i] = false;
                _highResRefreshAt[i] = now + cacheSec;

                if (_lowResTextures[i] != null)
                {
                    _lowResNeedsRefresh[i] = true;
                    _lowResRefreshAt[i] = now + cacheSec;
                }
                else
                {
                    _lowResNeedsRefresh[i] = false;
                    _lowResRefreshAt[i] = now + cacheSec;
                }
            }
            else if (_hasLoadedSlotMetadata && !prevAvailable && nextAvailable)
            {
                // 非配信から配信開始へ遷移した場合、失敗フラグをリセット（直前失敗時のみcacheSeconds待機）
                bool wasFailed = _lowResFailed[i];
                _lowResFailed[i] = false;
                _lowResTransientFailed[i] = false;
                _highResFailed[i] = false;
                _highResTransientFailed[i] = false;
                _lowResNeedsRefresh[i] = _lowResTextures[i] != null;
                _lowResRefreshAt[i] = wasFailed ? (now + cacheSec) : 0f;
                _highResRefreshAt[i] = wasFailed ? (now + cacheSec) : 0f;
            }
            else if (clearTransientFailures)
            {
                // 定期取得時に一時的な通信エラーだった枠のみ再試行可能に戻す
                if (_lowResFailed[i] && _lowResTransientFailed[i])
                {
                    _lowResFailed[i] = false;
                    _lowResTransientFailed[i] = false;
                    if (_lowResTextures[i] != null)
                    {
                        _lowResNeedsRefresh[i] = true;
                    }
                }
                if (_highResFailed[i] && _highResTransientFailed[i])
                {
                    _highResFailed[i] = false;
                    _highResTransientFailed[i] = false;
                }
            }

            if (!string.IsNullOrEmpty(nextRev))
            {
                _slotKnownRevision[i] = nextRev;
            }
        }

        _hasLoadedSlotMetadata = true;
    }

    private bool TryGetNumber(DataDictionary dict, string key, out double value)
    {
        value = 0.0;
        if (dict == null || !dict.TryGetValue(key, out DataToken token)) return false;

        switch (token.TokenType)
        {
            case TokenType.Double:
                value = token.Double;
                return true;
            case TokenType.Float:
                value = token.Float;
                return true;
            case TokenType.Int:
                value = token.Int;
                return true;
            case TokenType.Long:
                value = token.Long;
                return true;
            default:
                return false;
        }
    }

    private string ExtractRevisionString(DataDictionary dict, string key)
    {
        if (dict == null || !dict.TryGetValue(key, out DataToken token)) return "";

        switch (token.TokenType)
        {
            case TokenType.String:
                return token.String != null ? token.String : "";
            case TokenType.Double:
                return token.Double.ToString();
            case TokenType.Float:
                return token.Float.ToString();
            case TokenType.Int:
                return token.Int.ToString();
            case TokenType.Long:
                return token.Long.ToString();
            default:
                return "";
        }
    }

    private void ApplyInspectorPreset(int stateIndex)
    {
        int[] srcSlots;

        switch (stateIndex)
        {
            case 0:
                srcSlots = ch1Slots;
                break;
            case 1:
                srcSlots = ch2Slots;
                break;
            case 2:
                srcSlots = ch3Slots;
                break;
            case 3:
                srcSlots = ch4Slots;
                break;
            case 4:
                srcSlots = ch5Slots;
                break;
            default:
                srcSlots = offlineSlots;
                break;
        }

        if (srcSlots == null || srcSlots.Length == 0)
        {
            SetSlideDeck(new int[0], new float[0]);
            return;
        }

        int[] tempSlots = new int[srcSlots.Length];
        float[] tempIntervals = new float[srcSlots.Length];
        int validCount = 0;

        for (int i = 0; i < srcSlots.Length; i++)
        {
            int s = srcSlots[i];
            if (s < 0 || s >= _slotCount) continue;
            _slotAvailable[s] = true;

            tempSlots[validCount] = s;
            tempIntervals[validCount] = defaultSlideInterval;
            validCount++;
        }

        int[] finalSlots = new int[validCount];
        float[] finalIntervals = new float[validCount];
        Array.Copy(tempSlots, finalSlots, validCount);
        Array.Copy(tempIntervals, finalIntervals, validCount);

        SetSlideDeck(finalSlots, finalIntervals);
    }

    private void SetSlideDeck(int[] slots, float[] intervals)
    {
        int prevSlot = (_activeSlots.Length > 0 && _currentSlideIndex < _activeSlots.Length)
            ? _activeSlots[_currentSlideIndex]
            : -1;

        _activeSlots = slots;
        _activeIntervals = intervals;

        if (_activeSlots.Length == 0)
        {
            _slideTimer = 0f;
            _currentSlideIndex = 0;
            _isManualMode = false;
            _manualExitDistance = 0f;
            SetManualModeUi(false);
            if (!_isPlayerNear)
            {
                ScheduleHighResRelease();
            }
            DisplayCurrentSlide();
            return;
        }

        int preservedIndex = -1;
        if (prevSlot >= 0
            && _currentSlideIndex >= 0
            && _currentSlideIndex < _activeSlots.Length
            && _activeSlots[_currentSlideIndex] == prevSlot
            && IsSlotDisplayable(prevSlot))
        {
            preservedIndex = _currentSlideIndex;
        }
        for (int i = 0; preservedIndex < 0 && i < _activeSlots.Length; i++)
        {
            if (_activeSlots[i] == prevSlot && IsSlotDisplayable(_activeSlots[i]))
            {
                preservedIndex = i;
                break;
            }
        }

        if (preservedIndex >= 0)
        {
            _currentSlideIndex = preservedIndex;
            if (_activeSlots.Length <= 1)
            {
                _slideTimer = 0f;
            }
        }
        else
        {
            int firstDisplayable = FindNextDisplayableSlideIndex(0);
            _currentSlideIndex = firstDisplayable >= 0 ? firstDisplayable : 0;
            _slideTimer = 0f;
        }
        if (_isManualMode)
        {
            SetManualModeUi(true);
        }
        DisplayCurrentSlide();
    }

    private void DisplayCurrentSlide()
    {
        if (_isUntrustedBlocked)
        {
            Texture2D noticeTex = untrustedUrlTexture != null ? untrustedUrlTexture : defaultFallbackTexture;
            ApplyTextureToUI(noticeTex);
            UpdateLoadingIndicator();
            return;
        }

        if (_activeSlots.Length == 0)
        {
            ApplyTextureToUI(defaultFallbackTexture);
            UpdateLoadingIndicator();
            return;
        }

        if (_currentSlideIndex < 0 || _currentSlideIndex >= _activeSlots.Length)
        {
            _currentSlideIndex = 0;
        }

        int slot = _activeSlots[_currentSlideIndex];
        if (!IsSlotDisplayable(slot))
        {
            int fallbackIdx = FindNextDisplayableSlideIndex((_currentSlideIndex + 1) % _activeSlots.Length);
            if (fallbackIdx < 0)
            {
                if (_isManualMode)
                {
                    _isManualMode = false;
                    _manualExitDistance = 0f;
                    SetManualModeUi(false);
                    if (!_isPlayerNear)
                    {
                        ScheduleHighResRelease();
                    }
                }
                ApplyTextureToUI(defaultFallbackTexture);
                UpdateLoadingIndicator();
                return;
            }
            _currentSlideIndex = fallbackIdx;
            slot = _activeSlots[_currentSlideIndex];
        }

        if (_isPlayerNear || _isManualMode)
        {
            if (_highResTextures[slot] != null)
            {
                _highResLastUsedTime[slot] = Time.timeSinceLevelLoad;
                ApplyTextureToUI(_highResTextures[slot]);
                UpdateLoadingIndicator();
                return;
            }
        }

        if (_lowResTextures[slot] != null)
        {
            ApplyTextureToUI(_lowResTextures[slot]);
            UpdateLoadingIndicator();
            return;
        }

        ApplyTextureToUI(defaultFallbackTexture);
        UpdateLoadingIndicator();
    }

    private void UpdateLoadingIndicator()
    {
        if (loadingRoot == null && loadingText == null) return;

        string message = ResolveLoadingMessage();
        bool visible = !string.IsNullOrEmpty(message);

        if (visible && loadingText != null && loadingText.text != message)
        {
            loadingText.text = message;
        }

        GameObject targetObj = loadingRoot != null ? loadingRoot : loadingText.gameObject;
        if (targetObj != null && targetObj.activeSelf != visible)
        {
            targetObj.SetActive(visible);
        }
    }

    private string ResolveLoadingMessage()
    {
        if (_isUntrustedBlocked) return "";

        if (_activeSlots.Length > 0 && _currentSlideIndex >= 0 && _currentSlideIndex < _activeSlots.Length)
        {
            int currentSlot = _activeSlots[_currentSlideIndex];
            if (currentSlot >= 0 && currentSlot < _slotCount && _slotAvailable[currentSlot])
            {
                float now = Time.timeSinceLevelLoad;

                // 1. 現在表示スロットの高画質版をダウンロード中、またはレート制限による取得待機中
                if (_isPlayerNear || _isManualMode)
                {
                    bool isDownloadingCurrentHd = _activeImageDownload != null
                        && _downloadingHighRes
                        && _downloadingSlot == currentSlot;
                    VRCUrl lowUrl = GetValidUrl(lowResUrls, currentSlot);
                    VRCUrl highUrl = GetValidUrl(highResUrls, currentSlot);
                    bool hasDistinctHighUrl = highUrl != null && (lowUrl == null || highUrl.Get() != lowUrl.Get());
                    bool isWaitingCurrentHd = hasDistinctHighUrl
                        && _highResTextures[currentSlot] == null
                        && !_highResFailed[currentSlot]
                        && now >= _highResRefreshAt[currentSlot];

                    if (isDownloadingCurrentHd || isWaitingCurrentHd)
                    {
                        return LoadingTextHdImage;
                    }
                }

                // 2. 現在表示スロットの軽量版をダウンロード中、または未取得で取得待機中（HD画像を表示済みの場合は裏処理扱い）
                bool isDisplayingHighRes = (_isPlayerNear || _isManualMode) && _highResTextures[currentSlot] != null;
                if (!isDisplayingHighRes)
                {
                    bool isDownloadingCurrentSd = _lowResTextures[currentSlot] == null
                        && _activeImageDownload != null
                        && !_downloadingHighRes
                        && _downloadingSlot == currentSlot;
                    bool isWaitingInitialSd = _lowResTextures[currentSlot] == null
                        && !_lowResFailed[currentSlot]
                        && now >= _lowResRefreshAt[currentSlot]
                        && GetValidUrl(lowResUrls, currentSlot) != null;

                    if (isDownloadingCurrentSd || isWaitingInitialSd)
                    {
                        return LoadingTextSdImage;
                    }
                }
            }
        }

        // 3. 初回JSONメタデータ取得中・リトライ中・失敗時のみ表示（2回目以降の定期ポーリング・正時更新は裏で処理）
        bool hasValidJsonUrl = signageJsonUrl != null && !string.IsNullOrEmpty(signageJsonUrl.Get());
        if (!useInspectorPreset && hasValidJsonUrl && !_hasFetchedJson)
        {
            if (_isJsonLoadFailed)
            {
                return LoadingTextJsonFailed;
            }
            if (_isJsonInFlight || _isJsonRequestPending)
            {
                if (_jsonRetryCount > 0)
                {
                    return $"RETRY {_jsonRetryCount}/{MaxJsonRetryCount}";
                }
                return LoadingTextJson;
            }
        }

        return "";
    }

    private bool IsSlotDisplayable(int slot)
    {
        if (slot < 0 || slot >= _slotCount) return false;
        if (!_slotAvailable[slot]) return false;

        if (_lowResTextures[slot] != null || _highResTextures[slot] != null) return true;
        if (_lowResFailed[slot]) return false;

        return GetValidUrl(lowResUrls, slot) != null || GetValidUrl(highResUrls, slot) != null;
    }

    private int FindNextDisplayableSlideIndex(int startIndex)
    {
        int count = _activeSlots.Length;
        if (count == 0) return -1;

        for (int offset = 0; offset < count; offset++)
        {
            int idx = (startIndex + offset) % count;
            if (IsSlotDisplayable(_activeSlots[idx]))
            {
                return idx;
            }
        }
        return -1;
    }

    private int FindPrevDisplayableSlideIndex(int startIndex)
    {
        int count = _activeSlots.Length;
        if (count == 0) return -1;

        for (int offset = 0; offset < count; offset++)
        {
            int idx = (startIndex - offset + count) % count;
            if (IsSlotDisplayable(_activeSlots[idx]))
            {
                return idx;
            }
        }

        return -1;
    }

    private void ApplyTextureToUI(Texture2D tex)
    {
        if (targetImage == null) return;

        targetImage.texture = tex;

        if (tex != null && tex.width > 0 && tex.height > 0)
        {
            RectTransform rt = targetImage.rectTransform;
            float width = fixedDisplayWidth > 0f ? fixedDisplayWidth : _initialWidth;
            float aspect = baseFrameAspect > 0f ? baseFrameAspect : 0.75f;
            float maxHeight = width / aspect;
            float height = width * ((float)tex.height / (float)tex.width);

            if (height > maxHeight)
            {
                height = maxHeight;
                width = maxHeight * ((float)tex.width / (float)tex.height);
            }

            rt.sizeDelta = new Vector2(width, height);
        }
    }

    private void ProcessImageQueue()
    {
        if (_imageDownloader == null || _activeImageDownload != null || _isUntrustedBlocked) return;

        float now = Time.timeSinceLevelLoad;
        if (now - _lastImageRequestTime < imageDownloadInterval) return;

        // 防御プローブ: JSON取得がHTTPコード0で連続失敗した場合、1枚だけAccessDenied検証を実施
        if (_pendingUntrustedProbe)
        {
            _pendingUntrustedProbe = false;
            for (int s = 0; s < _slotCount; s++)
            {
                VRCUrl probeUrl = GetValidUrl(lowResUrls, s);
                if (probeUrl == null) probeUrl = GetValidUrl(highResUrls, s);
                if (probeUrl != null)
                {
                    _isUntrustedProbeDownload = true;
                    StartImageDownload(s, probeUrl, false);
                    return;
                }
            }
            return;
        }

        int count = _activeSlots.Length;
        if (count == 0) return;

        if (_currentSlideIndex < 0 || _currentSlideIndex >= count)
        {
            _currentSlideIndex = 0;
        }

        int currentSlot = _activeSlots[_currentSlideIndex];

        // 優先1: 接近または手動操作中の現在表示スロットの高画質版オンデマンド取得
        if (_isPlayerNear || _isManualMode)
        {
            if (_slotAvailable[currentSlot] && _highResTextures[currentSlot] == null && !_highResFailed[currentSlot] && now >= _highResRefreshAt[currentSlot])
            {
                VRCUrl lowUrl = GetValidUrl(lowResUrls, currentSlot);
                VRCUrl highUrl = GetValidUrl(highResUrls, currentSlot);
                VRCUrl resolvedHighUrl = highUrl != null ? highUrl : lowUrl;

                if (resolvedHighUrl != null)
                {
                    // 高画質URLが未設定または軽量版と同一URLの場合
                    if (lowUrl != null && resolvedHighUrl.Get() == lowUrl.Get())
                    {
                        if (_lowResTextures[currentSlot] != null && !_lowResNeedsRefresh[currentSlot])
                        {
                            _highResTextures[currentSlot] = _lowResTextures[currentSlot];
                            _highResLastUsedTime[currentSlot] = now;
                            DisplayCurrentSlide();
                            return;
                        }
                        // 未取得または更新待ちの場合は優先2・3の軽量版取得へ委譲
                    }
                    else
                    {
                        StartImageDownload(currentSlot, resolvedHighUrl, true);
                        return;
                    }
                }
            }
        }

        // 優先2: 現在表示中スロットの更新対象（revision差分検知後・cacheSeconds経過済み）を最優先で再取得
        if (_slotAvailable[currentSlot] && _lowResNeedsRefresh[currentSlot] && !_lowResFailed[currentSlot] && now >= _lowResRefreshAt[currentSlot])
        {
            VRCUrl currentLowUrl = GetValidUrl(lowResUrls, currentSlot);
            if (currentLowUrl != null)
            {
                StartImageDownload(currentSlot, currentLowUrl, false);
                return;
            }
        }

        // 優先3: アクティブスライド内の未取得軽量版を現在表示位置から順に1枚ずつプリロード
        for (int offset = 0; offset < count; offset++)
        {
            int idx = (_currentSlideIndex + offset) % count;
            int slot = _activeSlots[idx];

            if (_slotAvailable[slot] && _lowResTextures[slot] == null && !_lowResFailed[slot] && now >= _lowResRefreshAt[slot])
            {
                VRCUrl lowUrl = GetValidUrl(lowResUrls, slot);
                if (lowUrl != null)
                {
                    StartImageDownload(slot, lowUrl, false);
                    return;
                }
            }
        }

        // 優先4: その他アクティブスライドの更新対象軽量版を順次再取得
        for (int offset = 0; offset < count; offset++)
        {
            int idx = (_currentSlideIndex + offset) % count;
            int slot = _activeSlots[idx];

            if (_slotAvailable[slot] && _lowResNeedsRefresh[slot] && !_lowResFailed[slot] && now >= _lowResRefreshAt[slot])
            {
                VRCUrl lowUrl = GetValidUrl(lowResUrls, slot);
                if (lowUrl != null)
                {
                    StartImageDownload(slot, lowUrl, false);
                    return;
                }
            }
        }
    }

    private VRCUrl GetValidUrl(VRCUrl[] urlArray, int slot)
    {
        if (urlArray == null || slot < 0 || slot >= urlArray.Length) return null;
        VRCUrl url = urlArray[slot];
        if (url == null || string.IsNullOrEmpty(url.Get())) return null;
        return url;
    }

    private void StartImageDownload(int slot, VRCUrl url, bool isHighRes)
    {
        _lastImageRequestTime = Time.timeSinceLevelLoad;
        _downloadingSlot = slot;
        _downloadingHighRes = isHighRes;
        _downloadingRevision = (slot >= 0 && slot < _slotCount) ? _slotKnownRevision[slot] : "";
        if (!isHighRes && !_isUntrustedProbeDownload && slot >= 0 && slot < _slotCount)
        {
            _lowResNeedsRefresh[slot] = false;
        }
        _activeImageDownload = _imageDownloader.DownloadImage(url, null, (IUdonEventReceiver)this, null);
        UpdateLoadingIndicator();
    }

    public override void OnImageLoadSuccess(IVRCImageDownload result)
    {
        _activeImageDownload = null;
        int slot = _downloadingSlot;
        bool isHighRes = _downloadingHighRes;
        string requestedRev = _downloadingRevision;
        bool wasProbe = _isUntrustedProbeDownload;
        _downloadingSlot = -1;
        _downloadingRevision = "";
        _isUntrustedProbeDownload = false;

        if (result == null)
        {
            UpdateLoadingIndicator();
            return;
        }

        if (wasProbe)
        {
            result.Dispose();
            UpdateLoadingIndicator();
            return;
        }

        if (slot < 0 || slot >= _slotCount || result.Result == null || !_slotAvailable[slot])
        {
            result.Dispose();
            UpdateLoadingIndicator();
            return;
        }

        bool isStaleRevision = !string.IsNullOrEmpty(requestedRev)
            && !string.IsNullOrEmpty(_slotKnownRevision[slot])
            && requestedRev != _slotKnownRevision[slot];

        if (isHighRes)
        {
            // 離脱済み・手動終了済み、またはダウンロード中に別revisionへ変化した場合はVRAM残留を防ぐため即時破棄
            if ((!_isPlayerNear && !_isManualMode) || isStaleRevision)
            {
                result.Dispose();
                UpdateLoadingIndicator();
                return;
            }

            if (_highResDownloads[slot] != null)
            {
                _highResDownloads[slot].Dispose();
            }
            _highResDownloads[slot] = result;
            _highResTextures[slot] = result.Result;
            _highResLastUsedTime[slot] = Time.timeSinceLevelLoad;
            _highResFailed[slot] = false;
            _highResTransientFailed[slot] = false;
            EnforceHighResCacheLimit();
        }
        else
        {
            if (_highResTextures[slot] == _lowResTextures[slot])
            {
                _highResTextures[slot] = null;
            }
            if (_lowResDownloads[slot] != null)
            {
                _lowResDownloads[slot].Dispose();
            }
            _lowResDownloads[slot] = result;
            _lowResTextures[slot] = result.Result;
            _lowResFailed[slot] = false;
            _lowResTransientFailed[slot] = false;

            if (isStaleRevision)
            {
                _lowResNeedsRefresh[slot] = true;
            }
        }

        if (_activeSlots.Length > 0 && _activeSlots[_currentSlideIndex] == slot)
        {
            DisplayCurrentSlide();
        }
        else
        {
            UpdateLoadingIndicator();
        }
    }

    public override void OnImageLoadError(IVRCImageDownload result)
    {
        _activeImageDownload = null;

        int slot = _downloadingSlot;
        bool isHighRes = _downloadingHighRes;
        bool wasProbe = _isUntrustedProbeDownload;
        _downloadingSlot = -1;
        _downloadingRevision = "";
        _isUntrustedProbeDownload = false;

        bool isAccessDenied = false;
        bool isTransientError = true;
        if (result != null)
        {
            isAccessDenied = result.Error == VRCImageDownloadError.AccessDenied;
            isTransientError = IsTransientImageError(result);
            Debug.LogWarning($"[HoboRadio_Signage] Image Load Error (Slot {slot}, HighRes={isHighRes}, Probe={wasProbe}): {result.Error} ({result.ErrorMessage})");
            result.Dispose();
        }

        if (isAccessDenied)
        {
            SetUntrustedBlocked(true);
            return;
        }

        if (wasProbe)
        {
            UpdateLoadingIndicator();
            return;
        }

        if (slot >= 0 && slot < _slotCount)
        {
            if (isHighRes)
            {
                _highResFailed[slot] = true;
                _highResTransientFailed[slot] = isTransientError;
            }
            else
            {
                _lowResFailed[slot] = true;
                _lowResTransientFailed[slot] = isTransientError;
            }
        }

        if (_isManualMode)
        {
            SetManualModeUi(true);
        }

        if (_activeSlots.Length > 0 && _activeSlots[_currentSlideIndex] == slot)
        {
            if (!IsSlotDisplayable(slot))
            {
                int nextIdx = FindNextDisplayableSlideIndex((_currentSlideIndex + 1) % _activeSlots.Length);
                if (nextIdx >= 0)
                {
                    _currentSlideIndex = nextIdx;
                    _slideTimer = 0f;
                }
            }
            DisplayCurrentSlide();
        }
        else
        {
            UpdateLoadingIndicator();
        }
    }

    private bool IsTransientImageError(IVRCImageDownload result)
    {
        if (result == null) return true;

        VRCImageDownloadError err = result.Error;
        if (err == VRCImageDownloadError.AccessDenied
            || err == VRCImageDownloadError.InvalidURL
            || err == VRCImageDownloadError.InvalidImage)
        {
            return false;
        }

        return true;
    }

    private void EnforceHighResCacheLimit()
    {
        int limit = Mathf.Max(1, maxHighResCache);
        int currentSlot = (_activeSlots.Length > 0 && _currentSlideIndex >= 0 && _currentSlideIndex < _activeSlots.Length)
            ? _activeSlots[_currentSlideIndex]
            : -1;

        int prevSlot = -1;
        int nextSlot = -1;
        int activeCount = _activeSlots.Length;
        if (activeCount > 1 && _currentSlideIndex >= 0 && _currentSlideIndex < activeCount)
        {
            int prevIdx = FindPrevDisplayableSlideIndex((_currentSlideIndex - 1 + activeCount) % activeCount);
            int nextIdx = FindNextDisplayableSlideIndex((_currentSlideIndex + 1) % activeCount);
            if (prevIdx >= 0) prevSlot = _activeSlots[prevIdx];
            if (nextIdx >= 0) nextSlot = _activeSlots[nextIdx];
        }

        while (true)
        {
            int count = 0;
            int victimSlot = -1;
            int bestPriority = int.MaxValue;
            float oldestTime = float.MaxValue;

            for (int i = 0; i < _slotCount; i++)
            {
                if (_highResDownloads[i] != null)
                {
                    count++;
                    if (i == currentSlot) continue;

                    int evictPriority;
                    if (!IsSlotInActiveSlots(i))
                    {
                        evictPriority = 0; // 最優先で破棄: 現在の表示リスト外
                    }
                    else if (i != prevSlot && i != nextSlot)
                    {
                        evictPriority = 1; // 次に破棄: リスト内かつ左右隣接以外
                    }
                    else
                    {
                        evictPriority = 2; // 最後に残す: 現在表示の左右スライド
                    }

                    if (evictPriority < bestPriority
                        || (evictPriority == bestPriority && _highResLastUsedTime[i] < oldestTime))
                    {
                        bestPriority = evictPriority;
                        oldestTime = _highResLastUsedTime[i];
                        victimSlot = i;
                    }
                }
            }

            if (count <= limit || victimSlot < 0) break;

            DisposeHighResSlot(victimSlot);
        }
    }

    private bool IsSlotInActiveSlots(int slot)
    {
        if (_activeSlots == null) return false;

        for (int i = 0; i < _activeSlots.Length; i++)
        {
            if (_activeSlots[i] == slot) return true;
        }

        return false;
    }

    private void DisposeLowResSlot(int slot)
    {
        if (slot < 0 || slot >= _slotCount) return;

        if (_highResTextures != null && _lowResTextures != null && _highResTextures[slot] == _lowResTextures[slot])
        {
            _highResTextures[slot] = null;
        }

        if (_lowResDownloads != null && _lowResDownloads[slot] != null)
        {
            _lowResDownloads[slot].Dispose();
            _lowResDownloads[slot] = null;
        }

        if (_lowResTextures != null)
        {
            _lowResTextures[slot] = null;
        }
    }

    private void DisposeHighResSlot(int slot)
    {
        if (slot < 0 || slot >= _slotCount) return;

        if (_highResDownloads != null && _highResDownloads[slot] != null)
        {
            _highResDownloads[slot].Dispose();
            _highResDownloads[slot] = null;
        }

        if (_highResTextures != null)
        {
            _highResTextures[slot] = null;
        }

        if (_highResLastUsedTime != null)
        {
            _highResLastUsedTime[slot] = 0f;
        }

        if (_highResFailed != null)
        {
            _highResFailed[slot] = false;
        }

        if (_highResTransientFailed != null)
        {
            _highResTransientFailed[slot] = false;
        }
    }

    private void DisposeAllHighRes()
    {
        CancelHighResRelease();
        if (_highResDownloads == null) return;

        for (int i = 0; i < _slotCount; i++)
        {
            DisposeHighResSlot(i);
        }
    }

    private void ScheduleHighResRelease()
    {
        if (highResReleaseDelay <= 0f)
        {
            DisposeAllHighRes();
            return;
        }

        _isHighResReleasePending = true;
        _highResReleaseAt = Time.timeSinceLevelLoad + highResReleaseDelay;
    }

    private void CancelHighResRelease()
    {
        _isHighResReleasePending = false;
        _highResReleaseAt = 0f;
    }
}
