using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Temporary, non-interactive markers. Never changes a ClubBase or ClubData.
[DisallowMultipleComponent]
public sealed class CampusTutorialClubReveal : MonoBehaviour
{
    sealed class Marker {
        public GameObject root;
        public Vector3 ground;
        public float height;
        public float focusSeconds, riseSeconds, visualSeconds, retractStart;
        public bool activated;
        public LineRenderer ring, pulse, beam, beamHalo, chevron;
        public RectTransform label;
        public CanvasGroup group;
    }
    readonly List<Marker> markers = new List<Marker>();
    Material material, haloMaterial;
    Transform head;
    float interval, height, iceHeight, viewAngle, dwell, nextActivation;
    float beamWidth, glowWidth, labelScale;
    const float RiseSeconds = .85f;
    bool retracting;
    float retractElapsed, retractDuration;
    public bool RetractFinished => !retracting && markers.Count == 0;

    public void BeginRetract(float seconds) {
        if (retracting || markers.Count == 0) return;
        retractDuration=Mathf.Max(.1f,seconds); retractElapsed=0f; retracting=true;
        foreach(var m in markers) m.retractStart=1-Mathf.Pow(1-Mathf.Clamp01(m.riseSeconds/RiseSeconds),3);
    }
    public float LabelMaxTiltDegrees { get; set; } = 30f;
    public int Count => markers.Count;
    public int RevealedCount { get { int n=0; foreach(var m in markers) if(m.activated && m.riseSeconds>=RiseSeconds) n++; return n; } }
    public bool RevealFinished => RevealedCount == Count;

    public void Begin(CampusMenu menu, Transform playerHead, Sprite rounded, float revealInterval, float beaconHeight, float coreWidth, float haloWidth, float billboardScale, float iceCreamHeight, float focusAngle, float focusDwell) {
        Clear(); head=playerHead; interval=Mathf.Max(.1f,revealInterval); height=Mathf.Max(1f,beaconHeight); nextActivation=Time.unscaledTime;
        iceHeight=Mathf.Max(1f,iceCreamHeight); viewAngle=Mathf.Clamp(focusAngle,5f,45f); dwell=Mathf.Max(.05f,focusDwell);
        beamWidth=Mathf.Max(.12f,coreWidth); glowWidth=Mathf.Max(beamWidth,haloWidth); labelScale=Mathf.Max(.0022f,billboardScale);
        var shader=Resources.Load<Shader>("TutorialBeaconGlow");
        bool hdr=shader && shader.isSupported;
        if(!hdr) shader=Shader.Find("Sprites/Default");
        if (!shader) shader=Shader.Find("Universal Render Pipeline/Unlit");
        if (!shader) { Debug.LogWarning("[Tutorial Clubs] No supported marker shader.",this); return; }
        if (!material) material=new Material(shader);
        if (!haloMaterial) haloMaterial=new Material(shader);
        // Keep the pastel-yellow hue visible instead of washing it out to white.
        if(hdr) { material.SetFloat("_Intensity",1.15f); haloMaterial.SetFloat("_Intensity",1.0f); }
        // Render the broad halo first, then the brighter, solid core.
        haloMaterial.renderQueue=3000; material.renderQueue=3001;
        var sceneClubs=FindObjectsByType<ClubBase>(FindObjectsSortMode.None);
        var byId=new Dictionary<ClubID,ClubBase>();
        foreach(var c in sceneClubs) if(c && c.Data && c.gameObject.scene==gameObject.scene && !byId.ContainsKey(c.Data.id)) byId.Add(c.Data.id,c);
        var seen=new HashSet<ClubID>();
        if(menu && menu.clubs!=null) {
            foreach(var entry in menu.clubs) {
                if(Count>=5) break;
                if(entry==null || !entry.configured || seen.Contains(entry.id)) continue;
                byId.TryGetValue(entry.id,out ClubBase club);
                Transform anchor=entry.arrivalAnchor;
                if(!anchor && !club) continue;
                Vector3 p=anchor?anchor.position:ClubPosition(club);
                Sprite logo=entry.logo;
                // Do not fall back to the known incorrect IceCream ClubData sprite.
                if(!logo && club && entry.id!=ClubID.IceCream) logo=club.Data.logo;
                string title=string.IsNullOrWhiteSpace(entry.displayName)?entry.id.ToString():entry.displayName;
                Add(entry.id,p,title,logo,rounded); seen.Add(entry.id);
            }
        }
        // Only infer missing IDs if the active scene really contains exactly five unique clubs.
        if(byId.Count==5 && Count<5) {
            foreach(var pair in byId) {
                if(Count>=5) break;
                if(!seen.Add(pair.Key)) continue;
                var data=pair.Value.Data;
                Add(pair.Key,ClubPosition(pair.Value),string.IsNullOrWhiteSpace(data.title)?pair.Key.ToString():data.title,
                    pair.Key==ClubID.IceCream?null:data.logo,rounded);
            }
        }
        if(Count!=5) Debug.LogWarning("[Tutorial Clubs] Revealing "+Count+" of 5 clubs. Configure all five CampusMenu Club IDs and Arrival Anchors.",this);
    }
    Vector3 ClubPosition(ClubBase club) {
        var col=club.GetComponent<Collider>();
        if(col && col.enabled) { var p=col.bounds.center; p.y=col.bounds.min.y; return p; }
        return club.transform.position;
    }
    float HeightFor(ClubID id) {
        // Assign heights by club identity, independent of menu order.
        // Keep Ice Cream at its existing dedicated height.
        float baseHeight = Mathf.Max(3f,height);
        switch(id) {
            case ClubID.IceCream: return iceHeight;
            case ClubID.TableTennis: return baseHeight-1.6f;
            case ClubID.Cornhole: return 9f;
            case ClubID.Motorsport: return 6f;
            case ClubID.Archery: return baseHeight+3.2f;
            default: return height;
        }
    }
    void Add(ClubID id,Vector3 ground,string name,Sprite logo,Sprite rounded) {
        var m=new Marker {ground=ground,height=HeightFor(id)};
        m.root=new GameObject("Tutorial club beacon - "+name); m.root.transform.SetParent(transform,false);
        m.ring=Line(m.root.transform,"Ground ring",.13f,64,true,true);
        m.pulse=Line(m.root.transform,"Pulse",.09f,64,true,true);
        m.beamHalo=Line(m.root.transform,"Beam halo",glowWidth,2,false,false);
        m.beamHalo.sharedMaterial=haloMaterial;
        m.beam=Line(m.root.transform,"Beam core",beamWidth,2,false,false);
        m.chevron=Line(m.root.transform,"Down arrow",.13f,3,false,false);
        var label=new GameObject("Billboard",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));
        m.label=label.GetComponent<RectTransform>(); m.label.SetParent(m.root.transform,false); m.label.sizeDelta=new Vector2(520,156);
        var canvas=label.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace; canvas.overrideSorting=true; canvas.sortingOrder=8;
        m.group=label.GetComponent<CanvasGroup>(); m.group.interactable=false; m.group.blocksRaycasts=false;
        var backing=ImageAt(m.label,"Navy background",Vector2.zero,new Vector2(520,156),new Color(.012f,.129f,.271f,.96f));
        if(rounded) {backing.sprite=rounded; backing.type=Image.Type.Sliced;}
        var accent=ImageAt(m.label,"Cream accent",new Vector2(0,-73),new Vector2(480,6),new Color(.98f,.95f,.89f));
        if(logo) { var image=ImageAt(m.label,"Club logo",new Vector2(-183,0),new Vector2(122,122),Color.white); image.sprite=logo; image.preserveAspect=true; }
        var textObj=new GameObject("Club name",typeof(RectTransform),typeof(TextMeshProUGUI));
        var tr=textObj.GetComponent<RectTransform>(); tr.SetParent(m.label,false); tr.anchoredPosition=new Vector2(logo?65:0,0); tr.sizeDelta=new Vector2(logo?354:488,136);
        var text=textObj.GetComponent<TextMeshProUGUI>(); text.text=name; text.color=CampusTutorial.Gold; text.fontStyle=FontStyles.Bold; text.alignment=TextAlignmentOptions.Center; text.fontSize=60; text.enableAutoSizing=true; text.fontSizeMin=38; text.fontSizeMax=60; text.raycastTarget=false;
        markers.Add(m); m.root.SetActive(false);
    }
    static Image ImageAt(Transform parent,string name,Vector2 position,Vector2 size,Color color) {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image)); var r=go.GetComponent<RectTransform>(); r.SetParent(parent,false); r.anchoredPosition=position; r.sizeDelta=size;
        var im=go.GetComponent<Image>(); im.color=color; im.raycastTarget=false; return im;
    }
    LineRenderer Line(Transform parent,string name,float width,int count,bool loop,bool flat) {
        var go=new GameObject(name); go.transform.SetParent(parent,false); var line=go.AddComponent<LineRenderer>();
        line.useWorldSpace=true; line.positionCount=count; line.loop=loop; line.widthMultiplier=width; line.numCapVertices=3;
        line.alignment=flat?LineAlignment.TransformZ:LineAlignment.View;
        if(flat) go.transform.rotation=Quaternion.Euler(90,0,0);
        line.sharedMaterial=material; line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows=false; return line;
    }
    static void ColorLine(LineRenderer line,Color c) {line.startColor=line.endColor=c;}
    static Color BeaconYellow(float alpha) {
        Color c=CampusTutorial.Gold;
        c.a=alpha;
        return c;
    }
    static void Circle(LineRenderer line,Vector3 center,float radius) {
        for(int j=0;j<line.positionCount;j++) {float a=j*2*Mathf.PI/line.positionCount;line.SetPosition(j,center+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));}
    }
    void LateUpdate() {Tick();}
    // Measure head direction, not hand direction or eye-tracking hardware.
    // Aim at the club entrance around eye level, not the unseen top of a tall beam.
    float FocusAngle(Marker m) {
        Vector3 aim=m.ground+Vector3.up*1.6f-head.position;
        return aim.sqrMagnitude<.0001f?0f:Vector3.Angle(head.forward,aim);
    }
    void Tick() {
        if(!head) { if(retracting) Clear(); return; }
        float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
        if(retracting) {
            retractElapsed=Mathf.Min(retractDuration,retractElapsed+dt);
            if(retractElapsed>=retractDuration) { Clear(); return; }
            float remaining=1f-Mathf.SmoothStep(0f,1f,retractElapsed/retractDuration);
            // All visible markers retract together, independent of head direction.
            foreach(var m in markers) if(m.activated) DrawMarker(m,m.retractStart*remaining);
            return;
        }
        float now=Time.unscaledTime;
        Marker candidate=null;
        float bestAngle=float.PositiveInfinity;
        bool visibleRise=false;
        foreach(var m in markers) {
            float angle=FocusAngle(m);
            if(m.activated) {
                // Hysteresis prevents jitter at the boundary. Looking away freezes
                // the ascent, and looking back resumes it rather than replaying it.
                if(m.riseSeconds<RiseSeconds && angle<=viewAngle+6f) visibleRise=true;
                continue;
            }
            m.focusSeconds=angle<=viewAngle?m.focusSeconds+dt:0f;
            if(m.focusSeconds>=dwell && angle<bestAngle) { candidate=m; bestAngle=angle; }
        }
        // Prefer the most central club; do not begin a second ascent while the
        // player is watching another one. Off-screen paused markers cannot block discovery.
        if(candidate!=null && !visibleRise && now>=nextActivation) {
            candidate.activated=true;
            candidate.root.SetActive(true);
            nextActivation=now+interval;
        }
        foreach(var m in markers) {
            if(!m.activated) continue;
            bool rising=m.riseSeconds<RiseSeconds;
            if(!rising || FocusAngle(m)<=viewAngle+6f) {
                m.riseSeconds=Mathf.Min(RiseSeconds,m.riseSeconds+dt);
                m.visualSeconds+=dt;
            }
            float t=Mathf.Clamp01(m.riseSeconds/RiseSeconds); float rise=1-Mathf.Pow(1-t,3);
            DrawMarker(m,rise);
        }
    }
    void DrawMarker(Marker m,float rise) {
            float elapsed=m.visualSeconds;
            float wave=Mathf.Repeat(elapsed*.72f,1); float breathe=.5f+.5f*Mathf.Sin(elapsed*3.8f);
            Vector3 floor=m.ground+Vector3.up*.055f;
            Circle(m.ring,floor,Mathf.Lerp(.1f,1.45f,rise)*(.96f+.04f*breathe)*(retracting?Mathf.Clamp01(rise*10f):1f)); ColorLine(m.ring,BeaconYellow(rise));
            Circle(m.pulse,floor+Vector3.up*.009f,Mathf.Lerp(.85f,2.5f,wave)*rise); ColorLine(m.pulse,BeaconYellow((1-wave)*rise*.7f));
            Vector3 end=floor+Vector3.up*(m.height*rise+.18f*breathe*rise);
            m.beam.SetPosition(0,floor); m.beam.SetPosition(1,end); ColorLine(m.beam,BeaconYellow((.88f+.12f*breathe)*rise));
            m.beamHalo.SetPosition(0,floor); m.beamHalo.SetPosition(1,end); ColorLine(m.beamHalo,BeaconYellow((.25f+.12f*breathe)*rise));
            float scale=labelScale*Mathf.Clamp(Vector3.Distance(head.position,end)/12f,1,8f);
            Vector3 labelPos=end+Vector3.up*((.45f+78f*scale)*(retracting?rise:1f));
            // Face the player's eyes vertically as well as horizontally.
            // Keep the billboard upright and cap its tilt for readability.
            Quaternion rot=CampusTutorial.FaceViewer(labelPos,head.position,head.forward,LabelMaxTiltDegrees);
            m.label.SetPositionAndRotation(labelPos,rot);
            // Increase angular legibility for distant clubs, without oversized near markers.
            
            var parentScale=m.label.parent.lossyScale;
            m.label.localScale=new Vector3(scale/Mathf.Max(.0001f,Mathf.Abs(parentScale.x)),scale/Mathf.Max(.0001f,Mathf.Abs(parentScale.y)),scale/Mathf.Max(.0001f,Mathf.Abs(parentScale.z)));
            m.group.alpha=rise;
            Vector3 side=rot*Vector3.right*(.43f*(retracting?rise:1f));
            float arrowHeight=.43f*(retracting?rise:1f);
            m.chevron.SetPosition(0,end-side+Vector3.up*arrowHeight); m.chevron.SetPosition(1,end); m.chevron.SetPosition(2,end+side+Vector3.up*arrowHeight); ColorLine(m.chevron,BeaconYellow(rise));
    }
    public void Clear() {
        retracting=false; retractElapsed=0f;
        foreach(var m in markers) if(m.root) {m.root.SetActive(false); Destroy(m.root);}
        markers.Clear();
    }
    void OnDisable() {Clear();}
    void OnDestroy() {Clear(); if(material) Destroy(material); if(haloMaterial) Destroy(haloMaterial);}
}
