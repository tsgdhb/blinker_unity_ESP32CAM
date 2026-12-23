using UnityEngine;
using System.Collections.Generic;
using Mediapipe.Tasks.Components.Containers;

public class HandTrackingManager : MonoBehaviour
{
    public List<HandButton> buttons; // 拖入 4 个按钮
    public RectTransform cursor;    // 拖入你的小圆点 Image
    public bool isMirrored = true;

    void Start()
    {
        if (cursor != null) cursor.gameObject.SetActive(false); // 初始隐藏准星
    }

    public void ProcessLandmarks(IReadOnlyList<NormalizedLandmarks> handLandmarksList)
    {
        if (handLandmarksList == null || handLandmarksList.Count == 0)
        {
            if (cursor != null) cursor.gameObject.SetActive(false);
            return;
        }

        if (cursor != null) cursor.gameObject.SetActive(true);

        // 获取食指尖
        var tip = handLandmarksList[0].landmarks[8];

        // 强制限制红点在屏幕范围内，防止它飞走
        float x = Mathf.Clamp(isMirrored ? (1 - tip.x) : tip.x, 0.05f, 0.95f);
        float y = Mathf.Clamp(1 - tip.y, 0.05f, 0.95f);

        Vector2 screenPos = new Vector2(x * Screen.width, y * Screen.height);

        // 调试打印：如果红点在动，就在控制台输出坐标
        // Debug.Log("Cursor Pos: " + screenPos);

        if (cursor != null) cursor.position = screenPos;

        foreach (var btn in buttons)
        {
            if (btn != null && btn.CheckHit(screenPos))
            {
                btn.Trigger();
            }
        }
    }
}