using UnityEngine;
using System.Collections.Generic;

public class GestureController : MonoBehaviour
{
    public SimpleCarController car;
    [Header("同步控制真实小车")]
    public ESP32CarController realCar;

    [Header("判定参数")]
    public float threshold = 35f;
    public int stabilityFrames = 6;
    public float thumbOpenThreshold = 55f; // 大拇指张开的阈值

    private string _currentAction = "Stop";
    private string _lastSentAction = "Stop";
    private int _frameCounter = 0;

    void OnGUI()
    {
        GUIStyle s = new GUIStyle(); s.fontSize = 50; s.normal.textColor = Color.green;
        // 增加连接状态显示，方便调试
        string conn = (realCar != null && realCar.isCarConnected) ? "CONNECTED" : "OFFLINE";
        GUI.Label(new UnityEngine.Rect(Screen.width / 2 + 50, 50, 600, 100), $"CAR: {_lastSentAction} ({conn})", s);
    }

    public void ProcessFromVisualizer(List<Vector2> points)
    {
        // 【修改1：修复 ArgumentOutOfRangeException 报错】
        // 在访问 points[8] 等索引前，必须确保列表里有足够的点
        if (points == null || points.Count < 21)
        {
            HandleHandLost(); // 如果点不够，视为手部丢失
            return;
        }

        string detected = "Stop";

        // 1. 判断手掌是否全开 (后退判定)
        bool isOpen = points[8].y > points[6].y + 20 && points[12].y > points[10].y + 20 && points[16].y > points[14].y + 20;

        // 2. 关键：判断大拇指是否真的“立起来了” (防止握拳误判)
        float thumbExtension = Vector2.Distance(points[4], points[5]);

        if (isOpen)
        {
            detected = "Backward";
        }
        else if (thumbExtension < thumbOpenThreshold)
        {
            detected = "Stop";
        }
        else
        {
            float dx = points[4].x - points[2].x;
            float dy = points[4].y - points[2].y;
            float absX = Mathf.Abs(dx); float absY = Mathf.Abs(dy);

            if (absX > threshold || absY > threshold)
            {
                if (absX > absY)
                {
                    detected = dx > 0 ? "Left" : "Right";
                }
                else
                {
                    detected = dy > 0 ? "Forward" : "Stop";
                }
            }
        }

        // 防抖计数
        if (detected == _currentAction) _frameCounter++;
        else { _currentAction = detected; _frameCounter = 0; }

        if (_frameCounter >= stabilityFrames && _lastSentAction != _currentAction)
        {
            _lastSentAction = _currentAction;

            // 【修改2：核心逻辑锁 - 只有真车连接，虚拟车才准动】
            if (realCar != null && realCar.isCarConnected)
            {
                if (car != null) car.ExecuteCommand(_lastSentAction);
                realCar.SendMoveCommand(_lastSentAction);
            }
            else
            {
                // 真车没连上时，强行让虚拟车停住，不执行任何 Forward/Left 等指令
                if (car != null) car.ExecuteCommand("Stop");
                Debug.Log("Waiting for Real Car to connect...");
            }
        }
    }

    public void HandleHandLost()
    {
        // 【修改3：修复手丢失后虚拟车还会动的问题】
        // 当手离开画面或识别中断，立即重置所有状态并强制停止车辆
        _currentAction = "Stop";
        _lastSentAction = "Stop";
        _frameCounter = 0;

        if (car != null) car.ExecuteCommand("Stop");
        if (realCar != null) realCar.SendMoveCommand("Stop");
    }
}