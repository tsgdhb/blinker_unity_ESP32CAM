using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public class ARDistanceMeasure : MonoBehaviour, IPointerClickHandler
{
    [Header("UI设置")]
    public RawImage videoDisplay;
    public TextMeshProUGUI measurementText;
    public TextMeshProUGUI calibrationText;
    public TextMeshProUGUI instructionText;
    public Button calibrateButton;
    public Button clearButton;
    public Button measureModeButton;
    public TextMeshProUGUI measureModeText;

    [Header("视频控制器")]
    public ESP32CarController esp32Controller;
    public CameraCaller cameraCaller;

    [Header("调试设置")]
    public bool debugMode = false;

    [Header("测量设置")]
    public float defaultReferenceWidth = 86f;
    public Color calibrationColor = Color.yellow;
    public Color measureColor = Color.green;
    public Color rectangleColor = Color.cyan;

    private Vector2? startPoint = null;
    private Vector2? endPoint = null;
    private bool isCalibrating = false;
    private float pixelsPerMillimeter = 0f;
    private float referenceObjectWidth = 86f;
    private Vector2? calibStart = null;
    private Vector2? calibEnd = null;

    private bool isRectangleMode = false;
    private List<Vector2> rectanglePoints = new List<Vector2>();

    private LineRenderer lineRenderer;
    private GameObject lineObject;

    void Awake()
    {
        calibrateButton?.onClick.AddListener(StartCalibration);
        clearButton?.onClick.AddListener(ClearAll);
        measureModeButton?.onClick.AddListener(ToggleMeasureMode);

        CreateLineRenderer();
    }

    void Start()
    {
        referenceObjectWidth = defaultReferenceWidth;
        LoadCalibration();

        Texture2D videoTex = GetVideoTexture();
        if (videoTex != null && videoDisplay != null)
        {
            videoDisplay.texture = videoTex;
            if (debugMode)
            {
                Debug.Log("ARDistanceMeasure: 已获取视频纹理");
            }
        }

        SetupClickHandling();
        UpdateInstructionText();
        UpdateMeasureModeText();
    }

    private Texture2D GetVideoTexture()
    {
        if (esp32Controller != null)
        {
            return esp32Controller.GetVideoTexture();
        }
        else if (cameraCaller != null && cameraCaller.IsCameraInitialized())
        {
            WebCamTexture webCam = cameraCaller.GetWebCamTexture();
            if (webCam != null)
            {
                Texture2D tex = new Texture2D(webCam.width, webCam.height, TextureFormat.RGB24, false);
                tex.SetPixels(webCam.GetPixels());
                tex.Apply();
                return tex;
            }
        }
        return null;
    }

    private void CreateLineRenderer()
    {
        lineObject = new GameObject("MeasurementLine");
        lineObject.transform.SetParent(transform);
        lineRenderer = lineObject.AddComponent<LineRenderer>();
        lineRenderer.material = new Material(Shader.Find("Unlit/Color"));
        lineRenderer.startWidth = 2f;
        lineRenderer.endWidth = 2f;
        lineRenderer.positionCount = 0;
        lineRenderer.enabled = false;
    }

    void SetupClickHandling()
    {
        if (videoDisplay == null)
        {
            Debug.LogError("ARDistanceMeasure: videoDisplay is null!");
            return;
        }

        EnsureGraphicRaycaster();
        EnsureEventSystem();

        var eventTrigger = videoDisplay.gameObject.GetComponent<EventTrigger>();
        if (eventTrigger == null)
        {
            eventTrigger = videoDisplay.gameObject.AddComponent<EventTrigger>();
        }

        EventTrigger.Entry pointerClickEntry = new EventTrigger.Entry();
        pointerClickEntry.eventID = EventTriggerType.PointerClick;
        pointerClickEntry.callback.AddListener((data) => { OnPointerClick((PointerEventData)data); });
        eventTrigger.triggers.Add(pointerClickEntry);
    }

    void EnsureGraphicRaycaster()
    {
        GraphicRaycaster raycaster = videoDisplay.GetComponent<GraphicRaycaster>();
        if (raycaster == null)
        {
            videoDisplay.gameObject.AddComponent<GraphicRaycaster>();
        }
    }

    void EnsureEventSystem()
    {
        EventSystem eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<StandaloneInputModule>();
        }
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            HandleMouseClickFallback();
        }

        UpdateLineRenderer();
    }

    void HandleMouseClickFallback()
    {
        if (videoDisplay == null) return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        Vector2 localPoint;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            videoDisplay.rectTransform,
            Input.mousePosition,
            null,
            out localPoint))
        {
            Rect rect = videoDisplay.rectTransform.rect;
            if (localPoint.x >= -rect.width / 2 && localPoint.x <= rect.width / 2 &&
                localPoint.y >= -rect.height / 2 && localPoint.y <= rect.height / 2)
            {
                float x = (localPoint.x + rect.width / 2) / rect.width;
                float y = (localPoint.y + rect.height / 2) / rect.height;
                Vector2 normalizedPoint = new Vector2(x, y);
                ProcessClick(normalizedPoint);
            }
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (videoDisplay == null) return;

        Vector2 localPoint;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            videoDisplay.rectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out localPoint))
        {
            Rect rect = videoDisplay.rectTransform.rect;
            float x = (localPoint.x + rect.width / 2) / rect.width;
            float y = (localPoint.y + rect.height / 2) / rect.height;
            Vector2 normalizedPoint = new Vector2(x, y);
            ProcessClick(normalizedPoint);
        }
    }

    void ProcessClick(Vector2 normalizedPoint)
    {
        if (normalizedPoint.x < 0 || normalizedPoint.x > 1 ||
            normalizedPoint.y < 0 || normalizedPoint.y > 1)
        {
            if (debugMode)
            {
                Debug.LogWarning($"Click outside bounds: ({normalizedPoint.x:F2}, {normalizedPoint.y:F2})");
            }
            return;
        }

        if (isCalibrating)
        {
            HandleCalibrationClick(normalizedPoint);
        }
        else
        {
            HandleMeasurementClick(normalizedPoint);
        }
    }

    void HandleCalibrationClick(Vector2 point)
    {
        if (!calibStart.HasValue)
        {
            calibStart = point;
            UpdateCalibrationText($"请点击参考物体的另一端...");
            instructionText.text = "校准中: 已选择第一个点";
        }
        else
        {
            calibEnd = point;
            CompleteCalibration();
        }
    }

    void HandleMeasurementClick(Vector2 point)
    {
        if (isRectangleMode)
        {
            HandleRectangleMeasurement(point);
        }
        else
        {
            HandleLineMeasurement(point);
        }
    }

    void HandleLineMeasurement(Vector2 point)
    {
        if (!startPoint.HasValue)
        {
            startPoint = point;
            measurementText.text = "请点击第二个点...";
            instructionText.text = "测量中: 已选择起点";
        }
        else
        {
            endPoint = point;
            CalculateLineDistance();
        }
    }

    void HandleRectangleMeasurement(Vector2 point)
    {
        rectanglePoints.Add(point);

        if (rectanglePoints.Count == 1)
        {
            measurementText.text = "请点击第二点（对角点）...";
            instructionText.text = "矩形测量: 选择第一个对角点";
        }
        else if (rectanglePoints.Count == 2)
        {
            CalculateRectangleDimensions();
        }
    }

    public void StartCalibration()
    {
        isCalibrating = true;
        calibStart = null;
        calibEnd = null;
        startPoint = null;
        endPoint = null;
        rectanglePoints.Clear();

        UpdateCalibrationText($"请将参考物体（约{referenceObjectWidth}mm）放在镜头前，点击物体两端进行校准");
        measurementText.text = "校准模式";
        instructionText.text = "校准: 点击参考物体的第一个端点";
        UpdateLineRenderer();
    }

    void CompleteCalibration()
    {
        if (!calibStart.HasValue || !calibEnd.HasValue) return;

        float pixelDistance = Vector2.Distance(calibStart.Value, calibEnd.Value);
        float actualPixelDistance = CalculateActualPixelDistance(pixelDistance);

        pixelsPerMillimeter = actualPixelDistance / referenceObjectWidth;

        SaveCalibration();

        isCalibrating = false;
        UpdateCalibrationText($"校准完成! 比例: {pixelsPerMillimeter:F2} 像素/mm (已保存)");
        measurementText.text = "准备开始测量";
        instructionText.text = "点击画面两点进行距离测量";
        UpdateLineRenderer();
    }

    float CalculateActualPixelDistance(float normalizedDistance)
    {
        float textureWidth = videoDisplay.texture != null ? videoDisplay.texture.width : 640f;
        float textureHeight = videoDisplay.texture != null ? videoDisplay.texture.height : 480f;

        float rectWidth = videoDisplay.rectTransform.rect.width;
        float rectHeight = videoDisplay.rectTransform.rect.height;

        float scaleX = textureWidth / rectWidth;
        float scaleY = textureHeight / rectHeight;
        float avgScale = (scaleX + scaleY) / 2;

        return normalizedDistance * avgScale * Mathf.Min(rectWidth, rectHeight);
    }

    void CalculateLineDistance()
    {
        if (!startPoint.HasValue || !endPoint.HasValue) return;

        if (pixelsPerMillimeter <= 0)
        {
            measurementText.text = "请先进行校准!";
            instructionText.text = "错误: 未校准";
            startPoint = null;
            endPoint = null;
            return;
        }

        float pixelDistance = Vector2.Distance(startPoint.Value, endPoint.Value);
        float actualPixelDistance = CalculateActualPixelDistance(pixelDistance);
        float distanceMm = actualPixelDistance / pixelsPerMillimeter;
        float distanceCm = distanceMm / 10f;
        float distanceInch = distanceMm / 25.4f;

        measurementText.text = $"距离: {distanceMm:F1} mm ({distanceCm:F1} cm / {distanceInch:F2} inch)";
        instructionText.text = "测量完成，点击任意位置继续";

        startPoint = null;
        endPoint = null;
    }

    void CalculateRectangleDimensions()
    {
        if (rectanglePoints.Count < 2) return;
        if (pixelsPerMillimeter <= 0)
        {
            measurementText.text = "请先进行校准!";
            instructionText.text = "错误: 未校准";
            rectanglePoints.Clear();
            return;
        }

        Vector2 p1 = rectanglePoints[0];
        Vector2 p2 = rectanglePoints[1];

        float widthPixels = Mathf.Abs(p2.x - p1.x);
        float heightPixels = Mathf.Abs(p2.y - p1.y);

        float actualWidthPixels = CalculateActualPixelDistance(widthPixels);
        float actualHeightPixels = CalculateActualPixelDistance(heightPixels);

        float widthMm = actualWidthPixels / pixelsPerMillimeter;
        float heightMm = actualHeightPixels / pixelsPerMillimeter;
        float widthCm = widthMm / 10f;
        float heightCm = heightMm / 10f;

        float areaMm2 = widthMm * heightMm;
        float areaCm2 = areaMm2 / 100f;

        measurementText.text = $"尺寸: 宽 {widthMm:F1}mm x 高 {heightMm:F1}mm\n面积: {areaMm2:F1}mm² ({areaCm2:F1}cm²)";
        instructionText.text = "矩形测量完成";

        rectanglePoints.Clear();
    }

    public void ToggleMeasureMode()
    {
        isRectangleMode = !isRectangleMode;
        UpdateMeasureModeText();
        ClearAll();
    }

    void UpdateMeasureModeText()
    {
        if (measureModeText != null)
        {
            measureModeText.text = isRectangleMode ? "矩形模式" : "线段模式";
        }
        if (measureModeButton != null)
        {
            measureModeButton.GetComponentInChildren<TextMeshProUGUI>()?.SetText(isRectangleMode ? "切换到线段模式" : "切换到矩形模式");
        }
    }

    public void ClearAll()
    {
        startPoint = null;
        endPoint = null;
        calibStart = null;
        calibEnd = null;
        rectanglePoints.Clear();
        isCalibrating = false;

        measurementText.text = "准备开始测量";
        UpdateCalibrationText(pixelsPerMillimeter > 0 ?
            $"当前比例: {pixelsPerMillimeter:F2} 像素/mm" :
            "未校准 - 点击校准按钮开始");
        UpdateInstructionText();
        UpdateLineRenderer();
    }

    void UpdateInstructionText()
    {
        if (instructionText == null) return;

        if (isCalibrating)
        {
            instructionText.text = "校准中: 点击参考物体两端";
        }
        else if (pixelsPerMillimeter <= 0)
        {
            instructionText.text = "请先点击校准按钮进行校准";
        }
        else if (isRectangleMode)
        {
            instructionText.text = "矩形模式: 点击两个对角点测量长宽";
        }
        else
        {
            instructionText.text = "线段模式: 点击两点测量距离";
        }
    }

    void UpdateCalibrationText(string text)
    {
        if (calibrationText != null)
        {
            calibrationText.text = text;
        }
    }

    void UpdateLineRenderer()
    {
        if (lineRenderer == null) return;

        List<Vector3> positions = new List<Vector3>();

        if (isCalibrating)
        {
            lineRenderer.material.color = calibrationColor;
            if (calibStart.HasValue)
            {
                positions.Add(GetWorldPosition(calibStart.Value));
            }
            if (calibEnd.HasValue)
            {
                positions.Add(GetWorldPosition(calibEnd.Value));
            }
        }
        else if (isRectangleMode && rectanglePoints.Count > 0)
        {
            lineRenderer.material.color = rectangleColor;
            foreach (var point in rectanglePoints)
            {
                positions.Add(GetWorldPosition(point));
            }
            if (rectanglePoints.Count == 2)
            {
                Vector2 p1 = rectanglePoints[0];
                Vector2 p2 = rectanglePoints[1];
                positions.Add(GetWorldPosition(new Vector2(p2.x, p1.y)));
                positions.Add(GetWorldPosition(new Vector2(p1.x, p2.y)));
                positions.Add(GetWorldPosition(p1));
            }
        }
        else
        {
            lineRenderer.material.color = measureColor;
            if (startPoint.HasValue)
            {
                positions.Add(GetWorldPosition(startPoint.Value));
            }
            if (endPoint.HasValue)
            {
                positions.Add(GetWorldPosition(endPoint.Value));
            }
        }

        if (positions.Count > 0)
        {
            lineRenderer.positionCount = positions.Count;
            lineRenderer.SetPositions(positions.ToArray());
            lineRenderer.enabled = true;
        }
        else
        {
            lineRenderer.enabled = false;
        }
    }

    Vector3 GetWorldPosition(Vector2 normalizedPoint)
    {
        if (videoDisplay == null) return Vector3.zero;

        Rect rect = videoDisplay.rectTransform.rect;
        Vector2 center = videoDisplay.rectTransform.position;
        float x = center.x + (normalizedPoint.x - 0.5f) * rect.width;
        float y = center.y + (normalizedPoint.y - 0.5f) * rect.height;
        return new Vector3(x, y, 0);
    }

    void OnDrawGizmos()
    {
        if (videoDisplay == null) return;

        Vector2 GetGizmoPosition(Vector2 normalizedPoint)
        {
            Rect rect = videoDisplay.rectTransform.rect;
            Vector2 center = videoDisplay.rectTransform.position;
            float x = center.x + (normalizedPoint.x - 0.5f) * rect.width;
            float y = center.y + (normalizedPoint.y - 0.5f) * rect.height;
            return new Vector2(x, y);
        }

        if (isCalibrating)
        {
            Gizmos.color = calibrationColor;
            if (calibStart.HasValue)
            {
                Vector2 pos = GetGizmoPosition(calibStart.Value);
                Gizmos.DrawSphere(new Vector3(pos.x, pos.y, 0), 10f);
            }
            if (calibEnd.HasValue)
            {
                Vector2 pos = GetGizmoPosition(calibEnd.Value);
                Gizmos.DrawSphere(new Vector3(pos.x, pos.y, 0), 10f);
                if (calibStart.HasValue)
                {
                    Gizmos.DrawLine(
                        new Vector3(GetGizmoPosition(calibStart.Value).x, GetGizmoPosition(calibStart.Value).y, 0),
                        new Vector3(pos.x, pos.y, 0)
                    );
                }
            }
        }
        else if (!isRectangleMode)
        {
            Gizmos.color = measureColor;
            if (startPoint.HasValue)
            {
                Vector2 pos = GetGizmoPosition(startPoint.Value);
                Gizmos.DrawSphere(new Vector3(pos.x, pos.y, 0), 10f);
            }
            if (endPoint.HasValue)
            {
                Vector2 pos = GetGizmoPosition(endPoint.Value);
                Gizmos.DrawSphere(new Vector3(pos.x, pos.y, 0), 10f);
                if (startPoint.HasValue)
                {
                    Gizmos.DrawLine(
                        new Vector3(GetGizmoPosition(startPoint.Value).x, GetGizmoPosition(startPoint.Value).y, 0),
                        new Vector3(pos.x, pos.y, 0)
                    );
                }
            }
        }
        else if (rectanglePoints.Count > 0)
        {
            Gizmos.color = rectangleColor;
            foreach (var point in rectanglePoints)
            {
                Vector2 pos = GetGizmoPosition(point);
                Gizmos.DrawSphere(new Vector3(pos.x, pos.y, 0), 10f);
            }
            if (rectanglePoints.Count == 2)
            {
                Vector2 p1 = GetGizmoPosition(rectanglePoints[0]);
                Vector2 p2 = GetGizmoPosition(rectanglePoints[1]);
                Gizmos.DrawLine(new Vector3(p1.x, p1.y, 0), new Vector3(p2.x, p1.y, 0));
                Gizmos.DrawLine(new Vector3(p2.x, p1.y, 0), new Vector3(p2.x, p2.y, 0));
                Gizmos.DrawLine(new Vector3(p2.x, p2.y, 0), new Vector3(p1.x, p2.y, 0));
                Gizmos.DrawLine(new Vector3(p1.x, p2.y, 0), new Vector3(p1.x, p1.y, 0));
            }
        }
    }

    public float GetPixelsPerMillimeter()
    {
        return pixelsPerMillimeter;
    }

    public bool IsCalibrated()
    {
        return pixelsPerMillimeter > 0;
    }

    public bool IsCalibrating()
    {
        return isCalibrating;
    }

    public bool IsRectangleMode()
    {
        return isRectangleMode;
    }

    private const string CalibrationKey = "ARDistanceCalibration";
    private const string ReferenceWidthKey = "ARDistanceReferenceWidth";

    private void SaveCalibration()
    {
        PlayerPrefs.SetFloat(CalibrationKey, pixelsPerMillimeter);
        PlayerPrefs.SetFloat(ReferenceWidthKey, referenceObjectWidth);
        PlayerPrefs.Save();

        if (debugMode)
        {
            Debug.Log($"校准值已保存: {pixelsPerMillimeter:F2} 像素/mm");
        }
    }

    private void LoadCalibration()
    {
        if (PlayerPrefs.HasKey(CalibrationKey))
        {
            pixelsPerMillimeter = PlayerPrefs.GetFloat(CalibrationKey);
            referenceObjectWidth = PlayerPrefs.GetFloat(ReferenceWidthKey, defaultReferenceWidth);

            if (debugMode)
            {
                Debug.Log($"已加载校准值: {pixelsPerMillimeter:F2} 像素/mm");
            }
        }
        else
        {
            if (debugMode)
            {
                Debug.Log("未找到保存的校准值");
            }
        }
    }

    public void ClearCalibrationData()
    {
        PlayerPrefs.DeleteKey(CalibrationKey);
        PlayerPrefs.DeleteKey(ReferenceWidthKey);
        PlayerPrefs.Save();
        pixelsPerMillimeter = 0f;

        if (debugMode)
        {
            Debug.Log("校准数据已清除");
        }
    }
}