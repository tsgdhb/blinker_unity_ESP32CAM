using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Mediapipe;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Unity.Collections;
using System.IO;
using UnityEngine.Networking;

public class ARCarRunner : MonoBehaviour
{
    [Header("UI 引用")]
    public RawImage cameraDisplay;
    public GestureController gestureBrain;
    public HandVisualizer handVisualizer;

    [Header("模型设置")]
    public string modelName = "hand_landmarker.task";

    private WebCamTexture _webCamTexture;
    private HandLandmarker _handLandmarker;
    private bool _isInitialized = false;
    private Color32[] _pixelData;
    private NativeArray<byte> _byteBuffer;

    private readonly object _lock = new object();
    private HandLandmarkerResult _latestResult;
    private bool _hasNewResult = false;

    IEnumerator Start()
    {
        _webCamTexture = new WebCamTexture(1280, 720);
        _webCamTexture.Play();
        if (cameraDisplay != null) cameraDisplay.texture = _webCamTexture;

        string destPath = Path.Combine(Application.persistentDataPath, modelName);
        string srcPath = Path.Combine(Application.streamingAssetsPath, modelName);

        if (Application.platform == RuntimePlatform.Android)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(srcPath))
            {
                yield return request.SendWebRequest();
                File.WriteAllBytes(destPath, request.downloadHandler.data);
            }
        }
        else
        {
            if (File.Exists(srcPath)) File.Copy(srcPath, destPath, true);
            else destPath = srcPath;
        }

        yield return new WaitUntil(() => _webCamTexture.width > 100);
        _pixelData = new Color32[_webCamTexture.width * _webCamTexture.height];
        _byteBuffer = new NativeArray<byte>(_pixelData.Length * 4, Allocator.Persistent);

        try
        {
            var options = new HandLandmarkerOptions(new Mediapipe.Tasks.Core.BaseOptions(modelAssetPath: destPath),
                runningMode: Mediapipe.Tasks.Vision.Core.RunningMode.LIVE_STREAM, numHands: 1, resultCallback: OnResult);
            _handLandmarker = HandLandmarker.CreateFromOptions(options);
            _isInitialized = true;
        }
        catch (System.Exception e) { Debug.LogError("AI Init Failed: " + e.Message); }
    }

    void Update()
    {
        if (!_isInitialized || _webCamTexture == null || !_webCamTexture.didUpdateThisFrame) return;

        _webCamTexture.GetPixels32(_pixelData);
        for (int i = 0; i < _pixelData.Length; i++)
        {
            _byteBuffer[i * 4] = _pixelData[i].r;
            _byteBuffer[i * 4 + 1] = _pixelData[i].g;
            _byteBuffer[i * 4 + 2] = _pixelData[i].b;
            _byteBuffer[i * 4 + 3] = _pixelData[i].a;
        }

        unsafe
        {
            using (var image = new Mediapipe.Image(Mediapipe.ImageFormat.Types.Format.Srgba, _webCamTexture.width, _webCamTexture.height, _webCamTexture.width * 4, _byteBuffer))
            {
                _handLandmarker.DetectAsync(image, (long)(Time.realtimeSinceStartup * 1000));
            }
        }

        HandLandmarkerResult res = default;
        bool hasRes = false;
        lock (_lock) { if (_hasNewResult) { res = _latestResult; _hasNewResult = false; hasRes = true; } }

        if (hasRes && res.handLandmarks != null && res.handLandmarks.Count > 0)
        {
            if (handVisualizer != null) handVisualizer.UpdateSkeleton(res.handLandmarks);
            if (gestureBrain != null) gestureBrain.ProcessFromVisualizer(handVisualizer.GetCurrentSmoothedPoints());
        }
        else
        {
            if (handVisualizer != null) handVisualizer.UpdateSkeleton(null);
            if (gestureBrain != null) gestureBrain.HandleHandLost();
        }
    }

    private void OnResult(HandLandmarkerResult result, Mediapipe.Image image, long timestamp)
    {
        lock (_lock) { _latestResult = result; _hasNewResult = true; }
    }

    void OnDestroy()
    {
        if (_webCamTexture != null) _webCamTexture.Stop();
        if (_byteBuffer.IsCreated) _byteBuffer.Dispose();
        if (_handLandmarker != null) _handLandmarker.Close();
    }
}