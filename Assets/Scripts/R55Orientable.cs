// R55Orientable.cs
using UnityEngine;

/// <summary>R55 可朝向道具（长椅）：0/1 两向翻转，状态写入存档 rotation。</summary>
public class R55Orientable : MonoBehaviour
{
    private SpriteRenderer sr;
    public int State { get; private set; }

    public static bool Has(GameObject go)
    {
        return go != null && go.GetComponent<R55Orientable>() != null;
    }

    public void SetState(int state)
    {
        State = ((state % 2) + 2) % 2;
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.flipX = State == 1;
    }

    public void Toggle()
    {
        SetState(State ^ 1);
    }
}
