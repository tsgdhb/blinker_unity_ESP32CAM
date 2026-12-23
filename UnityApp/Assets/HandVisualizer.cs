using UnityEngine;
using System.Collections.Generic;
using Mediapipe.Tasks.Components.Containers;

public class HandVisualizer : MonoBehaviour
{
    public RectTransform webcamView;
    public GameObject dotPrefab;
    public GameObject linePrefab;
    public bool flipX = false;
    public bool flipY = false;
    [Range(0, 1)] public float smoothing = 0.15f;

    private List<RectTransform> _joints = new List<RectTransform>();
    private List<RectTransform> _lines = new List<RectTransform>();
    private List<Vector2> _smoothedPoints = new List<Vector2>();
    private readonly int[] _connections = { 0, 1, 1, 2, 2, 3, 3, 4, 0, 5, 5, 6, 6, 7, 7, 8, 5, 9, 9, 10, 10, 11, 11, 12, 9, 13, 13, 14, 14, 15, 15, 16, 13, 17, 17, 18, 18, 19, 19, 20, 0, 17 };

    public void UpdateSkeleton(IReadOnlyList<NormalizedLandmarks> landmarksList)
    {
        if (landmarksList == null || landmarksList.Count == 0) { ToggleSkeleton(false); return; }
        if (_joints.Count == 0) Init();
        ToggleSkeleton(true);

        var lm = landmarksList[0].landmarks;
        float w = webcamView.rect.width; float h = webcamView.rect.height;

        for (int i = 0; i < 21; i++)
        {
            float targetX = flipX ? (1 - lm[i].x) : lm[i].x;
            float targetY = flipY ? (1 - lm[i].y) : lm[i].y;
            Vector2 targetPos = new Vector2(targetX * w, targetY * h);
            _joints[i].anchoredPosition = Vector2.Lerp(_joints[i].anchoredPosition, targetPos, 1f - smoothing);
            _smoothedPoints[i] = _joints[i].anchoredPosition;
        }

        for (int i = 0; i < _lines.Count; i++)
        {
            Vector2 start = _joints[_connections[i * 2]].anchoredPosition;
            Vector2 end = _joints[_connections[i * 2 + 1]].anchoredPosition;
            Vector2 dir = end - start;
            _lines[i].anchoredPosition = start + dir * 0.5f;
            _lines[i].sizeDelta = new Vector2(dir.magnitude, 3f);
            _lines[i].rotation = Quaternion.FromToRotation(Vector2.right, dir);
        }
    }

    public List<Vector2> GetCurrentSmoothedPoints() => _smoothedPoints;

    private void Init()
    {
        for (int i = 0; i < 21; i++)
        {
            GameObject go = Instantiate(dotPrefab, webcamView);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(10, 10); rt.anchorMin = rt.anchorMax = Vector2.zero;
            _joints.Add(rt); _smoothedPoints.Add(Vector2.zero);
        }
        for (int i = 0; i < _connections.Length / 2; i++)
        {
            GameObject go = Instantiate(linePrefab, webcamView);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = Vector2.zero; _lines.Add(rt);
        }
    }

    private void ToggleSkeleton(bool show)
    {
        foreach (var j in _joints) j.gameObject.SetActive(show);
        foreach (var l in _lines) l.gameObject.SetActive(show);
    }
}