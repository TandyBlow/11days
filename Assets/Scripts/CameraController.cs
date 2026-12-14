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

    public bool CinematicLocked => cinematicLocked;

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
    }

    /// 用岛屿的可建造范围当平移边界。硬编码的边界很容易和实际地图对不上，
    /// 结果就是某个角落无论怎么拖都看不到。
    private void FitPanLimitsToBuildableArea()
    {
        BuildableArea area = FindObjectOfType<BuildableArea>();
        Collider areaCollider = area != null ? area.GetComponent<Collider>() : null;
        if (areaCollider == null)
        {
            Debug.LogWarning("CameraController：找不到 BuildableArea 的碰撞体，平移范围沿用 Inspector 里的值。");
            return;
        }

        Bounds bounds = areaCollider.bounds;
        panLimitMin = new Vector2(bounds.min.x, bounds.min.y);
        panLimitMax = new Vector2(bounds.max.x, bounds.max.y);
        Debug.Log($"相机平移范围已按岛屿边界适配：{panLimitMin} ~ {panLimitMax}");
    }

    private void Update()
    {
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
                     && duration < tapThresholdDuration;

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
        if (Input.mouseScrollDelta.y != 0)
        {
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
            {
                float notches = Input.mouseScrollDelta.y;
                ZoomCamera(mainCamera.orthographicSize * (1f - notches * zoomStepPerNotch));
            }
        }

        if (Input.GetMouseButton(1) || Input.GetMouseButton(2))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Vector2 mouseDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            PanCamera(mouseDelta * -10f);
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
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
        transform.Translate(move, Space.Self);
        Vector3 clampedPosition = transform.position;
        clampedPosition.x = Mathf.Clamp(clampedPosition.x, panLimitMin.x, panLimitMax.x);
        clampedPosition.y = Mathf.Clamp(clampedPosition.y, panLimitMin.y, panLimitMax.y);
        transform.position = clampedPosition;
    }

    private void ZoomCamera(float targetSize)
    {
        mainCamera.orthographicSize = Mathf.Clamp(targetSize, minZoomSize, maxZoomSize);
    }

    private void HandleTap(Vector2 screenPosition)
    {
        Ray ray = mainCamera.ScreenPointToRay(screenPosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, groundLayerMask);
        if (hits.Length == 0) return;

        // 正交相机下所有命中的 x/y 相同；取最近点的 z 只是为了兼容以后的透视相机
        float nearest = float.MaxValue;
        Vector3 mapPoint = Vector3.zero;
        foreach (RaycastHit h in hits)
        {
            if (h.distance >= nearest) continue;
            nearest = h.distance;
            mapPoint = h.point;
        }

        if (GameManager.Instance.CurrentState == GameState.Building)
        {
            BuildManager.Instance.HandleTapOnGrid(mapPoint);
        }
        // 【改动】在Finale状态下，点击不再触发建筑交互，但相机仍然可以移动
        else if (GameManager.Instance.CurrentState == GameState.Normal)
        {
            BuildingInstance target = PickFrontmostBuilding(hits);
            // 拆除模式下点击是“选中 / 确认拆除”，不应触发收租、种植等交互
            if (BuildManager.Instance != null && BuildManager.Instance.IsInDemolishMode)
            {
                BuildManager.Instance.HandleTapInDemolishMode(mapPoint, target);
            }
            else if (target != null)
            {
                target.HandleInteraction();
            }
        }
    }

    /// <summary>
    /// 建筑碰撞盒在等距视角里必然互相重叠。只认光标落在贴图矩形内的候选，
    /// 再取 sortingOrder 最大的（最靠前）那栋，避免点 A 选中 B。
    /// </summary>
    private static BuildingInstance PickFrontmostBuilding(RaycastHit[] hits)
    {
        BuildingInstance best = null;
        int bestOrder = int.MinValue;
        foreach (RaycastHit hit in hits)
        {
            if (!hit.collider.TryGetComponent<BuildingInstance>(out var instance)) continue;
            SpriteRenderer renderer = instance.GetComponent<SpriteRenderer>();
            if (renderer == null) continue;
            Vector3 point = hit.point;
            point.z = renderer.bounds.center.z;
            if (!renderer.bounds.Contains(point)) continue;
            if (renderer.sortingOrder <= bestOrder) continue;
            best = instance;
            bestOrder = renderer.sortingOrder;
        }
        return best;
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
