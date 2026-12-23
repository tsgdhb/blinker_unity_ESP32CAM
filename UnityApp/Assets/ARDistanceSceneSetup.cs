using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

[ExecuteInEditMode]
public class ARDistanceSceneSetup : MonoBehaviour
{
    public bool autoSetup = false;

    void Update()
    {
        if (autoSetup)
        {
            autoSetup = false;
            SetupScene();
        }
    }

    void SetupScene()
    {
        EnsureEventSystem();
        EnsureCanvas();

        GameObject manager = new GameObject("ARDistanceManager");
        ARDistanceManager arManager = manager.AddComponent<ARDistanceManager>();

        Canvas canvas = FindObjectOfType<Canvas>();

        arManager.videoDisplay = CreateRawImage(canvas, "VideoDisplay", new Rect(0, 0, Screen.width, Screen.height), new Vector2(0.5f, 0.5f));

        arManager.statusText = CreateText(canvas, "StatusText", new Rect(10, Screen.height - 40, 300, 30), new Vector2(0, 1));
        arManager.statusText.color = Color.green;
        arManager.statusText.fontSize = 20;

        arManager.measurementText = CreateText(canvas, "MeasurementText", new Rect(Screen.width / 2 - 150, 10, 300, 60), new Vector2(0.5f, 0));
        arManager.measurementText.alignment = TextAlignmentOptions.Center;
        arManager.measurementText.fontSize = 24;
        arManager.measurementText.color = Color.white;

        arManager.calibrationText = CreateText(canvas, "CalibrationText", new Rect(10, Screen.height - 80, 400, 30), new Vector2(0, 1));
        arManager.calibrationText.fontSize = 16;
        arManager.calibrationText.color = Color.yellow;

        arManager.instructionText = CreateText(canvas, "InstructionText", new Rect(Screen.width / 2 - 200, Screen.height - 60, 400, 30), new Vector2(0.5f, 1));
        arManager.instructionText.alignment = TextAlignmentOptions.Center;
        arManager.instructionText.fontSize = 18;
        arManager.instructionText.color = Color.cyan;

        arManager.modeText = CreateText(canvas, "ModeText", new Rect(Screen.width - 100, 10, 100, 30), new Vector2(1, 0));
        arManager.modeText.alignment = TextAlignmentOptions.Right;
        arManager.modeText.fontSize = 18;
        arManager.modeText.color = Color.magenta;

        arManager.calibrateButton = CreateButton(canvas, "CalibrateButton", new Rect(10, 10, 100, 40), "校准");
        arManager.clearButton = CreateButton(canvas, "ClearButton", new Rect(120, 10, 100, 40), "清除");
        arManager.modeButton = CreateButton(canvas, "ModeButton", new Rect(Screen.width - 210, 10, 100, 40), "切换模式");
        arManager.connectButton = CreateButton(canvas, "ConnectButton", new Rect(230, 10, 100, 40), "连接");

        Debug.Log("AR测距场景设置完成！");
    }

    void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }
    }

    void EnsureCanvas()
    {
        if (FindObjectOfType<Canvas>() == null)
        {
            GameObject canvas = new GameObject("Canvas");
            Canvas canvasComp = canvas.AddComponent<Canvas>();
            canvasComp.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.AddComponent<CanvasScaler>();
            canvas.AddComponent<GraphicRaycaster>();
        }
    }

    RawImage CreateRawImage(Canvas parentCanvas, string name, Rect rect, Vector2 pivot)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parentCanvas.transform);

        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;

        RawImage image = obj.AddComponent<RawImage>();
        image.color = Color.black;
        image.raycastTarget = true;

        return image;
    }

    TextMeshProUGUI CreateText(Canvas parentCanvas, string name, Rect rect, Vector2 pivot)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parentCanvas.transform);

        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = pivot;
        rt.anchorMax = pivot;
        rt.anchoredPosition = new Vector2(rect.x, -rect.y);
        rt.sizeDelta = new Vector2(rect.width, rect.height);

        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.text = name;
        text.color = Color.white;
        text.fontSize = 16;

        return text;
    }

    Button CreateButton(Canvas parentCanvas, string name, Rect rect, string buttonText)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parentCanvas.transform);

        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 0);
        rt.anchorMax = new Vector2(0, 0);
        rt.anchoredPosition = new Vector2(rect.x, -rect.y);
        rt.sizeDelta = new Vector2(rect.width, rect.height);

        Button button = obj.AddComponent<Button>();

        Image image = obj.AddComponent<Image>();
        image.color = new Color(0.2f, 0.6f, 1f);
        button.targetGraphic = image;

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(obj.transform);

        RectTransform textRt = textObj.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.anchoredPosition = Vector2.zero;
        textRt.sizeDelta = Vector2.zero;

        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        text.text = buttonText;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 16;
        text.color = Color.white;

        return button;
    }
}