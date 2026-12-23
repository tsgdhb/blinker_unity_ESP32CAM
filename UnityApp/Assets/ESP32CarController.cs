using System;
using System.Collections;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class ESP32CarController : MonoBehaviour
{
    [Header("网络设置")]
    public string esp32IP = "10.110.148.37"; // 目前的IP
    public int port = 4210; // TCP控制端口号
    public int videoPort = 80; // 视频流端口号 - 修改为80
    public RawImage realCarDisplay;
    public TextMeshProUGUI statusText;

    [HideInInspector] public bool isCarConnected = false;
    private string _lastSentCmd = "";

    // TCP相关变量
    private TcpClient tcpClient;
    private NetworkStream stream;
    private Thread receiveThread;
    private volatile bool isTcpConnected = false; // 使用volatile确保线程可见性
    private bool shouldRunThread = true;
    private object tcpLock = new object(); // 线程锁

    // MJPEG视频流相关变量
    private UnityWebRequest videoRequest;
    private Texture2D videoTexture;
    private bool isVideoStreaming = false;
    private const int MAX_VIDEO_FRAME_SIZE = 300 * 1024; // 300KB

    private System.Action<System.Action> mainThreadEnqueue;

    void Start()
    {
        var dispatcher = UnityMainThreadDispatcher.Instance();
        dispatcher.gameObject.hideFlags = HideFlags.HideInHierarchy;
        mainThreadEnqueue = (action) => dispatcher.Enqueue(action);

        InitializeVideoTexture();

        if (realCarDisplay != null)
        {
            Invoke("AutoConnect", 0.5f);
        }
    }

    private void AutoConnect()
    {
        InitializeAndConnect();
    }

    public void InitializeAndConnect()
    {
        if (statusText != null)
        {
            statusText.text = "Initializing...";
        }

        if (videoTexture == null)
        {
            InitializeVideoTexture();
        }
        else
        {
            if (realCarDisplay != null)
            {
                realCarDisplay.texture = videoTexture;
                realCarDisplay.uvRect = new Rect(0, 0, 1, 1);
            }
        }

        if (statusText != null)
        {
            statusText.text = "Connecting...";
        }

        ConnectToTcpServer();

        Invoke("StartVideoStreamWithDelay", 1f);
    }

    private void StartVideoStreamWithDelay()
    {
        if (isCarConnected)
        {
            StartCoroutine(StreamMJPEGVideo());
        }
        else
        {
            Invoke("StartVideoStreamWithDelay", 0.5f);
        }
    }

    /// <summary>
    /// 初始化视频纹理
    /// </summary>
    private void InitializeVideoTexture()
    {
        videoTexture = new Texture2D(320, 240, TextureFormat.RGB24, false);
        videoTexture.filterMode = FilterMode.Bilinear;
        videoTexture.wrapMode = TextureWrapMode.Clamp;

        if (realCarDisplay != null)
        {
            realCarDisplay.texture = videoTexture;
            realCarDisplay.uvRect = new Rect(0, 0, 1, 1);
        }
    }

    /// <summary>
    /// 获取视频纹理（供其他脚本使用）
    /// </summary>
    public Texture2D GetVideoTexture()
    {
        return videoTexture;
    }

    // 连接到TCP服务器
    private void ConnectToTcpServer()
    {
        try
        {
            receiveThread = new Thread(new ThreadStart(TcpConnectThread));
            receiveThread.IsBackground = true;
            receiveThread.Start();
        }
        catch (Exception e)
        {
            SafeDebugLog("Thread exception: " + e.Message);
        }
    }

    public void SafeDebugLog(string message)
    {
        mainThreadEnqueue?.Invoke(() => Debug.Log(message));
    }

    // TCP连接线程
    private void TcpConnectThread()
    {
        while (shouldRunThread)
        {
            try
            {
                // 如果未连接，尝试连接
                lock (tcpLock)
                {
                    if (!isTcpConnected)
                    {
                        // 清理旧连接
                        CleanupConnection();

                        tcpClient = new TcpClient();
                        tcpClient.ReceiveTimeout = 5000;
                        tcpClient.SendTimeout = 5000;
                        tcpClient.NoDelay = true;

                        SafeDebugLog($"正在连接 {esp32IP}:{port}...");

                        // 同步连接，简单可靠
                        tcpClient.Connect(esp32IP, port);

                        stream = tcpClient.GetStream();
                        isTcpConnected = true;
                        isCarConnected = true;

                        SafeDebugLog("✅ 成功连接到ESP32 TCP服务器!");
                        UpdateStatusText("Connected");

                        // 启动接收线程
                        receiveThread = new Thread(ReceiveData);
                        receiveThread.IsBackground = true;
                        receiveThread.Start();
                    }
                }

                Thread.Sleep(100);
            }
            catch (SocketException e)
            {
                isTcpConnected = false;
                isCarConnected = false;
                SafeDebugLog($"❌ 连接失败: {e.Message} (错误码: {e.SocketErrorCode})");
                UpdateStatusText("连接失败");
                Thread.Sleep(2000); // 失败后等待2秒再重试
            }
            catch (Exception e)
            {
                isTcpConnected = false;
                SafeDebugLog($"TCP错误: {e.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    // 接收数据线程
    private void ReceiveData()
    {
        byte[] buffer = new byte[1024];
        int bytesRead;

        while (isTcpConnected && shouldRunThread)
        {
            try
            {
                if (stream != null && stream.DataAvailable)
                {
                    bytesRead = stream.Read(buffer, 0, buffer.Length);

                    if (bytesRead > 0)
                    {
                        string receivedData = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                        SafeDebugLog($"📥 收到数据: {receivedData}");
                    }
                    else
                    {
                        // 对方关闭连接
                        SafeDebugLog("🔌 远程主机关闭了连接");
                        break;
                    }
                }
                else
                {
                    Thread.Sleep(20); // 降低CPU占用
                }
            }
            catch (IOException e)
            {
                SafeDebugLog($"接收异常: {e.Message}");
                break;
            }
            catch (Exception e)
            {
                SafeDebugLog($"接收错误: {e.Message}");
                break;
            }
        }

        // 线程退出时标记断开
        isTcpConnected = false;
        isCarConnected = false;
    }

    private void UpdateStatusText(string text)
    {
        if (statusText != null)
        {
            mainThreadEnqueue?.Invoke(() => statusText.text = text);
        }
    }

    /// <summary>
    /// MJPEG视频流接收协程
    /// </summary>
    IEnumerator StreamMJPEGVideo()
    {
        string streamUrl = $"http://{esp32IP}:{videoPort}/stream";
        isVideoStreaming = true;
        int reconnectDelay = 1;
        int consecutiveFailures = 0;

        SafeDebugLog($"📹 视频流配置 - IP: {esp32IP}, 端口: {videoPort}");
        SafeDebugLog($"📹 视频流URL: {streamUrl}");

        while (isVideoStreaming)
        {
            if (!isCarConnected)
            {
                yield return new WaitForSeconds(1);
                continue;
            }

            if (videoTexture == null)
            {
                SafeDebugLog("❌ 视频纹理未初始化");
                yield return new WaitForSeconds(1);
                continue;
            }

            if (realCarDisplay == null)
            {
                SafeDebugLog("❌ realCarDisplay未设置");
                yield return new WaitForSeconds(1);
                continue;
            }

            CreateVideoRequest(streamUrl);

            SafeDebugLog($"📡 正在连接视频流: {streamUrl}");

            yield return videoRequest.SendWebRequest();

            ProcessVideoRequestResult(streamUrl, ref consecutiveFailures, ref reconnectDelay);

            DisposeVideoRequest();

            yield return new WaitForSeconds(reconnectDelay);
        }
    }

    private void CreateVideoRequest(string streamUrl)
    {
        try
        {
            videoRequest = UnityWebRequest.Get(streamUrl);
            videoRequest.timeout = 10;
            videoRequest.disposeDownloadHandlerOnDispose = true;
            videoRequest.useHttpContinue = false;

            videoRequest.SetRequestHeader("Accept", "multipart/x-mixed-replace");
            videoRequest.SetRequestHeader("Cache-Control", "no-cache, no-store, must-revalidate");
            videoRequest.SetRequestHeader("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36");
            videoRequest.SetRequestHeader("Pragma", "no-cache");

            videoRequest.downloadHandler = new MJPEGDownloadHandler(videoTexture, this, mainThreadEnqueue);
        }
        catch (System.Exception e)
        {
            SafeDebugLog($"❌ 创建视频请求失败: {e.Message}");
        }
    }

    private void ProcessVideoRequestResult(string streamUrl, ref int consecutiveFailures, ref int reconnectDelay)
    {
        try
        {
            if (videoRequest == null)
                return;

            if (videoRequest.result != UnityWebRequest.Result.Success)
            {
                consecutiveFailures++;
                SafeDebugLog($"❌ 视频流错误 ({consecutiveFailures}): {videoRequest.error}");
                SafeDebugLog($"HTTP状态码: {(int)videoRequest.responseCode}");
                SafeDebugLog($"请求URL: {streamUrl}");

                if (videoRequest.error == "Cannot connect to destination host")
                {
                    SafeDebugLog("⚠️ 无法连接到目标主机，请检查：");
                    SafeDebugLog("   1. ESP32是否已连接到同一网络");
                    SafeDebugLog("   2. ESP32的IP地址是否正确");
                    SafeDebugLog("   3. ESP32的HTTP服务器是否已启动");
                    SafeDebugLog("   4. 防火墙是否阻止了端口80");
                }

                reconnectDelay = Mathf.Min((int)Mathf.Pow(2, Mathf.Min(consecutiveFailures, 4)), 8);
                SafeDebugLog($"⏳ 等待 {reconnectDelay} 秒后重新连接...");
            }
            else
            {
                SafeDebugLog("📹 视频流连接已断开");
                consecutiveFailures = 0;
                reconnectDelay = 1;
            }
        }
        catch (System.Exception e)
        {
            SafeDebugLog($"❌ 处理视频请求结果失败: {e.Message}");
            consecutiveFailures++;
        }
    }

    private void DisposeVideoRequest()
    {
        try
        {
            videoRequest?.Dispose();
            videoRequest = null;
        }
        catch (System.Exception e)
        {
            SafeDebugLog($"❌ 释放视频请求失败: {e.Message}");
        }
    }

    /// <summary>
    /// 更新视频帧统计信息
    /// </summary>
    private int videoFrameCount = 0;
    public void UpdateVideoFrameCount()
    {
        videoFrameCount++;
        if (videoFrameCount % 30 == 0) // 每30帧输出一次统计
        {
            SafeDebugLog($"📹 视频流正常，已接收{videoFrameCount}帧");
        }
    }

    /// <summary>
    /// 视频流错误报告
    /// </summary>
    public void ReportVideoError(string error)
    {
        SafeDebugLog($"📹 视频错误: {error}");
    }

    // 发送移动指令
    public void SendMoveCommand(string cmd)
    {
        lock (tcpLock)
        {
            if (!isTcpConnected || stream == null || !tcpClient.Connected)
            {
                SafeDebugLog("⚠️ TCP未连接，无法发送指令");
                return;
            }

            string val = "s";
            switch (cmd)
            {
                case "Forward": val = "f"; break;
                case "Backward": val = "b"; break;
                case "Left": val = "l"; break;
                case "Right": val = "r"; break;
                case "Stop": val = "s"; break;
            }

            if (val == _lastSentCmd) return;
            _lastSentCmd = val;

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(val + "\n");
                stream.Write(data, 0, data.Length);
                SafeDebugLog($"📤 发送指令: {val}");
            }
            catch (Exception e)
            {
                SafeDebugLog($"发送失败: {e.Message}");
                isTcpConnected = false;
            }
        }
    }

    // 清理连接资源
    private void CleanupConnection()
    {
        try
        {
            stream?.Close();
            tcpClient?.Close();
        }
        catch { }
        stream = null;
        tcpClient = null;
    }

    void OnDestroy()
    {
        shouldRunThread = false;
        isTcpConnected = false;
        isVideoStreaming = false;

        // 停止视频流请求
        if (videoRequest != null)
        {
            videoRequest.Abort();
        }

        lock (tcpLock)
        {
            CleanupConnection();
        }

        // 等待线程结束
        if (receiveThread != null && receiveThread.IsAlive)
        {
            receiveThread.Abort();
        }
    }
}

public class MJPEGDownloadHandler : DownloadHandlerScript
{
    private Texture2D texture;
    private ESP32CarController parent;
    private byte[] frameBuffer;
    private int bufferPos = 0;
    private bool inFrame = false;
    private const int MAX_FRAME_SIZE = 500 * 1024;

    private const float MAX_FRAME_RATE = 20f;
    private const float FRAME_INTERVAL = 1f / MAX_FRAME_RATE;
    private float lastFrameTime = 0f;
    private readonly object lockObj = new object();
    private System.Action<System.Action> mainThreadEnqueue;

    public MJPEGDownloadHandler(Texture2D tex, ESP32CarController p, System.Action<System.Action> enqueueAction) : base(new byte[1024 * 1024])
    {
        texture = tex;
        parent = p;
        frameBuffer = new byte[MAX_FRAME_SIZE];
        mainThreadEnqueue = enqueueAction;
    }

    private int totalBytesReceived = 0;
    private int framesReceived = 0;

    protected override bool ReceiveData(byte[] data, int dataLength)
    {
        if (data == null || dataLength <= 0)
        {
            parent.ReportVideoError("接收到空数据");
            return true;
        }

        totalBytesReceived += dataLength;

        if (totalBytesReceived < 1024 * 10)
        {
            parent.SafeDebugLog($"📥 已接收数据: {totalBytesReceived} bytes");
        }

        try
        {
            ParseMJPEGStream(data, dataLength);
        }
        catch (System.Exception e)
        {
            parent.ReportVideoError($"解析异常: {e.Message}");
        }
        return true;
    }

    private void ParseMJPEGStream(byte[] data, int length)
    {
        lock (lockObj)
        {
            for (int i = 0; i < length; i++)
            {
                if (!inFrame)
                {
                    if (i + 1 < length && data[i] == 0xFF && data[i + 1] == 0xD8)
                    {
                        inFrame = true;
                        bufferPos = 0;
                        if (bufferPos + 2 <= MAX_FRAME_SIZE)
                        {
                            frameBuffer[bufferPos++] = data[i];
                            frameBuffer[bufferPos++] = data[i + 1];
                        }
                        i++;
                    }
                }
                else
                {
                    if (bufferPos < MAX_FRAME_SIZE)
                    {
                        frameBuffer[bufferPos++] = data[i];
                    }
                    else
                    {
                        inFrame = false;
                        bufferPos = 0;
                        continue;
                    }

                    if (bufferPos >= 2 && frameBuffer[bufferPos - 2] == 0xFF && frameBuffer[bufferPos - 1] == 0xD9)
                    {
                        if (bufferPos > 100)
                        {
                            byte[] frameData = new byte[bufferPos];
                            System.Array.Copy(frameBuffer, 0, frameData, 0, bufferPos);
                            ProcessFrame(frameData);
                        }
                        inFrame = false;
                        bufferPos = 0;
                    }
                }
            }
        }
    }

    private bool SkipExifData(byte[] frameData, ref int offset)
    {
        if (offset + 4 > frameData.Length)
            return false;

        if (frameData[offset] == 0xFF && frameData[offset + 1] == 0xE1)
        {
            int exifLength = (frameData[offset + 2] << 8) | frameData[offset + 3];
            offset += exifLength;
            return true;
        }
        return false;
    }

    private void ProcessFrame(byte[] frameData)
    {
        float currentTime = UnityEngine.Time.realtimeSinceStartup;

        lock (lockObj)
        {
            if (currentTime - lastFrameTime < FRAME_INTERVAL)
            {
                return;
            }
            lastFrameTime = currentTime;
        }

        if (mainThreadEnqueue != null)
        {
            byte[] frameCopy = new byte[frameData.Length];
            System.Array.Copy(frameData, 0, frameCopy, 0, frameData.Length);

            mainThreadEnqueue(() =>
            {
                try
                {
                    if (frameCopy != null && frameCopy.Length > 0)
                    {
                        bool loadSuccess = texture.LoadImage(frameCopy);

                        if (loadSuccess)
                        {
                            texture.Apply(false);
                            parent.UpdateVideoFrameCount();
                        }
                    }
                }
                catch (System.Exception e)
                {
                    parent.ReportVideoError($"JPEG解码失败: {e.Message}");
                }
            });
        }
    }

    private byte[] RemoveExifFromJpeg(byte[] jpegData)
    {
        try
        {
            if (jpegData == null || jpegData.Length < 4)
                return null;

            if (jpegData[0] != 0xFF || jpegData[1] != 0xD8)
                return null;

            int pos = 2;
            System.IO.MemoryStream ms = new System.IO.MemoryStream();
            ms.Write(jpegData, 0, 2);

            while (pos < jpegData.Length - 1)
            {
                if (jpegData[pos] == 0xFF)
                {
                    byte marker = jpegData[pos + 1];

                    if (marker == 0xE1 || marker == 0xE0 || marker == 0xE2 || marker == 0xE3 || marker == 0xE4 ||
                        marker == 0xE5 || marker == 0xE6 || marker == 0xE7 || marker == 0xE8 || marker == 0xE9 ||
                        marker == 0xED)
                    {
                        int length = (jpegData[pos + 2] << 8) | jpegData[pos + 3];
                        pos += length;
                        continue;
                    }

                    if (pos + 2 < jpegData.Length)
                    {
                        int length = (jpegData[pos + 2] << 8) | jpegData[pos + 3];
                        ms.Write(jpegData, pos, Math.Min(length, jpegData.Length - pos));
                        pos += length;
                    }
                    else
                    {
                        break;
                    }
                }
                else
                {
                    pos++;
                }
            }

            return ms.ToArray();
        }
        catch
        {
            return null;
        }
    }

    protected override void CompleteContent()
    {
    }

    protected override byte[] GetData()
    {
        return null;
    }
}

// 主线程分发器（无需修改，保持原样）
public class UnityMainThreadDispatcher : MonoBehaviour
{
    private static UnityMainThreadDispatcher _instance;
    private readonly System.Collections.Concurrent.ConcurrentQueue<System.Action> _executionQueue =
        new System.Collections.Concurrent.ConcurrentQueue<System.Action>();

    public static UnityMainThreadDispatcher Instance()
    {
        if (!_instance)
        {
            GameObject go = new GameObject("UnityMainThreadDispatcher");
            _instance = go.AddComponent<UnityMainThreadDispatcher>();
            DontDestroyOnLoad(go);
        }
        return _instance;
    }

    void Update()
    {
        while (_executionQueue.TryDequeue(out var action))
        {
            action?.Invoke();
        }
    }

    public void Enqueue(System.Action action)
    {
        _executionQueue.Enqueue(action);
    }
}