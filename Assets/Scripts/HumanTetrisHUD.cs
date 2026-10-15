using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HumanTetrisHUD : MonoBehaviour
{
    private Image fade;
    private TextMeshProUGUI word;
    private float wordScale = 1f;

    public void Build()
    {
        var canvasGo = new GameObject("HumanTetrisCanvas", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Qaralma (aşağıda)
        fade = CreateFullscreenImage(canvasGo.transform, "Fade");
        fade.color = new Color(0, 0, 0, 0);

        // Söz (qaralmanın üstündə)
        word = CreateText(canvasGo.transform, "Word",
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800, 400), 200);
        word.gameObject.SetActive(false);
    }

    void Update()
    {
        wordScale = Mathf.Lerp(wordScale, 1f, Time.unscaledDeltaTime * 8f);
        if (word != null) word.transform.localScale = Vector3.one * wordScale;
    }

    public void SetFade(float alpha) => fade.color = new Color(0, 0, 0, alpha);

    public void ShowWord(string s)
    {
        word.gameObject.SetActive(true);
        word.text = s;
        wordScale = 1.3f;
    }

    public void HideWord() => word.gameObject.SetActive(false);

    // ---------- Yardımçılar ----------

    Image CreateFullscreenImage(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    TextMeshProUGUI CreateText(Transform parent, string name, Vector2 anchor,
                               Vector2 pos, Vector2 size, float fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var t = go.AddComponent<TextMeshProUGUI>();
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = fontSize;
        t.fontStyle = FontStyles.Bold;
        t.color = Color.white;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        return t;
    }
}