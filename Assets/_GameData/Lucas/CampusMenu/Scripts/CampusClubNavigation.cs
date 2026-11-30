using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

// Visual guidance only. Does not move the player, alter teleport settings, or enter clubs.
[DisallowMultipleComponent]
public sealed class CampusClubNavigation : MonoBehaviour
{
    [Header("Ground guidance")]
    public Color yellow = new Color(1f,.82f,.12f,1);
    [Min(.2f)] public float arrivalRadius = .8f;
    [Min(.05f)] public float dashLength = .30f;
    [Min(.05f)] public float dashGap = .18f;
    [Min(.01f)] public float dashWidth = .045f;
    [Min(.01f)] public float groundOffset = .045f;
    [Range(10,256)] public int maxDashes = 160;
    [Min(.02f)] public float refreshInterval = .08f;
    [Tooltip("Optional unlit material; otherwise uses Sprites/Default.")]
    public Material lineMaterial;
    public bool HasTarget { get; private set; }
    public ClubID TargetID { get; private set; }
    public string TargetName { get; private set; }
    PlayerLocomotion player; Transform head;
    Vector3 target;
    LayerMask teleportLayers = ~0;
    float maxSlope=30f, nextUpdate;
    GameObject root;
    LineRenderer ringCore,ringHalo,pulse;
    Material runtimeMaterial;
    readonly List<LineRenderer> cores = new List<LineRenderer>();
    readonly List<LineRenderer> halos = new List<LineRenderer>();
    const int RingPoints=96;
    static T Read<T>(object obj,string name,T fallback) {
        if(obj==null) return fallback;
        var f=obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        return f!=null&&f.GetValue(obj) is T value?value:fallback;
    }
    public void SetPlayer(PlayerLocomotion locomotion, Transform cameraHead) {
        player=locomotion; head=cameraHead;
        if(player) { teleportLayers=Read(player,"teleportLayers",(LayerMask)~0); maxSlope=Read(player,"maxSlopeAngle",30f); }
    }
    public bool Begin(ClubID id,string name,Transform anchor) {
        if(!player||!head||!anchor||!TryGround(anchor.position,.4f,1.5f,out Vector3 point)) return false;
        EnsureVisuals(); if(!root) return false;
        TargetID=id; TargetName=name; target=point; HasTarget=true;
        root.SetActive(true); nextUpdate=0;
        UpdateGuide(); AnimateRing(); return true;
    }
    public void Clear() {
        HasTarget=false; TargetName=null;
        if(root) root.SetActive(false);
    }
    void OnDisable() { Clear(); }
    void OnDestroy() { if(root) Destroy(root); if(runtimeMaterial) Destroy(runtimeMaterial); }
    void LateUpdate() {
        if(!HasTarget) return;
        if(!player||!head) { Clear(); return; }
        Vector3 foot=new Vector3(head.position.x,player.transform.position.y,head.position.z);
        Vector3 delta=foot-target; float vertical=Mathf.Abs(delta.y); delta.y=0;
        if(delta.magnitude<=arrivalRadius&&vertical<.65f) { Clear(); return; }
        AnimateRing();
        if(Time.unscaledTime>=nextUpdate) { nextUpdate=Time.unscaledTime+refreshInterval; UpdateGuide(); }
    }
    bool TryGround(Vector3 p,float above,float below,out Vector3 point) {
        point=default;
        // Select the nearest valid floor, ignoring trigger-only club zones.
        if(!Physics.Raycast(p+Vector3.up*above,Vector3.down,out RaycastHit hit,above+below,teleportLayers,QueryTriggerInteraction.Ignore)) return false;
        if(Vector3.Angle(hit.normal,Vector3.up)>maxSlope) return false;
        point=hit.point; return true;
    }
    void EnsureVisuals() {
        if(root) return;
        if(!lineMaterial) {
            Shader shader=Shader.Find("Sprites/Default");
            if(!shader) shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if(!shader) { Debug.LogError("[Campus Navigation] No compatible unlit shader. Assign Line Material.",this); return; }
            runtimeMaterial=new Material(shader); runtimeMaterial.name="Campus guide (runtime)";
        }
        root=new GameObject("Campus Navigation (Runtime)");
        ringCore=MakeLine("Arrival ring",true,RingPoints,.05f);
        ringHalo=MakeLine("Arrival halo",true,RingPoints,.19f);
        pulse=MakeLine("Arrival pulse",true,RingPoints,.045f);
        root.SetActive(false);
    }
    LineRenderer MakeLine(string name,bool loop,int points,float width) {
        var go=new GameObject(name); go.transform.SetParent(root.transform,false);
        var line=go.AddComponent<LineRenderer>(); line.useWorldSpace=true; line.loop=loop; line.positionCount=points;
        line.widthMultiplier=width; line.numCapVertices=4; line.numCornerVertices=2;
        line.alignment=LineAlignment.TransformZ; go.transform.rotation=Quaternion.Euler(90,0,0);
        line.sharedMaterial=lineMaterial?lineMaterial:runtimeMaterial;
        line.shadowCastingMode=ShadowCastingMode.Off; line.receiveShadows=false;
        return line;
    }
    Color WithAlpha(float a) { var c=yellow; c.a=a; return c; }
    void AnimateRing() {
        float t=Time.unscaledTime;
        float breath=1f+.055f*Mathf.Sin(t*4f);
        DrawRing(ringCore,arrivalRadius*breath,WithAlpha(1));
        DrawRing(ringHalo,arrivalRadius*breath,WithAlpha(.24f+.08f*Mathf.Sin(t*4f)));
        float phase=Mathf.Repeat(t/1.5f,1f);
        DrawRing(pulse,arrivalRadius*(.7f+.8f*phase),WithAlpha((1-phase)*.75f));
    }
    void DrawRing(LineRenderer line,float radius,Color color) {
        line.startColor=line.endColor=color;
        for(int i=0;i<RingPoints;i++) {
            float a=i*2*Mathf.PI/RingPoints;
            line.SetPosition(i,target+new Vector3(Mathf.Cos(a)*radius,groundOffset+.012f,Mathf.Sin(a)*radius));
        }
    }
    void EnsureDash(int index) {
        while(cores.Count<=index) {
            var h=MakeLine("Dash halo "+cores.Count,false,2,dashWidth*3.1f);
            var c=MakeLine("Dash "+cores.Count,false,2,dashWidth);
            halos.Add(h); cores.Add(c);
        }
    }
    void UpdateGuide() {
        if(!root||!head||!player) return;
        Vector3 foot=new Vector3(head.position.x,player.transform.position.y,head.position.z);
        Vector3 horizontal=target-foot; horizontal.y=0;
        float distance=horizontal.magnitude, usable=distance-arrivalRadius;
        int used=0; float step=Mathf.Max(.10f,dashLength+dashGap);
        // Limit line count on Quest. Stretch the spacing if the route is very long.
        step=Mathf.Max(step,usable/Mathf.Max(1,maxDashes));
        float length=Mathf.Min(step*.78f,dashLength*Mathf.Max(1,step/Mathf.Max(.10f,dashLength+dashGap)));
        if(usable>.05f && distance>.05f) {
            for(float d=.30f;d<usable&&used<maxDashes;d+=step) {
                float end=Mathf.Min(d+length,usable);
                Vector3 a=Vector3.Lerp(foot,target,d/distance),b=Vector3.Lerp(foot,target,end/distance);
                // Gaps are intentional where no valid floor is found. This is a direct
                // bearing, not an obstacle-avoiding NavMesh path.
                if(!TryGround(a,.35f,1.2f,out Vector3 ga)||!TryGround(b,.35f,1.2f,out Vector3 gb)) continue;
                EnsureDash(used);
                var core=cores[used]; var halo=halos[used];
                core.enabled=halo.enabled=true; core.widthMultiplier=dashWidth; halo.widthMultiplier=dashWidth*3.1f;
                core.startColor=core.endColor=WithAlpha(1); halo.startColor=halo.endColor=WithAlpha(.23f);
                core.SetPosition(0,ga+Vector3.up*(groundOffset+.009f)); core.SetPosition(1,gb+Vector3.up*(groundOffset+.009f));
                halo.SetPosition(0,ga+Vector3.up*groundOffset); halo.SetPosition(1,gb+Vector3.up*groundOffset);
                used++;
            }
        }
        for(int i=used;i<cores.Count;i++) { cores[i].enabled=false; halos[i].enabled=false; }
    }
}
