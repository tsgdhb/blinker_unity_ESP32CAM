using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class ARColorRecognition : MonoBehaviour
{
    [Header("UI设置")]
    public RawImage videoDisplay;
    public Text resultText;
    public Text statusText;

    [Header("识别区域设置")]
    public float detectionAreaSize = 0.5f;
    public Color areaBorderColor = Color.yellow;
    public float areaBorderWidth = 3f;

    [Header("颜色识别设置")]
    public float minBlobSize = 30f;
    public float maxBlobSize = 2000f;
    public float saturationThreshold = 0.15f;
    public float colorMatchThreshold = 0.5f;
    public float trackingSmooth = 0.4f;
    public int minDetectionFrames = 1;

    private WebCamTexture webCamTexture;
    private List<TrackedBlob> trackedBlobs = new List<TrackedBlob>();
    private Rect detectionRect;

    private struct TrackedBlob
    {
        public string colorName;
        public Color boxColor;
        public Rect rect;
        public Rect smoothRect;
        public int frameCount;
        public int totalFrames;
    }

    private ColorConfig[] colorConfigs = new ColorConfig[]
    {
        new ColorConfig { name = "红色", rMin = 0.35f, rMax = 1f, gMin = 0f, gMax = 0.6f, bMin = 0f, bMax = 0.6f, color = Color.red },
        new ColorConfig { name = "绿色", rMin = 0f, rMax = 0.6f, gMin = 0.35f, gMax = 1f, bMin = 0f, bMax = 0.6f, color = Color.green },
        new ColorConfig { name = "蓝色", rMin = 0f, rMax = 0.6f, gMin = 0f, gMax = 0.6f, bMin = 0.35f, bMax = 1f, color = Color.blue },
        new ColorConfig { name = "黄色", rMin = 0.5f, rMax = 1f, gMin = 0.5f, gMax = 1f, bMin = 0f, bMax = 0.5f, color = Color.yellow },
        new ColorConfig { name = "紫色", rMin = 0.3f, rMax = 1f, gMin = 0f, gMax = 0.5f, bMin = 0.3f, bMax = 1f, color = new Color(1, 0, 1) },
        new ColorConfig { name = "橙色", rMin = 0.6f, rMax = 1f, gMin = 0.2f, gMax = 0.7f, bMin = 0f, bMax = 0.4f, color = new Color(1, 0.5f, 0) },
        new ColorConfig { name = "粉色", rMin = 0.7f, rMax = 1f, gMin = 0.3f, gMax = 0.8f, bMin = 0.3f, bMax = 0.9f, color = new Color(1, 0.7f, 0.8f) },
        new ColorConfig { name = "青色", rMin = 0f, rMax = 0.5f, gMin = 0.4f, gMax = 1f, bMin = 0.4f, bMax = 1f, color = Color.cyan }
    };

    private struct ColorConfig
    {
        public string name;
        public float rMin, rMax, gMin, gMax, bMin, bMax;
        public Color color;
    }

    void Start()
    {
        InitializeWebCam();
    }

    void InitializeWebCam()
    {
        WebCamDevice[] devices = WebCamTexture.devices;

        if (devices.Length == 0)
        {
            statusText.text = "未找到摄像头";
            return;
        }

        string selectedDevice = devices[0].name;
        foreach (var device in devices)
        {
            if (!device.isFrontFacing)
            {
                selectedDevice = device.name;
                break;
            }
        }

        webCamTexture = new WebCamTexture(selectedDevice, 640, 480, 30);
        videoDisplay.texture = webCamTexture;
        webCamTexture.Play();

        statusText.text = "摄像头已启动";
    }

    void Update()
    {
        if (webCamTexture == null || !webCamTexture.isPlaying)
            return;

        UpdateDetectionRect();

        if (webCamTexture.didUpdateThisFrame)
        {
            DetectColors();
            UpdateResultText();
        }
    }

    void UpdateDetectionRect()
    {
        if (webCamTexture == null) return;

        float centerX = webCamTexture.width / 2f;
        float centerY = webCamTexture.height / 2f;
        float sizeX = webCamTexture.width * detectionAreaSize;
        float sizeY = webCamTexture.height * detectionAreaSize;

        detectionRect = new Rect(centerX - sizeX / 2, centerY - sizeY / 2, sizeX, sizeY);
    }

    void DetectColors()
    {
        Color[] pixels = webCamTexture.GetPixels();
        int width = webCamTexture.width;
        int height = webCamTexture.height;
        bool[,] visited = new bool[width, height];
        List<TrackedBlob> newBlobs = new List<TrackedBlob>();

        int startX = (int)detectionRect.x;
        int endX = (int)(detectionRect.x + detectionRect.width);
        int startY = (int)detectionRect.y;
        int endY = (int)(detectionRect.y + detectionRect.height);

        for (int y = startY; y < endY; y += 2)
        {
            for (int x = startX; x < endX; x += 2)
            {
                if (!visited[x, y])
                {
                    Color pixelColor = pixels[y * width + x];

                    if (!IsValidColor(pixelColor))
                        continue;

                    ColorConfig detectedColor = DetectColor(pixelColor);

                    if (detectedColor.name != "")
                    {
                        List<Vector2> blobPixels = FindBlob(pixels, width, height, x, y, visited, detectedColor);

                        int blobSize = blobPixels.Count * 4;
                        if (blobSize >= minBlobSize && blobSize <= maxBlobSize)
                        {
                            TrackedBlob blob = CreateBlob(blobPixels, detectedColor);
                            newBlobs.Add(blob);
                        }
                    }
                }
            }
        }

        UpdateTrackedBlobs(newBlobs);
    }

    bool IsValidColor(Color color)
    {
        float max = Mathf.Max(color.r, color.g, color.b);
        float min = Mathf.Min(color.r, color.g, color.b);
        float saturation = max > 0 ? (max - min) / max : 0;

        return saturation > saturationThreshold && max > 0.25f;
    }

    ColorConfig DetectColor(Color color)
    {
        float r = color.r, g = color.g, b = color.b;

        float bestMatch = float.MaxValue;
        ColorConfig bestConfig = new ColorConfig();

        foreach (var config in colorConfigs)
        {
            float rDiff = Mathf.Abs(r - (config.rMin + config.rMax) / 2);
            float gDiff = Mathf.Abs(g - (config.gMin + config.gMax) / 2);
            float bDiff = Mathf.Abs(b - (config.bMin + config.bMax) / 2);

            float totalDiff = rDiff + gDiff + bDiff;

            if (totalDiff < bestMatch && totalDiff < colorMatchThreshold)
            {
                if (r >= config.rMin - 0.2f && r <= config.rMax + 0.2f &&
                    g >= config.gMin - 0.2f && g <= config.gMax + 0.2f &&
                    b >= config.bMin - 0.2f && b <= config.bMax + 0.2f)
                {
                    bestMatch = totalDiff;
                    bestConfig = config;
                }
            }
        }
        return bestConfig;
    }

    List<Vector2> FindBlob(Color[] pixels, int width, int height, int startX, int startY, bool[,] visited, ColorConfig targetColor)
    {
        List<Vector2> blobPixels = new List<Vector2>();
        Queue<Vector2> queue = new Queue<Vector2>();

        queue.Enqueue(new Vector2(startX, startY));
        visited[startX, startY] = true;

        while (queue.Count > 0)
        {
            Vector2 point = queue.Dequeue();
            int x = (int)point.x;
            int y = (int)point.y;

            blobPixels.Add(point);

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx * 2;
                    int ny = y + dy * 2;

                    if (nx >= 0 && nx < width && ny >= 0 && ny < height && !visited[nx, ny])
                    {
                        Color pixelColor = pixels[ny * width + nx];
                        if (IsColorMatch(pixelColor, targetColor))
                        {
                            visited[nx, ny] = true;
                            queue.Enqueue(new Vector2(nx, ny));
                        }
                    }
                }
            }
        }
        return blobPixels;
    }

    bool IsColorMatch(Color color, ColorConfig config)
    {
        return color.r >= config.rMin - 0.25f && color.r <= config.rMax + 0.25f &&
               color.g >= config.gMin - 0.25f && color.g <= config.gMax + 0.25f &&
               color.b >= config.bMin - 0.25f && color.b <= config.bMax + 0.25f;
    }

    TrackedBlob CreateBlob(List<Vector2> pixels, ColorConfig config)
    {
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;

        foreach (var p in pixels)
        {
            minX = Mathf.Min(minX, p.x);
            maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y);
            maxY = Mathf.Max(maxY, p.y);
        }

        Rect rect = new Rect(minX * 2, minY * 2, (maxX - minX + 1) * 2, (maxY - minY + 1) * 2);

        return new TrackedBlob
        {
            colorName = config.name,
            boxColor = config.color,
            rect = rect,
            smoothRect = rect,
            frameCount = 1,
            totalFrames = 1
        };
    }

    void UpdateTrackedBlobs(List<TrackedBlob> newBlobs)
    {
        List<TrackedBlob> updatedBlobs = new List<TrackedBlob>();

        foreach (var newBlob in newBlobs)
        {
            bool matched = false;

            foreach (var existingBlob in trackedBlobs)
            {
                if (Mathf.Abs(newBlob.rect.center.x - existingBlob.smoothRect.center.x) < 80 &&
                    Mathf.Abs(newBlob.rect.center.y - existingBlob.smoothRect.center.y) < 80)
                {
                    TrackedBlob updated = existingBlob;
                    updated.rect = newBlob.rect;
                    updated.smoothRect.x = Mathf.Lerp(existingBlob.smoothRect.x, newBlob.rect.x, trackingSmooth);
                    updated.smoothRect.y = Mathf.Lerp(existingBlob.smoothRect.y, newBlob.rect.y, trackingSmooth);
                    updated.smoothRect.width = Mathf.Lerp(existingBlob.smoothRect.width, newBlob.rect.width, trackingSmooth);
                    updated.smoothRect.height = Mathf.Lerp(existingBlob.smoothRect.height, newBlob.rect.height, trackingSmooth);
                    updated.frameCount++;
                    updated.totalFrames++;
                    updatedBlobs.Add(updated);
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                TrackedBlob newTrackedBlob = new TrackedBlob();
                newTrackedBlob.colorName = newBlob.colorName;
                newTrackedBlob.boxColor = newBlob.boxColor;
                newTrackedBlob.rect = newBlob.rect;
                newTrackedBlob.smoothRect = newBlob.rect;
                newTrackedBlob.frameCount = newBlob.frameCount;
                newTrackedBlob.totalFrames = newBlob.totalFrames;
                updatedBlobs.Add(newTrackedBlob);
            }
        }

        trackedBlobs = updatedBlobs.FindAll(b => b.frameCount > 0);
        trackedBlobs.Sort((a, b) => b.totalFrames.CompareTo(a.totalFrames));
        if (trackedBlobs.Count > 2) trackedBlobs.RemoveRange(2, trackedBlobs.Count - 2);
    }

    void UpdateResultText()
    {
        var validBlobs = trackedBlobs.FindAll(b => b.totalFrames >= minDetectionFrames);

        if (validBlobs.Count == 0)
        {
            resultText.text = "";
            return;
        }

        if (validBlobs.Count == 1)
        {
            resultText.text = validBlobs[0].colorName;
            resultText.color = validBlobs[0].boxColor;
        }
        else if (validBlobs.Count == 2)
        {
            string mixed = GetMixedColorName(validBlobs[0].colorName, validBlobs[1].colorName);
            resultText.text = $"{validBlobs[0].colorName} + {validBlobs[1].colorName} = {mixed}";
            resultText.color = Color.white;
        }
    }

    string GetMixedColorName(string c1, string c2)
    {
        if ((c1 == "红色" && c2 == "黄色") || (c1 == "黄色" && c2 == "红色")) return "橙色";
        if ((c1 == "红色" && c2 == "蓝色") || (c1 == "蓝色" && c2 == "红色")) return "紫色";
        if ((c1 == "蓝色" && c2 == "黄色") || (c1 == "黄色" && c2 == "蓝色")) return "绿色";
        return "混合色";
    }

    void OnGUI()
    {
        if (videoDisplay == null || webCamTexture == null)
            return;

        float scaleX = Screen.width / (float)webCamTexture.width;
        float scaleY = Screen.height / (float)webCamTexture.height;
        float scale = Mathf.Min(scaleX, scaleY);

        DrawDetectionArea(scale);

        var validBlobs = trackedBlobs.FindAll(b => b.totalFrames >= minDetectionFrames);

        if (validBlobs.Count == 0)
            return;

        foreach (var blob in validBlobs)
        {
            float left = blob.smoothRect.x * scale;
            float top = Screen.height - blob.smoothRect.y * scale - blob.smoothRect.height * scale;
            float width = blob.smoothRect.width * scale;
            float height = blob.smoothRect.height * scale;

            GUI.color = blob.boxColor;

            GUI.DrawTexture(new Rect(left - 3, top - 3, width + 6, 3), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(left - 3, top + height, width + 6, 3), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(left - 3, top, 3, height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(left + width, top, 3, height), Texture2D.whiteTexture);

            float labelWidth = Mathf.Max(width, 80);
            Rect labelRect = new Rect(left - (labelWidth - width) / 2, top - 30, labelWidth, 25);

            GUIStyle style = new GUIStyle();
            style.normal.textColor = blob.boxColor;
            style.fontSize = 18;
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.padding = new RectOffset(5, 5, 0, 0);

            GUI.Label(labelRect, blob.colorName, style);
        }

        GUI.color = Color.white;
    }

    void DrawDetectionArea(float scale)
    {
        float left = detectionRect.x * scale;
        float top = Screen.height - detectionRect.y * scale - detectionRect.height * scale;
        float width = detectionRect.width * scale;
        float height = detectionRect.height * scale;

        GUI.color = areaBorderColor;

        GUI.DrawTexture(new Rect(left - areaBorderWidth, top - areaBorderWidth, width + areaBorderWidth * 2, areaBorderWidth), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(left - areaBorderWidth, top + height, width + areaBorderWidth * 2, areaBorderWidth), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(left - areaBorderWidth, top, areaBorderWidth, height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(left + width, top, areaBorderWidth, height), Texture2D.whiteTexture);

        GUI.color = Color.white;
    }

    void OnDestroy()
    {
        if (webCamTexture != null)
        {
            webCamTexture.Stop();
            Destroy(webCamTexture);
        }
    }
}