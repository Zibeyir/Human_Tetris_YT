using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[System.Serializable]
public class WordEntry
{
    public string text = "Nice!";
    [Tooltip("Bu söz çıxanda çalınacaq səs. Boş qalsa, Default Word Sound çalınır.")]
    public AudioClip sound;
}

[RequireComponent(typeof(AudioSource))]
public class HumanTetrisSequencer : MonoBehaviour
{
    [Header("Scene")]
    public Camera targetCamera;
    public Transform  target;

    public Texture2D comingSoonImage;
    public AudioSource music;

    [Header("Shader")]
    public Shader cutoutShader;
    [Range(0.02f, 0.6f)] public float cutoutThreshold = 0.2f;
    [Range(0f, 1f)] public float silhouetteOpacity = 0.6f;

    [Header("Gate")]
    public float hitDistance = 1.6f;
    [Range(0.4f, 0.95f)] public float panelFraction = 0.72f;
    public float imageAspect = 16f / 9f;

    [Header("Uzaq spawn və yaxınlaşma")]
    [Tooltip("Silüet və Coming Soon bu məsafədə yaranır (metr). Böyük = daha uzaq, daha kiçik görünür.")]
    public float spawnDistance = 40f;
    [Tooltip("Yaxınlaşma əyrisi. Ease-in-out: yavaş başlayır, yavaş bitir.")]
    public AnimationCurve approachCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Mission Number (Canvas TMP mətni)")]
    public TextMeshProUGUI missionNumText;
    [Header("Geri sayım (Canvas TMP mətni)")]
    public TextMeshProUGUI countdownText;
    [Tooltip("Hər rəqəm ekranda bu qədər böyüyüb şəffaflaşır.")]
    public float countdownGrowth = 1.3f;
    [Tooltip("Hər rəqəmin ekranda qalma və şəffaflaşma müddəti (saniyə).")]
    public float countdownDuration = 1f;

    [Header("Timing (saniyə)")]
    public float fadeInTime = 0.6f;
    public float emptyGateTime = 0.8f;
    public float dropTime = 0.9f;
    public float preCoverWait = 0.8f;
    public float comingSoonHold = 0.6f;
    public float riseTime = 0.8f;
    public float zoomTime = 2.8f;
    [Range(0f, 1f)] public float fadeStart = 0.75f;
    public float fadeOutTime = 1.2f;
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
    [Tooltip("Söz neçə dövrdən bir çıxsın. Min 4, Max 5 = hər dəfə 4 və ya 5 dövrdən bir təsadüfi.")]
    [Min(1)] public int wordEveryMin = 4;
    [Min(1)] public int wordEveryMax = 5;

    [Header("İngilis sözləri (hər sözün öz səsi)")]
    public List<WordEntry> wordEntries = new List<WordEntry>
    {
        new WordEntry { text = "Nice!" },
        new WordEntry { text = "Great!" },
        new WordEntry { text = "Awesome!" },
        new WordEntry { text = "Well Done!" },
        new WordEntry { text = "Superb!" },
        new WordEntry { text = "Keep Going!" },
        new WordEntry { text = "Perfect!" },
        new WordEntry { text = "Amazing!" },
        new WordEntry { text = "Good Job!" },
        new WordEntry { text = "Fantastic!" },
        new WordEntry { text = "You Got This!" },
        new WordEntry { text = "Epic!" },
        new WordEntry { text = "Brilliant!" },
        new WordEntry { text = "Unstoppable!" },
        new WordEntry { text = "On Fire!" },
        new WordEntry { text = "Champion!" },
    };
    [Tooltip("Sözün öz səsi boş qalanda çalınan ehtiyat səs.")]
    public AudioClip defaultWordSound;

    [Header("Bonus şəkil (qapıda)")]
    public List<Texture2D> bonusImages = new List<Texture2D>();
    public int bonusEvery = 4;
    public bool bonusIsCutout = true;

    [Header("Səslər")]
    public AudioClip dropSfx;
    public AudioClip countdownSfx;
    public AudioClip whooshSfx;
    [Tooltip("Silüet ekrana çatanda çalınan səs.")]
    public AudioClip arrivalSfx;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    [Header("Debug (yazıya bax)")]
    [Tooltip("Aşağıda dövr və silüet nömrəsini göstərir. Videonu çəkməzdən əvvəl söndürün.")]
    public bool showAttemptLabel = true;

    [Header("Control")]
    public bool autoStart = true;

    private WallRig rig;
    private HumanTetrisHUD hud;
    private AudioSource sfx;
    private Shader unlitShader;
    private Coroutine loopRoutine;
    private Queue<int> wordBag = new Queue<int>();
    private int lastWordIndex = -1;
    private int bonusIndex = 0;
    private bool screenIsBlack = true;
    private Vector3 countdownBaseScale = Vector3.one;

    // Render queue: silüet (3000) < Coming Soon (3001)
    const int SilhouetteQueue = 3000;
    const int ComingSoonQueue = 3001;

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
        rig.Init(targetCamera, target, hitDistance, panelFraction, imageAspect);

        hud = gameObject.AddComponent<HumanTetrisHUD>();
        hud.Build(showAttemptLabel, missionNumText);

        if (countdownText != null)
        {
            countdownBaseScale = countdownText.transform.localScale;
            countdownText.gameObject.SetActive(false);
        }
    }

    void Start()
    {
        if (autoStart) StartLoop();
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

            yield return PlayCycle(cycle, showWord, untilWord);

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

    IEnumerator PlayCycle(int cycle, bool showWord, int cyclesToWord)
    {
        int idx = cycle % walls.Count;
        WallEntry pose = walls[idx];

        string wordInfo = showWord ? "Mission" : $" {cyclesToWord} dövrdən sonra";
        hud.SetAttempt($"MISSION {idx + 1}/{walls.Count}");

        if (pose.image == null) yield break;

        float startY = DropStartAt(spawnDistance);

        // A) Boş qapı, uzaqda
        rig.SetDistance(spawnDistance);
        rig.HideFront();
        rig.HideSilhouette();
        if (screenIsBlack) yield return Fade(1f, 0f, fadeInTime);
        yield return Wait(emptyGateTime);

        // Bonus (istəyə görə)
        if (bonusImages.Count > 0 && bonusEvery > 0 && cycle % bonusEvery == bonusEvery - 1)
            yield return PlayBonus();

        // B) Coming Soon yuxarıdan düşür və qapıda dayanır
        Material csMat = null;
        if (comingSoonImage != null)
        {
            csMat = new Material(unlitShader)
            {
                mainTexture = comingSoonImage,
                renderQueue = ComingSoonQueue
            };
            rig.SetFrontY(startY);
            rig.ShowFront(csMat);
            yield return Slide(rig.SetFrontY, startY, 0f, dropTime, dropSfx);
            yield return Wait(comingSoonHold);
        }

        // C) Silüet Coming Soon-un arxasında yaranır (yuxarıdan düşmür)
        Material silMat = MakeSilhouetteMat(pose.image);
        rig.SetSilhouetteY(0f);
        rig.ShowSilhouette(silMat);
        yield return Wait(preCoverWait);

        // D) Coming Soon yuxarı qalxır, silüet görünür
        if (csMat != null)
        {
            yield return Slide(rig.SetFrontY, 0f, startY, riseTime, dropSfx);
            rig.HideFront();
            Destroy(csMat);
        }

        // E) Geri sayım
        yield return Countdown(CountdownFor(pose));

        // F) Silüet uzaqdan yaxınlaşır, çatanda səs çalınır, sonda şəffaflaşır
        yield return Zoom(showWord);
        Destroy(silMat);

        // G) Yalnız söz dövründə
        if (showWord) yield return ShowWord();
    }

    // ---------- ADDIMLAR ----------

    IEnumerator Countdown(int steps)
    {
        if (countdownText == null) yield break;

        Transform tr = countdownText.transform;
        Color baseColor = countdownText.color;
        countdownText.gameObject.SetActive(true);

        for (int n = steps; n >= 1; n--)
        {
            countdownText.text = n.ToString();
            PlaySfx(countdownSfx);

            float t = 0f;
            while (t < countdownDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / countdownDuration);

                tr.localScale = countdownBaseScale * Mathf.Lerp(1f, countdownGrowth, k);

                Color c = baseColor;
                c.a = baseColor.a * (1f - k);
                countdownText.color = c;

                yield return null;
            }
        }

        countdownText.gameObject.SetActive(false);
        tr.localScale = countdownBaseScale;
        countdownText.color = baseColor;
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
        float near = 0.2f ;
        Debug.Log($"Zoom: near={near}, spawnDistance={spawnDistance}, hitDistance={hitDistance}");
        float invFar = 1f / spawnDistance;
        float invNear = 1f / near;
        PlaySfx(whooshSfx);

        bool arrived = false;
        float t = 0f;

        while (t < zoomTime)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t/ zoomTime);

            float k = approachCurve.Evaluate(u);
            float inv = Mathf.Lerp(invFar, invNear, k);
            float dist = 1f / inv;
            rig.SetDistance(dist);

            // Silüet ekranı doldurmağa başlayanda səs
            if (!arrived && dist <= hitDistance)
            {
                arrived = true;
                PlaySfx(arrivalSfx);
            }

            float fadeT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeStart, 1f, u));
            rig.SetSilhouetteAlpha(1f - fadeT);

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
        WordEntry w = NextWord();
        if (w == null || string.IsNullOrEmpty(w.text))
        {
            yield return Wait(0.3f);
            yield break;
        }

        hud.ShowWord(w.text);
        PlaySfx(w.sound != null ? w.sound : defaultWordSound);
        yield return Wait(wordTime);
        hud.HideWord();
    }

    IEnumerator PlayBonus()
    {
        Texture2D tex = bonusImages[bonusIndex % bonusImages.Count];
        bonusIndex++;

        float startY = DropStartAt(spawnDistance);
        Material m = MakeMat(tex, bonusIsCutout);
        rig.SetFrontY(startY);
        rig.ShowFront(m);
        yield return Slide(rig.SetFrontY, startY, 0f, dropTime, dropSfx);
        yield return Wait(bonusTime);
        rig.HideFront();
        Destroy(m);
    }

    // ---------- MƏSAFƏ YARDIMÇILARI ----------

    // Verilmiş məsafədə kameranın yarı görüş hündürlüyü (dünya vahidi)
    float HalfViewAt(float d)
    {
        return d * Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
    }

    // Verilmiş məsafədə, qapının tamamilə ekranın yuxarısından kənarda başladığı Y
    float DropStartAt(float d)
    {
        return HalfViewAt(d) + rig.PanelH * 0.75f;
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
        m.SetFloat("_SilhouetteOpacity", silhouetteOpacity);
        m.SetFloat("_Alpha", 1f);
        return m;
    }

    Material MakeMat(Texture2D tex, bool cutout)
    {
        if (cutout)
        {
            var m = new Material(cutoutShader) { mainTexture = tex, renderQueue = SilhouetteQueue };
            m.SetFloat("_Threshold", cutoutThreshold);
            m.SetFloat("_SilhouetteOpacity", silhouetteOpacity);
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

    WordEntry NextWord()
    {
        if (wordEntries.Count == 0) return null;

        if (wordBag.Count == 0)
        {
            var order = new List<int>();
            for (int i = 0; i < wordEntries.Count; i++) order.Add(i);
            Shuffle(order);

            // Bir sözdən sonra eyni söz dərhal təkrar gəlməsin
            if (order.Count > 1 && order[0] == lastWordIndex)
                (order[0], order[1]) = (order[1], order[0]);

            foreach (int i in order) wordBag.Enqueue(i);
        }

        lastWordIndex = wordBag.Dequeue();
        return wordEntries[lastWordIndex];
    }

    void Shuffle(List<int> list)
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