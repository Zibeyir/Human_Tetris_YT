using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class HumanTetrisSequencer : MonoBehaviour
{
    [Header("Scene")]
    public Camera targetCamera;
    public Texture2D comingSoonImage;
    public AudioSource music;

    [Header("Shader")]
    public Shader cutoutShader;
    [Range(0.02f, 0.6f)] public float cutoutThreshold = 0.2f;

    [Header("Gate")]
    public float hitDistance = 1.6f;
    [Range(0.4f, 0.95f)] public float panelFraction = 0.72f;
    public float imageAspect = 16f / 9f;

    [Header("Yanıb-sönən obyekt (sizin Quad)")]
    [Tooltip("Səhnədəki öz Quad-ınızı buraya sürükləyin. Yanıb-sönəcək obyekt budur.")]
    public GameObject blinkObject;
    [Tooltip("Açsanız Quad qapının ölçüsünə bərabər olur.")]
    public bool blinkFitToPanel = true;
    [Tooltip("Qapıya nisbətən mövqe. Z mənfi olsun ki, silüetin önündə olsun.")]
    public Vector3 blinkLocalPosition = new Vector3(0f, 0f, -0.03f);
    public int blinkCount = 3;
    public float blinkInterval = 0.15f;

    [Header("Geri sayım (Canvas-dakı TextMeshPro mətni)")]
    [Tooltip("Canvas > UI > Text - TextMeshPro yaradıb buraya sürükləyin.")]
    public TextMeshProUGUI countdownText;
    public float countdownStartScale = 1.4f;

    [Header("Timing (saniyə)")]
    public float fadeInTime = 0.6f;
    public float emptyGateTime = 0.8f;
    public float dropTime = 0.9f;
    public float preCoverWait = 0.5f;      // silüet düşəndən sonra
    public float comingSoonHold = 0.6f;    // Coming Soon qapıda dayanma
    public float riseTime = 0.8f;          // Coming Soon yuxarı qalxma
    public float zoomTime = 1.4f;          // silüetin ekrana gəlmə müddəti
    [Range(0f, 1f)] public float fadeStart = 0.6f;  // zoom-un neçə faizindən silüet şəffaflaşır
    public float fadeOutTime = 0.5f;       // yalnız söz dövründə qaralma
    public float wordTime = 1.2f;
    public float bonusTime = 1.5f;

    [Header("Geri sayım rəqəmi")]
    public int baseCountdown = 3;
    public int extraPerLevel = 1;

    [Header("Silüetlər (siyahı sırası = oynanma sırası)")]
    public List<Texture2D> images = new List<Texture2D>();
    public List<WallEntry> walls = new List<WallEntry>();
    [Range(1, 5)] public int defaultDifficulty = 1;

    [Header("Söz tezliyi")]
    [Min(1)] public int wordEveryMin = 5;
    [Min(1)] public int wordEveryMax = 6;

    [Header("İngilis sözləri")]
    public List<string> words = new List<string>
    {
        "Nice!", "Great!", "Awesome!", "Well Done!", "Superb!", "Keep Going!",
        "Perfect!", "Amazing!", "Good Job!", "Fantastic!", "You Got This!",
        "Epic!", "Brilliant!", "Smooth Moves!", "Unstoppable!", "On Fire!",
        "Crushing It!", "Champion!", "Excellent!", "Respect!"
    };

    [Header("Bonus şəkil (qapıda, Coming Soon yerinə)")]
    public List<Texture2D> bonusImages = new List<Texture2D>();
    public int bonusEvery = 4;
    public bool bonusIsCutout = true;

    [Header("Səslər")]
    public AudioClip dropSfx;
    public AudioClip signalSfx;
    public AudioClip countdownSfx;
    public AudioClip whooshSfx;
    public AudioClip wordSfx;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    [Header("Control")]
    public bool autoStart = true;

    private WallRig rig;
    private HumanTetrisHUD hud;
    private AudioSource sfx;
    private Shader unlitShader;
    private Coroutine loopRoutine;
    private Queue<string> wordBag = new Queue<string>();
    private string lastWord = "";
    private int bonusIndex = 0;
    private bool screenIsBlack = true;

    // Render queue: silüet (3000) < Coming Soon (3001) < yanıb-sönən obyekt (3002)
    const int SilhouetteQueue = 3000;
    const int ComingSoonQueue = 3001;
    const int BlinkQueue = 3002;

    // ---------- LIFECYCLE ----------

    void Awake()
    {
        sfx = GetComponent<AudioSource>();
        if (targetCamera == null) targetCamera = Camera.main;

        if (cutoutShader == null) cutoutShader = Shader.Find("Custom/PoseCutout");
        unlitShader = Shader.Find("Unlit/Texture");

        if (cutoutShader == null || unlitShader == null)
        {
            Debug.LogError("Shader tapılmadı: Custom/PoseCutout və ya Unlit/Texture.");
            enabled = false;
            return;
        }

        rig = gameObject.AddComponent<WallRig>();
        rig.Init(targetCamera, hitDistance, panelFraction, imageAspect);

        SetupBlinkObject();

        hud = gameObject.AddComponent<HumanTetrisHUD>();
        hud.Build();

        if (countdownText != null) countdownText.gameObject.SetActive(false);
    }

    void Start()
    {
        if (autoStart) StartLoop();
    }

    void SetupBlinkObject()
    {
        if (blinkObject == null) return;

        Transform t = blinkObject.transform;
        t.SetParent(rig.Root, false);
        t.localPosition = blinkLocalPosition;
        t.localRotation = Quaternion.identity;
        if (blinkFitToPanel) t.localScale = new Vector3(rig.PanelW, rig.PanelH, 1f);

        foreach (var r in blinkObject.GetComponentsInChildren<Renderer>())
            r.material.renderQueue = BlinkQueue;

        blinkObject.SetActive(false);
    }

    [ContextMenu("Restart")]
    public void StartLoop()
    {
        if (loopRoutine != null) StopCoroutine(loopRoutine);
        hud.SetFade(1f);
        screenIsBlack = true;
        loopRoutine = StartCoroutine(MainLoop());
    }

    [ContextMenu("Build Walls From Images")]
    public void BuildWallsFromImages()
    {
        walls.Clear();
        foreach (var tex in images)
        {
            if (tex == null) continue;
            walls.Add(new WallEntry
            {
                image = tex,
                difficulty = defaultDifficulty,
                manualHoldSeconds = 0f,
                poseName = tex.name
            });
        }
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log($"{walls.Count} silüet yaradıldı.");
    }

    // ---------- MAIN LOOP ----------

    IEnumerator MainLoop()
    {
        if (music != null && music.clip != null && !music.isPlaying) music.Play();

        if (walls.Count == 0)
        {
            Debug.LogWarning("Walls boşdur. Əvvəl 'Build Walls From Images' edin.");
            yield break;
        }

        int cycle = 0;
        int untilWord = RollWordGap();

        while (true)
        {
            untilWord--;
            bool showWord = untilWord <= 0;

            yield return PlayCycle(cycle, showWord);

            if (showWord) untilWord = RollWordGap();
            cycle++;
        }
    }

    int RollWordGap()
    {
        int min = Mathf.Max(1, wordEveryMin);
        int max = Mathf.Max(min, wordEveryMax);
        return Random.Range(min, max + 1);
    }

    IEnumerator PlayCycle(int cycle, bool showWord)
    {
        WallEntry pose = walls[cycle % walls.Count];
        if (pose.image == null) yield break;

        // A) Boş qapı
        rig.SetDistance(hitDistance);
        rig.HideFront();
        rig.HideSilhouette();
        SetBlink(false);
        if (screenIsBlack) yield return Fade(1f, 0f, fadeInTime);
        yield return Wait(emptyGateTime);

        // Bonus (istəyə görə)
        if (bonusImages.Count > 0 && bonusEvery > 0 && cycle % bonusEvery == bonusEvery - 1)
            yield return PlayBonus();

        // B) Silüet arxada yuxarıdan düşür
        Material silMat = MakeSilhouetteMat(pose.image);
        rig.ShowSilhouette(silMat);
        rig.SetSilhouetteY(rig.DropStartY);
        yield return Slide(rig.SetSilhouetteY, rig.DropStartY, 0f, dropTime, dropSfx);
        yield return Wait(preCoverWait);

        // C) Coming Soon önə düşür, silüeti örtür, dayanır, yuxarı qalxır
        if (comingSoonImage != null)
        {
            Material csMat = new Material(unlitShader)
            {
                mainTexture = comingSoonImage,
                renderQueue = ComingSoonQueue
            };
            rig.SetFrontY(rig.DropStartY);
            rig.ShowFront(csMat);
            yield return Slide(rig.SetFrontY, rig.DropStartY, 0f, dropTime, dropSfx);
            yield return Wait(comingSoonHold);
            yield return Slide(rig.SetFrontY, 0f, rig.DropStartY, riseTime, null);
            rig.HideFront();
            Destroy(csMat);
        }

        // D) Sizin Quad yanıb-sönür (silüet yanmır)
        yield return Blink();

        // E) Geri sayım (Canvas mətni)
        yield return Countdown(CountdownFor(pose));

        // F) Silüet ekrana yaxınlaşır və sonda şəffaflaşır
        yield return Zoom(showWord);
        rig.HideSilhouette();
        Destroy(silMat);

        // G) Yalnız söz dövründə
        if (showWord) yield return ShowWord();
    }

    // ---------- ADDIMLAR ----------

    IEnumerator Blink()
    {
        for (int i = 0; i < blinkCount; i++)
        {
            SetBlink(true);
            PlaySfx(signalSfx);
            yield return Wait(blinkInterval);
            SetBlink(false);
            yield return Wait(blinkInterval);
        }
    }

    void SetBlink(bool on)
    {
        if (blinkObject != null) blinkObject.SetActive(on);
    }

    IEnumerator Countdown(int steps)
    {
        if (countdownText != null) countdownText.gameObject.SetActive(true);

        for (int n = steps; n >= 1; n--)
        {
            if (countdownText != null) countdownText.text = n.ToString();
            PlaySfx(countdownSfx);
            yield return Pulse(1f);
        }

        if (countdownText != null) countdownText.gameObject.SetActive(false);
    }

    IEnumerator Pulse(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            float s = Mathf.Lerp(countdownStartScale, 1f, k);
            if (countdownText != null) countdownText.transform.localScale = Vector3.one * s;
            yield return null;
        }
        if (countdownText != null) countdownText.transform.localScale = Vector3.one;
    }

    IEnumerator Slide(System.Action<float> setY, float from, float to, float dur, AudioClip sound)
    {
        PlaySfx(sound);
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float e = 1f - (1f - u) * (1f - u) * (1f - u);
            setY(Mathf.Lerp(from, to, e));
            yield return null;
        }
        setY(to);
    }

    IEnumerator Zoom(bool toBlack)
    {
        float near = targetCamera.nearClipPlane + 0.05f;
        PlaySfx(whooshSfx);

        float t = 0f;
        while (t < zoomTime)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / zoomTime);
            rig.SetDistance(Mathf.Lerp(hitDistance, near, u * u));
            rig.SetSilhouetteAlpha(1f - Mathf.InverseLerp(fadeStart, 1f, u));
            yield return null;
        }

        rig.HideSilhouette();

        if (toBlack)
            yield return Fade(0f, 1f, fadeOutTime);
    }

    IEnumerator Fade(float from, float to, float dur)
    {
        if (dur <= 0f)
        {
            hud.SetFade(to);
            screenIsBlack = to >= 1f;
            yield break;
        }

        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            hud.SetFade(Mathf.Lerp(from, to, Mathf.Clamp01(t / dur)));
            yield return null;
        }
        hud.SetFade(to);
        screenIsBlack = to >= 1f;
    }

    IEnumerator ShowWord()
    {
        string w = NextWord();
        if (string.IsNullOrEmpty(w))
        {
            yield return Wait(0.3f);
            yield break;
        }
        hud.ShowWord(w);
        PlaySfx(wordSfx);
        yield return Wait(wordTime);
        hud.HideWord();
    }

    IEnumerator PlayBonus()
    {
        Texture2D tex = bonusImages[bonusIndex % bonusImages.Count];
        bonusIndex++;

        Material m = MakeMat(tex, bonusIsCutout);
        rig.SetFrontY(rig.DropStartY);
        rig.ShowFront(m);
        yield return Slide(rig.SetFrontY, rig.DropStartY, 0f, dropTime, dropSfx);
        yield return Wait(bonusTime);
        rig.HideFront();
        Destroy(m);
    }

    // ---------- YARDIMÇILAR ----------

    Material MakeSilhouetteMat(Texture2D tex)
    {
        var m = new Material(cutoutShader)
        {
            mainTexture = tex,
            renderQueue = SilhouetteQueue
        };
        m.SetFloat("_Threshold", cutoutThreshold);
        m.SetFloat("_Alpha", 1f);
        return m;
    }

    Material MakeMat(Texture2D tex, bool cutout)
    {
        if (cutout)
        {
            var m = new Material(cutoutShader) { mainTexture = tex, renderQueue = SilhouetteQueue };
            m.SetFloat("_Threshold", cutoutThreshold);
            m.SetFloat("_Alpha", 1f);
            return m;
        }
        return new Material(unlitShader) { mainTexture = tex };
    }

    int CountdownFor(WallEntry e)
    {
        if (e.manualHoldSeconds > 0f)
            return Mathf.Clamp(Mathf.RoundToInt(e.manualHoldSeconds), 1, 15);
        return Mathf.Clamp(baseCountdown + (e.difficulty - 1) * extraPerLevel, 1, 15);
    }

    string NextWord()
    {
        if (words.Count == 0) return "";

        if (wordBag.Count == 0)
        {
            var list = new List<string>(words);
            Shuffle(list);
            if (list.Count > 1 && list[0] == lastWord)
                (list[0], list[1]) = (list[1], list[0]);
            foreach (var w in list) wordBag.Enqueue(w);
        }

        lastWord = wordBag.Dequeue();
        return lastWord;
    }

    void Shuffle(List<string> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    IEnumerator Wait(float seconds)
    {
        yield return new WaitForSeconds(seconds);
    }

    void PlaySfx(AudioClip clip)
    {
        if (clip != null && sfx != null) sfx.PlayOneShot(clip, sfxVolume);
    }
}