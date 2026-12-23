using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class ARDistanceManager : MonoBehaviour
{
    [Header("视频源设置")]
    public bool useESP32 = true;
    public string esp32IP = "10.132.201.217";
    public int tcpPort = 4210;
    public int videoPort = 80;

    [Header("UI引用")]
    public RawImage videoDisplay;
    public TextMeshProUGUI statusText;
    public TextMeshProUGUI measurementText;
    public TextMeshProUGUI calibrationText;
    public TextMeshProUGUI instructionText;
    public TextMeshProUGUI modeText;

    public Button calibrateButton;
    public Button clearButton;
    public Button modeButton;
    public Button connectButton;

    private ESP32CarController esp32Controller;
    private ARDistanceMeasure distanceMeasure;
    private CameraCaller cameraCaller;

    private bool isConnected = false;
    private bool useRectangleMode = false;

    void Awake()
    {
        InitializeComponents();
        SetupButtonListeners();
    }

    void Start()
    {
        if (useESP32)
        {
            ConnectToESP32();
        }
        else
        {
            StartCamera();
        }
    }

    void InitializeComponents()
    {
        esp32Controller = gameObject.AddComponent<ESP32CarController>();
        esp32Controller.esp32IP = esp32IP;
        esp32Controller.port = tcpPort;
        esp32Controller.videoPort = videoPort;
        esp32Controller.realCarDisplay = videoDisplay;
        esp32Controller.statusText = statusText;

        distanceMeasure = gameObject.AddComponent<ARDistanceMeasure>();
        distanceMeasure.videoDisplay = videoDisplay;
        distanceMeasure.measurementText = measurementText;
        distanceMeasure.calibrationText = calibrationText;
        distanceMeasure.instructionText = instructionText;
        distanceMeasure.esp32Controller = esp32Controller;

        cameraCaller = gameObject.AddComponent<CameraCaller>();
        cameraCaller.display = videoDisplay;
        distanceMeasure.cameraCaller = cameraCaller;
    }

    void SetupButtonListeners()
    {
        calibrateButton?.onClick.AddListener(StartCalibration);
        clearButton?.onClick.AddListener(ClearMeasurement);
        modeButton?.onClick.AddListener(ToggleMode);
        connectButton?.onClick.AddListener(ToggleConnection);
    }

    void ConnectToESP32()
    {
        UpdateStatus("正在连接ESP32...");

        esp32Controller.InitializeAndConnect();

        StartCoroutine(CheckConnectionStatus());
    }

    IEnumerator CheckConnectionStatus()
    {
        yield return new WaitForSeconds(3f);

        if (esp32Controller.isCarConnected)
        {
            isConnected = true;
            UpdateStatus("已连接到ESP32");
            distanceMeasure.enabled = true;
        }
        else
        {
            UpdateStatus("连接失败，切换到本地摄像头");
            useESP32 = false;
            StartCamera();
        }
    }

    void StartCamera()
    {
        cameraCaller.enabled = true;
        UpdateStatus("使用本地摄像头");
        distanceMeasure.enabled = true;
    }

    void StartCalibration()
    {
        distanceMeasure.StartCalibration();
    }

    void ClearMeasurement()
    {
        distanceMeasure.ClearAll();
    }

    void ToggleMode()
    {
        useRectangleMode = !useRectangleMode;
        distanceMeasure.ToggleMeasureMode();
        UpdateModeText();
    }

    void ToggleConnection()
    {
        if (isConnected)
        {
            Disconnect();
        }
        else
        {
            ConnectToESP32();
        }
    }

    void Disconnect()
    {
        esp32Controller.enabled = false;
        isConnected = false;
        UpdateStatus("已断开连接");
        connectButton?.GetComponentInChildren<TextMeshProUGUI>()?.SetText("连接");
    }

    void UpdateStatus(string text)
    {
        if (statusText != null)
        {
            statusText.text = text;
        }
    }

    void UpdateModeText()
    {
        if (modeText != null)
        {
            modeText.text = useRectangleMode ? "矩形模式" : "线段模式";
        }
    }

    void OnDestroy()
    {
        esp32Controller?.SendMoveCommand("Stop");
    }
}