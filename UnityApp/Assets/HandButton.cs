using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class HandButton : MonoBehaviour
{
    private Image _image;
    private Color _originalColor;
    private RectTransform _rectTransform;
    private bool _isProcessing = false;

    [Header("设置")]
    public Color activeColor = Color.green;

    void Start()
    {
        _image = GetComponent<Image>();
        _rectTransform = GetComponent<RectTransform>();
        if (_image != null) _originalColor = _image.color;
    }

    // 供 Manager 调用：检查手指是否碰到了我
    public bool CheckHit(Vector2 screenPoint)
    {
        if (_rectTransform == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(_rectTransform, screenPoint);
    }

    // 供 Manager 调用：执行点击变色
    public void Trigger()
    {
        if (_isProcessing) return;
        StartCoroutine(ClickEffect());
    }

    private IEnumerator ClickEffect()
    {
        _isProcessing = true;
        if (_image != null) _image.color = activeColor;

        Debug.Log($"{gameObject.name} 被点击了！");

        yield return new WaitForSeconds(1f); // 变色持续1秒

        if (_image != null) _image.color = _originalColor;
        _isProcessing = false;
    }
}