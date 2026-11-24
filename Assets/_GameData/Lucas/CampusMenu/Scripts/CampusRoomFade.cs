using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

// Persistent controller, but the overlay itself is parented to the active XR
// camera. Recreate it on the destination camera before the room is revealed.
[DefaultExecutionOrder(1000)]
public sealed class CampusRoomFade : MonoBehaviour
{
    static CampusRoomFade running;
    Camera target;
    GameObject curtain;
    Material material;
    Scene destination;
    Transform oldHead;
    bool waitingForDestination, destinationLoaded;
    float alpha;
    int renderedFrames, lastRenderFrame=-1;

    public static void Begin(string scene,float fadeOut,float fadeIn,Transform head) {
        if(running) return;
        var root=new GameObject("Campus Return Fade");
        DontDestroyOnLoad(root);
        running=root.AddComponent<CampusRoomFade>();
        running.oldHead=head;
        running.StartCoroutine(running.Run(scene,fadeOut,fadeIn));
    }
    void OnEnable() {
        SceneManager.sceneLoaded+=Loaded;
        RenderPipelineManager.endCameraRendering+=RenderedSRP;
        Camera.onPostRender+=Rendered;
    }
    void OnDisable() {
        SceneManager.sceneLoaded-=Loaded;
        RenderPipelineManager.endCameraRendering-=RenderedSRP;
        Camera.onPostRender-=Rendered;
    }
    void OnDestroy() {
        if(curtain) Destroy(curtain);
        if(material) Destroy(material);
        if(running==this) running=null;
    }
    void RenderedSRP(ScriptableRenderContext context, Camera camera) { Rendered(camera); }
    void Rendered(Camera camera) {
        if(camera!=target || !curtain || Time.frameCount==lastRenderFrame) return;
        lastRenderFrame=Time.frameCount; renderedFrames++;
    }
    void Loaded(Scene scene,LoadSceneMode mode) {
        if(!waitingForDestination || mode!=LoadSceneMode.Single) return;
        destination=scene; destinationLoaded=true; oldHead=null;
        // Never reuse the outgoing camera, including a DontDestroyOnLoad rig.
        SetAlpha(1); Bind(FindCamera());
    }
    bool Eligible(Camera camera) {
        return camera && camera.isActiveAndEnabled && camera.gameObject.activeInHierarchy &&
            camera.targetTexture==null && (!destinationLoaded || camera.gameObject.scene==destination);
    }
    Camera FindCamera() {
        if(waitingForDestination&&!destinationLoaded) return target;
        if(!destinationLoaded && oldHead) {
            var camera=oldHead.GetComponent<Camera>(); if(Eligible(camera)) return camera;
        }
        // Prefer the head camera of the destination PlayerLocomotion, not a
        // possibly stale GameManager reference or a secondary preview camera.
        Camera candidate=null;
        foreach(var rig in FindObjectsByType<PlayerLocomotion>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)) {
            if(destinationLoaded && rig.gameObject.scene!=destination) continue;
            foreach(var camera in rig.GetComponentsInChildren<Camera>(false)) {
                if(!Eligible(camera)) continue;
                if(camera.CompareTag("MainCamera") && camera.stereoTargetEye!=StereoTargetEyeMask.None) return camera;
                if(!candidate || (camera.stereoTargetEye!=StereoTargetEyeMask.None && candidate.stereoTargetEye==StereoTargetEyeMask.None)) candidate=camera;
            }
        }
        if(candidate) return candidate;
        if(Eligible(Camera.main)) return Camera.main;
        foreach(var camera in FindObjectsByType<Camera>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            if(Eligible(camera) && camera.stereoTargetEye!=StereoTargetEyeMask.None) return camera;
        return null;
    }
    void Bind(Camera camera) {
        if(target==camera && curtain) return;
        if(curtain) { curtain.SetActive(false); Destroy(curtain); }
        curtain=null; target=camera; renderedFrames=0; lastRenderFrame=-1;
        if(!camera || !material) return;
        curtain=GameObject.CreatePrimitive(PrimitiveType.Quad);
        curtain.name="Campus XR blackout (runtime)";
        var collider=curtain.GetComponent<Collider>(); if(collider) { collider.enabled=false; Destroy(collider); }
        curtain.transform.SetParent(camera.transform,false);
        curtain.transform.localRotation=Quaternion.identity;
        // Quad is oversized for headset FOV, both eyes and asymmetric projections.
        float d=Mathf.Max(.20f,camera.nearClipPlane+.08f);
        Vector3 scale=camera.transform.lossyScale;
        float sx=Mathf.Max(.0001f,Mathf.Abs(scale.x)), sy=Mathf.Max(.0001f,Mathf.Abs(scale.y)), sz=Mathf.Max(.0001f,Mathf.Abs(scale.z));
        curtain.transform.localPosition=new Vector3(0,0,d/sz);
        curtain.transform.localScale=new Vector3(d*8/sx,d*8/sy,1);
        int mask=camera.cullingMask;
        int layer=camera.gameObject.layer;
        if((mask&(1<<layer))==0) for(int i=0;i<32;i++) if((mask&(1<<i))!=0) { layer=i; break; }
        curtain.layer=layer;
        var renderer=curtain.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=material; renderer.sortingOrder=32760;
        renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
        renderer.allowOcclusionWhenDynamic=false;
        SetAlpha(alpha);
        Debug.Log("[Campus Fade] Bound camera: "+camera.name+" | Scene: "+camera.gameObject.scene.name+" | Alpha: "+alpha);
    }
    void LateUpdate() {
        if(!Eligible(target)||!curtain) Bind(FindCamera());
    }
    void SetAlpha(float a) {
        alpha=Mathf.Clamp01(a);
        if(material) material.SetColor("_Color",new Color(0,0,0,alpha));
    }
    IEnumerator Animate(float from,float to,float duration) {
        SetAlpha(from);
        float elapsed=0; duration=Mathf.Max(.05f,duration);
        while(elapsed<duration) {
            yield return null;
            // The fade advances only while an active camera owns the curtain.
            if(Eligible(target)&&curtain) elapsed+=Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from,to,Mathf.SmoothStep(0,1,elapsed/duration)));
        }
        SetAlpha(to);
    }
    IEnumerator Run(string scene,float outTime,float inTime) {
        var shader=Resources.Load<Shader>("CampusMenuOverlay");
        if(!shader || !shader.isSupported) {
            Debug.LogError("[Campus Fade] Missing or unsupported CampusMenuOverlay shader. Import the Resources folder.");
            Destroy(gameObject); yield break;
        }
        material=new Material(shader); material.name="Campus blackout (runtime)"; material.renderQueue=5000;
        SetAlpha(0); Bind(FindCamera());
        if(!target) { Debug.LogError("[Campus Fade] No outgoing camera."); Destroy(gameObject); yield break; }
        yield return Animate(0,1,outTime);
        yield return new WaitForEndOfFrame();
        waitingForDestination=true;
        var old=GameManager.Instance;
        if(old) { Destroy(old.gameObject); yield return null; }
        var load=SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);
        if(load==null) { Debug.LogError("[Campus Fade] Scene load failed: "+scene); Destroy(gameObject); yield break; }
        yield return load;
        if(!destinationLoaded) { destination=SceneManager.GetActiveScene(); destinationLoaded=true; Bind(FindCamera()); }
        // Wait for actual renders of the new room, while alpha stays at 1.
        float deadline=Time.realtimeSinceStartup+8f;
        while((!Eligible(target)||!curtain||renderedFrames<2)&&Time.realtimeSinceStartup<deadline) {
            if(!Eligible(target)||!curtain) Bind(FindCamera());
            yield return null;
        }
        if(!Eligible(target)||!curtain) {
            Debug.LogError("[Campus Fade] Destination XR camera not available. Check the Initial Room rig."); Destroy(gameObject); yield break;
        }
        if(renderedFrames<2) Debug.LogWarning("[Campus Fade] Render callback timeout; continuing on active destination camera.");
        // Let Start / XR tracking settle without revealing a bright first frame.
        yield return new WaitForSecondsRealtime(.15f);
        Debug.Log("[Campus Fade] Fade in started: "+target.name+" | "+Mathf.Max(.05f,inTime)+" s");
        yield return Animate(1,0,inTime);
        Debug.Log("[Campus Fade] Fade in complete.");
        Destroy(gameObject);
    }
}
