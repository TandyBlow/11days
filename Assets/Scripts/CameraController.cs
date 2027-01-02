// CameraController.cs
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    [Header("相机组件")]
    private Camera mainCamera;
    [SerializeField] private LayerMask groundLayerMask;

    [Header("缩放设置")]
    [Tooltip("滚轮每格改变当前视野的比例")]
    [SerializeField] private float zoomStepPerNotch = 0.15f;
    [SerializeField] private float minZoomSize = 1f;
    [SerializeField] private float maxZoomSize = 20f;

    [Header("平移设置")]
    [Tooltip("拖动时地图跟手的比例：1 = 地图完全跟着指针走")]
    [SerializeField] private float panFollowRatio = 1f;
    [Tooltip("开局按岛屿可建造范围自动算平移边界，避免有些角落永远拖不到")]
    [SerializeField] private bool autoFitPanLimits = true;
    [SerializeField] private Vector2 panLimitMin = new Vector2(-10, -7.5f);
    [SerializeField] private Vector2 panLimitMax = new Vector2(10, 7.5f);

    [Header("点击/拖拽判定")]
    [Tooltip("按下到松开在多少秒内仍算点击")]
    [SerializeField] private float tapThresholdDuration = 0.35f;
    [Tooltip("指针移动超过多少像素才开始拖动相机（死区，防止点击时画面抽动）")]
    [SerializeField] private float dragDeadZone = 12f;
    [Tooltip("指针总位移超过多少像素就不再判定为点击")]
    [SerializeField] private float tapThresholdDistance = 20f;

    public Vector3 flashbackCameraPosition = new Vector3(0, 0, -10);
    public float flashbackCameraSize = 15f;
    private Vector3 originalCameraPosition;
    private float originalCameraSize;

    private Vector2 pointerStartPosition;
    private float pointerStartTime;
    private Vector2 lastPointerPosition;
    private bool pointerActive;
    private bool isDragging;
    private bool cinematicLocked;
    private Coroutine nudgeRoutine;
    private bool camFix;
    private Vector3 camFixPos;
    private float camFixSize;

    public bool CinematicLocked => cinematicLocked;

    // R5 统一触控：外部手势接管平移/缩放，内部鼠标触摸读取停用
    public static bool ExternalGestureActive;
    public float ExternalOrthoSize => mainCamera != null ? mainCamera.orthographicSize : 0f;
    public Vector2 ExternalPosition => transform.position;
    public Vector2 PanLimitMin => panLimitMin;
    public Vector2 PanLimitMax => panLimitMax;
    public float MinZoomSize => minZoomSize;
    public float MaxZoomSize => maxZoomSize;
    public void ExternalPan(Vector2 screenDelta)
    {
        if (mainCamera == null) return;
        PanCamera(screenDelta);
    }
    public void ExternalZoom(float targetSize, Vector2? anchorScreen = null)
    {
        if (mainCamera == null) return;
        ZoomCamera(targetSize, anchorScreen);
    }
    private bool panLimitsPushed;
    private Vector2 savedPanLimitMin, savedPanLimitMax;
    public void ExternalPanByWorld(Vector3 worldDelta)
    {
        if (mainCamera == null) return;
        PanCameraByWorld(worldDelta);
    }
    public void PushBuildablePanLimits()
    {
        if (panLimitsPushed) return;
        BuildableArea area = FindObjectOfType<BuildableArea>();
        if (area == null || !area.TryGetWorldBounds(out Bounds bounds)) return;
        savedPanLimitMin = panLimitMin;
        savedPanLimitMax = panLimitMax;
        panLimitsPushed = true;
        panLimitMin = new Vector2(bounds.min.x, bounds.min.y);
        panLimitMax = new Vector2(bounds.max.x, bounds.max.y);
        ClampPositionToPanLimits();
    }
    public void PopBuildablePanLimits()
    {
        if (!panLimitsPushed) return;
        panLimitsPushed = false;
        panLimitMin = savedPanLimitMin;
        panLimitMax = savedPanLimitMax;
        ClampPositionToPanLimits();
    }
    private void ClampPositionToPanLimits()
    {
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, panLimitMin.x, panLimitMax.x);
        p.y = Mathf.Clamp(p.y, panLimitMin.y, panLimitMax.y);
        transform.position = p;
    }

    /// <summary>脚本运镜期间忽略拖拽/缩放。</summary>
    public void SetCinematic(bool locked)
    {
        cinematicLocked = locked;
        if (locked)
        {
            pointerActive = false;
            isDragging = false;
            if (nudgeRoutine != null)
            {
                StopCoroutine(nudgeRoutine);
                nudgeRoutine = null;
            }
        }
    }

    /// <summary>演出运镜期间检测玩家是否想手动接管镜头。</summary>
    public bool ManualInputWanted()
    {
        if (Input.touchCount > 0) return true;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S)
            || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow)
            || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow)) return true;
        if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) return true;
        if (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2))
        {
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()) return true;
        }
        return false;
    }

    /// <summary>短暂把镜头带向重要战况，不改缩放；玩家一操作就放弃。</summary>
    public void Nudge(Vector3 worldPoint, float strength = 0.5f, float duration = 0.5f)
    {
        if (cinematicLocked || pointerActive || isDragging) return;
        if (nudgeRoutine != null) StopCoroutine(nudgeRoutine);
        nudgeRoutine = StartCoroutine(NudgeRoutine(worldPoint, Mathf.Clamp01(strength), duration));
    }

    private IEnumerator NudgeRoutine(Vector3 worldPoint, float strength, float duration)
    {
        Vector3 start = transform.position;
        Vector3 target = new Vector3(
            Mathf.Clamp(Mathf.Lerp(start.x, worldPoint.x, strength), panLimitMin.x, panLimitMax.x),
            Mathf.Clamp(Mathf.Lerp(start.y, worldPoint.y, strength), panLimitMin.y, panLimitMax.y),
            start.z);
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, timer / duration));
            yield return null;
        }
        transform.position = target;
        nudgeRoutine = null;
    }

    private void Awake()
    {
        mainCamera = GetComponent<Camera>();
    }

    private void Start()
    {
        if (autoFitPanLimits) FitPanLimitsToBuildableArea();
        string camArg = Day10R7.R7Day10Mode.ArgValue("-r7cam");
        if (!string.IsNullOrEmpty(camArg))
        {
            string[] cp = camArg.Split(',');
            if (cp.Length >= 3
                && float.TryParse(cp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cgx)
                && float.TryParse(cp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cgy)
                && float.TryParse(cp[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float csz))
            {
                BuildManager bm = BuildManager.Instance;
                GridSystem grid = bm != null ? bm.GetGrid() : null;
                if (grid != null && mainCamera != null)
                {
                    Vector3 p0 = grid.GetWorldPosition(0, 0);
                    Vector3 px = grid.GetWorldPosition(1, 0) - p0;
                    Vector3 py = grid.GetWorldPosition(0, 1) - p0;
                    Vector3 p = p0 + px * cgx + py * cgy;
                    camFix = true; camFixPos = new Vector3(p.x, p.y, -10f); camFixSize = csz;
                    transform.position = camFixPos;
                    mainCamera.orthographicSize = camFixSize;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (!camFix || mainCamera == null) return;
        transform.position = camFixPos;
        mainCamera.orthographicSize = camFixSize;
    }

    /// 用岛屿的可建造范围当平移边界。硬编码的边界很容易和实际地图对不上，
    /// 结果就是某个角落无论怎么拖都看不到。
    private void FitPanLimitsToBuildableArea()
    {
        BuildableArea area = FindObjectOfType<BuildableArea>();
        if (area == null || !area.TryGetWorldBounds(out Bounds bounds))
        {
            Debug.LogWarning("CameraController：找不到 BuildableArea，平移范围沿用 Inspector 里的值。");
            return;
        }

        panLimitMin = new Vector2(bounds.min.x, bounds.min.y);
        panLimitMax = new Vector2(bounds.max.x, bounds.max.y);
        Vector3 position = transform.position;
        position.x = Mathf.Clamp(bounds.center.x, panLimitMin.x, panLimitMax.x);
        position.y = Mathf.Clamp(bounds.center.y, panLimitMin.y, panLimitMax.y);
        transform.position = position;
        Debug.Log($"相机平移范围已按岛屿边界适配：{panLimitMin} ~ {panLimitMax}");
    }

    private void Update()
    {
        if (camFix) return;
        if (PrologueBridge.TailActive) return;
        // 【改动】 允许在 Normal, Building 和 Finale 状态下操作相机
        GameState currentState = GameManager.Instance.CurrentState;
        if (currentState != GameState.Normal &&
            currentState != GameState.Building &&
            currentState != GameState.Finale) // <-- 新增此行
        {
            return;
        }

        if (cinematicLocked) return;
        if (ExternalGestureActive) return;

        if (Input.touchCount > 0)
        {
            HandleTouchInput();
        }
        else
        {
            HandleMouseInput();
        }
    }

    private void HandleTouchInput()
    {
        // 双指：缩放，同时放弃本次点击判定
        if (Input.touchCount >= 2)
        {
            pointerActive = false;
            isDragging = false;
            HandleDoubleTouch();
            return;
        }

        Touch touch = Input.GetTouch(0);
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
        {
            pointerActive = false;
            isDragging = false;
            return;
        }

        switch (touch.phase)
        {
            case TouchPhase.Began:
                BeginPointer(touch.position);
                break;
            case TouchPhase.Moved:
            case TouchPhase.Stationary:
                UpdatePointer(touch.position);
                break;
            case TouchPhase.Ended:
                EndPointer(touch.position);
                break;
            case TouchPhase.Canceled:
                pointerActive = false;
                isDragging = false;
                break;
        }
    }

    private void BeginPointer(Vector2 screenPosition)
    {
        if (nudgeRoutine != null)
        {
            StopCoroutine(nudgeRoutine);
            nudgeRoutine = null;
        }
        pointerActive = true;
        isDragging = false;
        pointerStartPosition = screenPosition;
        lastPointerPosition = screenPosition;
        pointerStartTime = Time.unscaledTime;
    }

    private void UpdatePointer(Vector2 screenPosition)
    {
        if (!pointerActive) return;

        Vector2 totalDelta = screenPosition - pointerStartPosition;

        if (!isDragging)
        {
            // 死区之内不动相机：否则“轻点建筑”会把地图挠一下
            if (totalDelta.magnitude < dragDeadZone) return;
            isDragging = true;
        }

        PanCamera(screenPosition - lastPointerPosition);
        lastPointerPosition = screenPosition;
    }

    private void EndPointer(Vector2 screenPosition)
    {
        if (!pointerActive) return;

        pointerActive = false;
        float duration = Time.unscaledTime - pointerStartTime;
        Vector2 totalDelta = screenPosition - pointerStartPosition;

        bool isTap = !isDragging
                     && totalDelta.magnitude < tapThresholdDistance
                     && duration < tapThresholdDuration
                     && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());

        isDragging = false;
        if (isTap) HandleTap(screenPosition);
    }

    private void HandleDoubleTouch()
    {
        Touch touchZero = Input.GetTouch(0);
        Touch touchOne = Input.GetTouch(1);
        if (EventSystem.current.IsPointerOverGameObject(touchZero.fingerId) || EventSystem.current.IsPointerOverGameObject(touchOne.fingerId)) return;
        
        Vector2 touchZeroPrevPos = touchZero.position - touchZero.deltaPosition;
        Vector2 touchOnePrevPos = touchOne.position - touchOne.deltaPosition;
        float prevMagnitude = (touchZeroPrevPos - touchOnePrevPos).magnitude;
        float currentMagnitude = (touchZero.position - touchOne.position).magnitude;

        // 原先用像素差乘固定系数：手指一动就冲过整个缩放范围。
        // 改成按比例缩放，放大缩小时手感的倍率一致。
        if (prevMagnitude <= 0.01f) return;
        ZoomCamera(mainCamera.orthographicSize / (currentMagnitude / prevMagnitude));
    }
    
    private void HandleMouseInput()
    {
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        BuildManager bm = BuildManager.Instance;
        bool interactionOwnsPointer = bm != null && bm.PrimaryPointerCaptured;

        if (Input.mouseScrollDelta.y != 0 && !overUi && WindowPointerGuard.WheelAllowed())
        {
            float notches = Input.mouseScrollDelta.y;
            ZoomCamera(mainCamera.orthographicSize * (1f - notches * zoomStepPerNotch), Input.mousePosition);
        }

        float panX = 0f;
        float panY = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) panX -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) panX += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) panY -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) panY += 1f;
        if (panX != 0f || panY != 0f)
        {
            float speed = mainCamera.orthographicSize * 1.4f * Time.unscaledDeltaTime;
            PanCameraByWorld(new Vector3(panX, panY, 0f).normalized * speed);
        }

        if (Input.GetMouseButton(2) || (Input.GetMouseButton(1) && !interactionOwnsPointer))
        {
            if (overUi) return;
            Vector2 mouseDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            PanCamera(mouseDelta * -10f);
        }

        if (interactionOwnsPointer)
        {
            pointerActive = false;
            isDragging = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (overUi) return;
            BeginPointer(Input.mousePosition);
        }
        else if (pointerActive && Input.GetMouseButton(0))
        {
            UpdatePointer(Input.mousePosition);
        }
        else if (pointerActive && Input.GetMouseButtonUp(0))
        {
            EndPointer(Input.mousePosition);
        }
    }

    private void PanCamera(Vector2 screenDelta)
    {
        if (mainCamera == null) return;

        // 地图跟手：屏幕 1 像素对应多少世界单位。这样的拖动感觉与缩放级别无关
        float worldPerPixel = (2f * mainCamera.orthographicSize) / Mathf.Max(1f, Screen.height);
        Vector3 move = -(Vector3)screenDelta * (worldPerPixel * panFollowRatio);
        PanCameraByWorld(move);
    }

    private void PanCameraByWorld(Vector3 move)
    {
        Vector3 position = transform.position + new Vector3(move.x, move.y, 0f);
        position.x = Mathf.Clamp(position.x, panLimitMin.x, panLimitMax.x);
        position.y = Mathf.Clamp(position.y, panLimitMin.y, panLimitMax.y);
        transform.position = position;
    }

    private void ZoomCamera(float targetSize, Vector2? anchorScreen = null)
    {
        float oldSize = mainCamera.orthographicSize;
        float newSize = Mathf.Clamp(targetSize, minZoomSize, maxZoomSize);
        Vector3 anchorWorld = Vector3.zero;
        if (anchorScreen.HasValue && GroundPicker.TryScreenToGround(mainCamera, anchorScreen.Value, out anchorWorld))
        {
            float ratio = newSize / Mathf.Max(0.0001f, oldSize);
            Vector3 cam = transform.position;
            Vector3 next = anchorWorld + (cam - anchorWorld) * ratio;
            mainCamera.orthographicSize = newSize;
            PanCameraByWorld(new Vector3(next.x - cam.x, next.y - cam.y, 0f));
        }
        else
        {
            mainCamera.orthographicSize = newSize;
        }
    }

    private void HandleTap(Vector2 screenPosition)
    {
        if (!GroundPicker.TryScreenToGround(mainCamera, screenPosition, out Vector3 mapPoint)) return;
        BuildManager bm = BuildManager.Instance;
        if (bm == null) return;

        GameState state = GameManager.Instance.CurrentState;
        if (state == GameState.Building)
        {
            bm.HandleTapOnGrid(mapPoint);
        }
        else if (state == GameState.Normal)
        {
            BuildingInstance target = bm.PickBuildingAtScreen(screenPosition);
            if (bm.IsInDemolishMode)
                bm.HandleTapInDemolishMode(mapPoint, target);
            else if (target != null)
                target.HandleInteraction();
        }
    }

    public IEnumerator MoveToView(Vector3 targetPosition, float targetSize, float duration)
    {
        originalCameraPosition = transform.position;
        originalCameraSize = mainCamera.orthographicSize;
        float timer = 0f;
        Vector3 startPos = transform.position;
        float startSize = mainCamera.orthographicSize;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float progress = Mathf.SmoothStep(0, 1, timer / duration);
            transform.position = Vector3.Lerp(startPos, targetPosition, progress);
            mainCamera.orthographicSize = Mathf.Lerp(startSize, targetSize, progress);
            yield return null;
        }
        transform.position = targetPosition;
        mainCamera.orthographicSize = targetSize;
    }
    
    public IEnumerator RestoreOriginalView(float duration)
    {
        yield return StartCoroutine(MoveToView(originalCameraPosition, originalCameraSize, duration));
    }
}
