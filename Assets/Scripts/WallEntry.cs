using System;
using UnityEngine;

[Serializable]
public class WallEntry
{
    [Tooltip("Divar?n ??kli (AI-dan g?l?n PNG, 16:9).")]
    public Texture2D image;

    [Range(1, 5), Tooltip("1 = asan, 5 = boss. Hold vaxt?n? avtomatik hesablay?r.")]
    public int difficulty = 2;

    [Tooltip("0 = avtomatik. Ba?qa d?y?r = poza neç? saniy? ekranda qals?n.")]
    public float manualHoldSeconds = 0f;

    [Tooltip("Yaln?z sizin qeydl?riniz üçün.")]
    public string poseName;
}