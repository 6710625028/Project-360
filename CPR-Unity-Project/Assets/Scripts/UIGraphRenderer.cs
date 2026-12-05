using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(CanvasRenderer))]
public class UIGraphRenderer : MaskableGraphic
{
    [Header("Waveform Settings")]
    public float lineThickness = 3.5f;
    public Color lineColor = Color.green;

    [Header("Target Guide Settings (Adult CPR: 5-6 cm out of 7 cm)")]
    public bool showTargetZone = true;
    public Color targetZoneColor = new Color(0f, 1f, 0f, 0.15f); // แถบเขียวโปร่งแสง
    public Color targetLineColor = new Color(0.2f, 0.8f, 0.2f, 0.6f); // เส้นขอบเขียว
    public Color dangerLineColor = new Color(1f, 0.2f, 0.2f, 0.7f); // เส้นแดง 6.0 cm
    public Color baselineColor = new Color(1f, 1f, 1f, 0.3f);       // เส้นพื้น 0 cm

    [Header("Axes & Grid Settings")]
    public bool showAxes = true;
    public bool showGridLines = true;
    public float axisThickness = 2f;
    public Color axisColor = new Color(0.83f, 0.83f, 0.83f, 0.85f);
    public Color gridLineColor = new Color(1f, 1f, 1f, 0.08f);
    public float sampleStepSeconds = 0.03f;

    [Header("Elapsed Time Axis References (Optional)")]
    public CPRLogicManager cprManager;
    public TextMeshProUGUI[] xAxisLabels;

    private readonly List<float> dataPoints = new List<float>();
    private readonly List<float> timePoints = new List<float>();
    private float windowDuration = 4.5f; // ช่วงเวลากว้างของกราฟบนหน้าจอ (วินาที)

    // เกณฑ์มาตรฐาน 5.0 - 6.0 ซม. เทียบกับสเกลเต็ม 7.0 ซม.
    private const float TARGET_MIN_NORM = 5.0f / 7.0f; // ~0.714
    private const float TARGET_MAX_NORM = 6.0f / 7.0f; // ~0.857
    private static readonly float[] YTickRatios = { 0f, 3f / 7f, TARGET_MIN_NORM, TARGET_MAX_NORM, 1f };

    private float lastStartTimeLabel = -1f;
    private float lastEndTimeLabel = -1f;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (cprManager != null)
        {
            cprManager.OnStatsReset -= ClearGraph;
            cprManager.OnStatsReset += ClearGraph;
        }
        RefreshTimeAxisLabels(force: true);
    }

    protected override void OnDisable()
    {
        if (cprManager != null)
            cprManager.OnStatsReset -= ClearGraph;
        base.OnDisable();
    }

    void Update()
    {
        if (Application.isPlaying && xAxisLabels != null && xAxisLabels.Length > 0 && cprManager != null)
        {
            RefreshTimeAxisLabels();
        }
    }

    public void SetMaxPoints(int count)
    {
        int clamped = Mathf.Max(2, count);
        windowDuration = Mathf.Max(0.5f, (clamped - 1) * sampleStepSeconds);
    }

    public void AddPoint(float normalizedValue)
    {
        float sampleTime = ResolveCurrentElapsedTime();
        AddPoint(normalizedValue, sampleTime);
    }

    public void AddPoint(float normalizedValue, float elapsedSeconds)
    {
        float clampedTime = Mathf.Max(0f, elapsedSeconds);
        if (timePoints.Count > 0 && clampedTime < timePoints[timePoints.Count - 1] - 0.1f)
        {
            dataPoints.Clear();
            timePoints.Clear();
        }

        dataPoints.Add(Mathf.Clamp01(normalizedValue));
        timePoints.Add(clampedTime);

        float pruneCutoff = clampedTime - windowDuration - 0.25f;
        while (timePoints.Count > 2 && timePoints[1] < pruneCutoff)
        {
            dataPoints.RemoveAt(0);
            timePoints.RemoveAt(0);
        }

        SetVerticesDirty();
        RefreshTimeAxisLabels();
    }

    public void ClearGraph()
    {
        dataPoints.Clear();
        timePoints.Clear();
        SetVerticesDirty();
        RefreshTimeAxisLabels(force: true);
    }

    private float ResolveCurrentElapsedTime()
    {
        if (cprManager != null)
            return cprManager.ActiveGraphElapsedTime;

        if (timePoints.Count == 0)
            return 0f;

        return timePoints[timePoints.Count - 1] + sampleStepSeconds;
    }

    private void GetAxisTimeWindow(out float startT, out float endT)
    {
        float span = Mathf.Max(0.5f, windowDuration);
        if (timePoints.Count == 0)
        {
            startT = 0f;
            endT = span;
            return;
        }

        float latestT = timePoints[timePoints.Count - 1];
        if (latestT <= span)
        {
            startT = 0f;
            endT = span;
        }
        else
        {
            endT = latestT;
            startT = latestT - span;
        }
    }

    private void RefreshTimeAxisLabels(bool force = false)
    {
        if (xAxisLabels == null || xAxisLabels.Length == 0) return;

        GetAxisTimeWindow(out float startT, out float endT);

        if (!force
            && Mathf.Abs(startT - lastStartTimeLabel) < 0.002f
            && Mathf.Abs(endT - lastEndTimeLabel) < 0.002f)
        {
            return;
        }

        lastStartTimeLabel = startT;
        lastEndTimeLabel = endT;

        float span = Mathf.Max(0.1f, endT - startT);
        int firstSec = Mathf.CeilToInt(startT);
        int lastSec = Mathf.FloorToInt(endT);

        Rect rect = rectTransform.rect;
        int labelIdx = 0;

        // วางป้ายเวลาที่เป็นจำนวนเต็มวินาที (เช่น 39s, 40s, 41s) ให้เลื่อนจากขวาไปซ้ายตรงตำแหน่งเดียวกับกราฟ
        for (int sec = firstSec; sec <= lastSec && labelIdx < xAxisLabels.Length; sec++)
        {
            TextMeshProUGUI label = xAxisLabels[labelIdx];
            if (label == null) continue;

            float ratio = (sec - startT) / span;
            if (ratio < 0f || ratio > 1f) continue;

            float localX = rect.xMin + (ratio * rect.width);
            Vector3 worldPos = rectTransform.TransformPoint(new Vector3(localX, rect.yMin, 0f));
            RectTransform parentRt = label.rectTransform.parent as RectTransform;
            if (parentRt != null)
            {
                Vector3 parentLocalPos = parentRt.InverseTransformPoint(worldPos);
                label.rectTransform.anchoredPosition = new Vector2(parentLocalPos.x, label.rectTransform.anchoredPosition.y);
            }

            // จางนุ่มนวลที่ขอบซ้าย-ขวาเวลาตัวเลขกำลังเลื่อนเข้าหรือออก (ยกเว้น 0s ตอนเริ่มรอบใหม่)
            float edgeAlpha = (sec == 0 && startT <= 0.001f)
                ? 1f
                : Mathf.Clamp01(Mathf.Min(ratio / 0.05f, (1f - ratio) / 0.05f));
            Color c = label.color;
            c.a = edgeAlpha;
            label.color = c;

            string text = FormatAxisTime(sec);
            if (!string.Equals(label.text, text, System.StringComparison.Ordinal))
                label.text = text;

            if (!label.gameObject.activeSelf)
                label.gameObject.SetActive(true);

            labelIdx++;
        }

        for (int i = labelIdx; i < xAxisLabels.Length; i++)
        {
            if (xAxisLabels[i] != null && xAxisLabels[i].gameObject.activeSelf)
                xAxisLabels[i].gameObject.SetActive(false);
        }
    }

    public static string FormatAxisTime(int wholeSeconds)
    {
        int clamped = Mathf.Max(0, wholeSeconds);
        if (clamped < 60)
            return $"{clamped}s";

        return $"{clamped / 60}:{clamped % 60:00}";
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;

        GetAxisTimeWindow(out float startT, out float endT);
        float span = Mathf.Max(0.1f, endT - startT);
        int firstSec = Mathf.CeilToInt(startT);
        int lastSec = Mathf.FloorToInt(endT);

        // 1. เส้น Grid แนวนอนและแนวตั้งที่เลื่อนตามเวลาจริง
        if (showGridLines)
        {
            for (int i = 1; i < YTickRatios.Length; i++)
            {
                float ratio = YTickRatios[i];
                if (showTargetZone && (Mathf.Approximately(ratio, TARGET_MIN_NORM) || Mathf.Approximately(ratio, TARGET_MAX_NORM)))
                    continue;
                float y = rect.yMin + (ratio * rect.height);
                DrawLineSegment(vh, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), gridLineColor, 1f);
            }

            for (int sec = firstSec; sec <= lastSec; sec++)
            {
                float ratio = (sec - startT) / span;
                if (ratio <= 0.005f || ratio >= 0.995f) continue;
                float x = rect.xMin + (ratio * rect.width);
                DrawLineSegment(vh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), gridLineColor, 1f);
            }
        }

        // 2. วาดพื้นที่ Target Zone (5.0 - 6.0 ซม.)
        if (showTargetZone)
        {
            float yMinTarget = rect.yMin + (TARGET_MIN_NORM * rect.height);
            float yMaxTarget = rect.yMin + (TARGET_MAX_NORM * rect.height);

            DrawFilledBox(vh, rect.xMin, rect.xMax, yMinTarget, yMaxTarget, targetZoneColor);
            DrawLineSegment(vh, new Vector2(rect.xMin, yMinTarget), new Vector2(rect.xMax, yMinTarget), targetLineColor, 1.5f);
            DrawLineSegment(vh, new Vector2(rect.xMin, yMaxTarget), new Vector2(rect.xMax, yMaxTarget), dangerLineColor, 2f);
        }

        // 3. เส้นแกน Y (ด้านซ้ายสุด) และแกน X (ด้านล่างสุด) พร้อมขีดสเกลเลื่อนตามเวลา
        if (showAxes)
        {
            const float tickLength = 5f;
            DrawLineSegment(vh, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin, rect.yMax), axisColor, axisThickness);
            DrawLineSegment(vh, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin), axisColor, axisThickness);

            foreach (float ratio in YTickRatios)
            {
                float y = rect.yMin + (ratio * rect.height);
                DrawLineSegment(vh, new Vector2(rect.xMin - tickLength, y), new Vector2(rect.xMin, y), axisColor, 1.5f);
            }

            for (int sec = firstSec; sec <= lastSec; sec++)
            {
                float ratio = (sec - startT) / span;
                if (ratio < 0f || ratio > 1f) continue;
                float x = rect.xMin + (ratio * rect.width);
                DrawLineSegment(vh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMin - tickLength), axisColor, 1.5f);
            }
        }
        else
        {
            DrawLineSegment(vh, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin), baselineColor, 2f);
        }

        // 4. วาดเส้นคลื่น CPR Waveform ผูกกับเวลาจริงตรงกับแกน X (ตัดขอบซ้ายให้เรียบร้อย)
        if (dataPoints.Count < 2) return;

        for (int i = 0; i < dataPoints.Count - 1; i++)
        {
            float t1 = timePoints[i];
            float t2 = timePoints[i + 1];
            float d1 = dataPoints[i];
            float d2 = dataPoints[i + 1];

            if (t2 < startT || t1 > endT) continue;

            if (t1 < startT)
            {
                float frac = (startT - t1) / Mathf.Max(0.0001f, t2 - t1);
                d1 = Mathf.Lerp(d1, d2, frac);
                t1 = startT;
            }

            if (t2 > endT)
            {
                float frac = (endT - t1) / Mathf.Max(0.0001f, t2 - t1);
                d2 = Mathf.Lerp(d1, d2, frac);
                t2 = endT;
            }

            float rx1 = Mathf.Clamp01((t1 - startT) / span);
            float rx2 = Mathf.Clamp01((t2 - startT) / span);

            Vector2 p1 = new Vector2(rect.xMin + (rx1 * rect.width), rect.yMin + (d1 * rect.height));
            Vector2 p2 = new Vector2(rect.xMin + (rx2 * rect.width), rect.yMin + (d2 * rect.height));

            DrawLineSegment(vh, p1, p2, lineColor, lineThickness);
        }
    }

    private void DrawFilledBox(VertexHelper vh, float xMin, float xMax, float yMin, float yMax, Color color)
    {
        int index = vh.currentVertCount;

        UIVertex v1 = UIVertex.simpleVert; v1.color = color; v1.position = new Vector3(xMin, yMin, 0);
        UIVertex v2 = v1; v2.position = new Vector3(xMin, yMax, 0);
        UIVertex v3 = v1; v3.position = new Vector3(xMax, yMax, 0);
        UIVertex v4 = v1; v4.position = new Vector3(xMax, yMin, 0);

        vh.AddVert(v1);
        vh.AddVert(v2);
        vh.AddVert(v3);
        vh.AddVert(v4);

        vh.AddTriangle(index, index + 1, index + 2);
        vh.AddTriangle(index + 2, index + 3, index);
    }

    private void DrawLineSegment(VertexHelper vh, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 dir = (to - from).normalized;
        Vector2 normal = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);

        int index = vh.currentVertCount;

        UIVertex v1 = UIVertex.simpleVert; v1.color = color; v1.position = from - normal;
        UIVertex v2 = UIVertex.simpleVert; v2.color = color; v2.position = from + normal;
        UIVertex v3 = UIVertex.simpleVert; v3.color = color; v3.position = to + normal;
        UIVertex v4 = UIVertex.simpleVert; v4.color = color; v4.position = to - normal;

        vh.AddVert(v1);
        vh.AddVert(v2);
        vh.AddVert(v3);
        vh.AddVert(v4);

        vh.AddTriangle(index, index + 1, index + 2);
        vh.AddTriangle(index + 2, index + 3, index);
    }
}
