using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target; // 拖入 Logic_Car
    public Vector3 offset = new Vector3(0, 5, -8); // 相机相对于车的偏移
    public float smoothSpeed = 0.125f;

    void LateUpdate()
    {
        if (target == null) return;

        // 计算目标位置
        Vector3 desiredPosition = target.position + offset;
        // 平滑移动
        Vector3 smoothedPosition = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed);
        transform.position = smoothedPosition;

        // 始终盯着小车
        transform.LookAt(target);
    }
}