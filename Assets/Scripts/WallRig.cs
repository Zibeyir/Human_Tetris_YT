using UnityEngine;
using UnityEngine.Rendering;

public class WallRig : MonoBehaviour
{
    private const float FrameThickness = 0.06f;
    private const float Depth = 0.9f;
    private const float RailThin = 0.05f;
    private const float FrontZ = -0.1f;   // Coming Soon (öndə, əvvəl -0.02 idi)
    private const float BackZ = 0f;       // Silüet (arxada, əvvəl 0.02 idi)

    private Camera cam;
    private Transform target;

    private Transform root;
    private Transform frontT, silT;
    private MeshRenderer frontR, silR;
    private Material frameMat;
    private float panelH, panelW;

    public Transform Root => root;
    public float PanelW => panelW;
    public float PanelH => panelH;
    public float DropStartY => panelH * 1.3f;
     public void Init(Camera c, Transform _target, float hitDistance, float panelFraction, float imageAspect)
    {
        target = _target;
        cam = c;
        frameMat = new Material(Shader.Find("Unlit/Color")) { color = Color.white };
        root = new GameObject("HumanTetrisGate").transform;

        float viewH = 2f * hitDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        panelH = viewH * panelFraction;
        panelW = panelH * imageAspect;
        float t = panelH * FrameThickness;

        silT = MakeQuad("Silhouette", BackZ, out silR);
        frontT = MakeQuad("ComingSoon", FrontZ, out frontR);
        silR.enabled = false;
        frontR.enabled = false;

        BuildFrame(t, FrontZ);
        BuildFrame(t, Depth);

        float ex = panelW * 0.5f + t * 0.5f;
        float ey = panelH * 0.5f + t * 0.5f;
        float zMid = Depth * 0.5f;
        //Box(new Vector3(ex, ey, zMid), new Vector3(t, t, Depth));
        //Box(new Vector3(-ex, ey, zMid), new Vector3(t, t, Depth));
        //Box(new Vector3(ex, -ey, zMid), new Vector3(t, t, Depth));
        //Box(new Vector3(-ex, -ey, zMid), new Vector3(t, t, Depth));

        SetDistance(hitDistance);
    }

    Transform MakeQuad(string name, float z, out MeshRenderer r)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.transform.localScale = new Vector3(panelW, panelH, 1f);
        Destroy(go.GetComponent<Collider>());
        r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    void BuildFrame(float t, float z)
    {
        //float ex = panelW * 0.5f + t * 0.5f;
        //float ey = panelH * 0.5f + t * 0.5f;
        //Box(new Vector3(0, ey, z), new Vector3(panelW + 2f * t, t, RailThin));
        //Box(new Vector3(0, -ey, z), new Vector3(panelW + 2f * t, t, RailThin));
        //Box(new Vector3(ex, 0, z), new Vector3(t, panelH, RailThin));
        //Box(new Vector3(-ex, 0, z), new Vector3(t, panelH, RailThin));
    }

    void Box(Vector3 localPos, Vector3 size)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = "Frame";
        b.transform.SetParent(root, false);
        b.transform.localPosition = localPos;
        b.transform.localScale = size;
        Destroy(b.GetComponent<Collider>());
        b.GetComponent<MeshRenderer>().sharedMaterial = frameMat;
    }

    // ---------- Ön qat: Coming Soon ----------

    public void SetFrontY(float y) => frontT.localPosition = new Vector3(0f, y, FrontZ);

    public void ShowFront(Material m)
    {
        frontR.sharedMaterial = m;
        frontR.enabled = true;
    }

    public void HideFront() => frontR.enabled = false;

    // ---------- Arxa qat: silüet ----------

    public void SetSilhouetteY(float y) => silT.localPosition = new Vector3(0f, y, BackZ);

    public void ShowSilhouette(Material m)
    {
        silR.sharedMaterial = m;
        silR.enabled = true;
    }

    public void SetSilhouetteAlpha(float a)
    {
        if (silR.sharedMaterial != null) silR.sharedMaterial.SetFloat("_Alpha", a);
    }

    public void HideSilhouette() => silR.enabled = false;

    // ---------- Məsafə ----------

    public void SetDistance(float d)
    {
        Transform c = target;
        root.position = c.position + c.forward * d;
        root.rotation = c.rotation;
    }
}