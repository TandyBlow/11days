// GroundPicker.cs
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>统一的屏幕到地面换算与 UI 命中判断。</summary>
public static class GroundPicker
{
    public static bool TryScreenToGround(Camera cam, Vector2 screenPosition, out Vector3 point)
    {
        point = Vector3.zero;
        if (cam == null) return false;
        Ray ray = cam.ScreenPointToRay(screenPosition);
        Plane ground = new Plane(Vector3.forward, Vector3.zero);
        if (!ground.Raycast(ray, out float distance)) return false;
        point = ray.GetPoint(distance);
        point.z = 0f;
        return true;
    }

    public static bool IsPointerOverUi()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
