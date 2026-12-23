using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Mediapipe;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Unity.Collections;
using System.IO;
using UnityEngine.Networking;

public class SimpleHandControl : MonoBehaviour
{
    public RawImage cameraDisplay;
    public HandTrackingManager manager;

    private WebCamTexture _webCamTexture;
    private HandLandmarker _handLandmarker;
    private bool _isInitialized = false;
    private Color32[] _pixelData;
    private NativeArray<byte> _byteBuffer;

    private readonly object _lock = new object();
    private HandLandmarkerResult _latestResult;
    private bool _hasNewResult = false;

    private string _libStatus = "Standby";
    private string _stepStatus = "Initializing";

    void OnGUI()
    {
        GUIStyle style = new GUIStyle();
        style.fontSize = 45;
        style.normal.textColor = UnityEngine.Color.red;
        GUI.Label(new UnityEngine.Rect(50, 50, 1800, 100), "Lib: " + _libStatus, style);
        GUI.Label(new UnityEngine.Rect(50, 150, 1800, 100), "Step: " + _stepStatus, style);
    }

    IEnumerator Start()
    {
        _stepStatus = "Forcing JNI Load...";

        // 【核心修复】: 不使用 Mediapipe.Unity.Android，改用安卓系统原生命令加载
        if (Application.platform == RuntimePlatform.Android)
        {
            try
            {
                using (var systemClass = new AndroidJavaClass("java.lang.System"))
                {
                    systemClass.CallStatic("loadLibrary", "mediapipe_jni");
                    _libStatus = "JNI Manual Load OK";
                }
            }
            catch (System.Exception e)
            {
                _libStatus = "JNI Load Error: " + e.Message;
            }
        }

        _stepStatus = "Starting Camera...";
        _webCamTexture = new WebCamTexture(1280, 720);
        _webCamTexture.Play();
        if (cameraDisplay != null) cameraDisplay.texture = _webCamTexture;

        // 等待摄像头 (带 5 秒超时)
        float timer = 0;
        while (_webCamTexture.width < 100 && timer < 5f)
        {
            timer += Time.deltaTime;
            yield return null;
        }
        _stepStatus = "Camera Ready (" + _webCamTexture.width + ")";

        // 处理模型
        string modelName = "hand_landmarker.task";
        string destPath = Path.Combine(Application.persistentDataPath, modelName);
        string srcPath = Path.Combine(Application.streamingAssetsPath, modelName);

        if (Application.platform == RuntimePlatform.Android)
        {
            _stepStatus = "Copying Model...";
            using (UnityWebRequest request = UnityWebRequest.Get(srcPath))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    File.WriteAllBytes(destPath, request.downloadHandler.data);
                }
                else
                {
                    _stepStatus = "Model Copy Failed!";
                    yield break;
                }
            }
        }
        else
        {
            if (File.Exists(srcPath)) File.Copy(srcPath, destPath, true);
        }

        _pixelData = new Color32[_webCamTexture.width * _webCamTexture.height];
        _byteBuffer = new NativeArray<byte>(_pixelData.Length * 4, Allocator.Persistent);

        _stepStatus = "AI Creating...";
        try
        {
            var baseOptions = new Mediapipe.Tasks.Core.BaseOptions(modelAssetPath: destPath);
            var options = new HandLandmarkerOptions(
                baseOptions,
                runningMode: Mediapipe.Tasks.Vision.Core.RunningMode.LIVE_STREAM,
                numHands: 1,
                resultCallback: OnResult
            );
            _handLandmarker = HandLandmarker.CreateFromOptions(options);
            _isInitialized = true;
            _libStatus = "ALL SYSTEMS ACTIVE!";
            _stepStatus = "Ready";
        }
        catch (System.Exception e)
        {
            _libStatus = "AI CREATE CRASH!";
            _stepStatus = "Err: " + e.Message;
        }
    }

    void Update()
    {
        if (_webCamTexture != null && cameraDisplay != null && cameraDisplay.texture != _webCamTexture)
        {
            cameraDisplay.texture = _webCamTexture;
            cameraDisplay.color = UnityEngine.Color.white;
            cameraDisplay.rectTransform.localRotation = Quaternion.Euler(0, 0, -_webCamTexture.videoRotationAngle);
        }

        if (!_isInitialized || _webCamTexture == null || !_webCamTexture.isPlaying) return;

        if (_webCamTexture.didUpdateThisFrame)
        {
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
        }

        bool hasRes = false;
        HandLandmarkerResult res = default;
        lock (_lock) { if (_hasNewResult) { res = _latestResult; _hasNewResult = false; hasRes = true; } }
        if (hasRes && manager != null && res.handLandmarks != null)
        {
            manager.ProcessLandmarks(res.handLandmarks);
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