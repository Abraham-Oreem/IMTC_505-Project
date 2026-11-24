using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Temporary annotations on the real editable menu. Never changes its assets,
// button actions, collider, or controller input. All graphics are non-interactive.
[DisallowMultipleComponent]
public sealed class CampusTutorialMenuAnnotations : MonoBehaviour
{
    GameObject layer;
    RectTransform root, overlay;
    Sprite rounded;
    TMP_FontAsset font;
    TMP_Text menuControls;
    string originalControls;
    bool originalRichText;
    static readonly Color Navy = new Color(.012f,.129f,.271f,.98f);
    static readonly Color Cream = new Color(.98f,.95f,.89f,1f);
    static readonly Color Gold = CampusTutorial.Gold;
    static readonly Color Edge = new Color(.012f,.129f,.271f,1f);
    const float NoteWidth = 410f;
    const float Gap = 44f;

    sealed class SpeakingHighlight {
        public readonly List<Image> accents = new List<Image>();
        public readonly List<Image> halos = new List<Image>();
    }
    readonly Dictionary<string,SpeakingHighlight> highlights = new Dictionary<string,SpeakingHighlight>();
    static readonly Color Invisible = new Color(1f,.88f,.28f,0f);

    // Called from the tutorial's LateUpdate with the clip that is actually playing.
    // No independent timer, no animation on text, and no interaction with real menu buttons.
    public void SetSpeakingClip(string clipName) {
        if (!layer) return;
        float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*5.5f);
        foreach(var pair in highlights) {
            bool active=pair.Key==clipName;
            Color accent=active ? Color.Lerp(new Color(1f,.82f,.18f,1f),new Color(1f,.96f,.63f,1f),pulse) : Cream;
            Color halo=active ? new Color(1f,.87f,.28f,Mathf.Lerp(.24f,.48f,pulse)) : Invisible;
            foreach(var im in pair.Value.accents) if(im) im.color=accent;
            foreach(var im in pair.Value.halos) if(im) im.color=halo;
        }
    }

    public bool Begin(GameObject panel, Sprite cornerSprite, TMP_FontAsset menuFont)
    {
        Clear();
        if (!panel) return false;
        root = panel.GetComponent<RectTransform>();
        Transform overview = panel.transform.Find("Overview");
        if (!root || !overview) return false;
        rounded = cornerSprite; font = menuFont;
        Canvas.ForceUpdateCanvases();
        var progress = new List<RectTransform>();
        Add(progress,overview,"Progress label"); Add(progress,overview,"Progress value");
        for(int i=0;i<5;i++) Add(progress,overview,"Progress "+i);
        var clubs = new List<RectTransform>();
        for(int i=1;i<=5;i++) Add(clubs,overview,"Club "+i);
        var back = new List<RectTransform>(); Add(back,overview,"Return to room");
        if(progress.Count<7 || clubs.Count<5 || back.Count==0) {
            Debug.LogWarning("[Tutorial Menu] Cannot find the progress, club list or return row in the editable menu.",this);
            return false;
        }
        layer = new GameObject("Tutorial annotations (temporary)",typeof(RectTransform),typeof(CanvasGroup));
        overlay = layer.GetComponent<RectTransform>();
        overlay.SetParent(root,false); overlay.anchorMin=overlay.anchorMax=root.pivot;
        overlay.anchoredPosition3D=Vector3.zero; overlay.sizeDelta=Vector2.zero;
        overlay.SetAsLastSibling();
        var group=layer.GetComponent<CanvasGroup>(); group.interactable=false; group.blocksRaycasts=false;
        Rect a=BoundsOf(progress), b=BoundsOf(clubs), c=BoundsOf(back);
        // Keep labels outside the actual interactive panel; no menu elements are moved.
        float noteLeft=root.rect.xMax+Gap;
        // Allow some room for customized layouts and preserve the order of the three notes.
        float y1=a.center.y, y2=Mathf.Min(b.center.y,y1-160), y3=Mathf.Min(c.center.y,y2-190);
        Note(a,noteLeft,y1,126,"01  YOUR PROGRESS","See how many clubs\nyou have completed.","Menu_Progress");
        Note(b,noteLeft,y2,150,"02  FIND A CLUB","Select a club to show\na yellow route to it.","Menu_Navigation");
        Note(c,noteLeft,y3,126,"03  RETURN","Return to the\ninitial room.","Menu_Return_to_Initial_Room");
        float exitY=Mathf.Min(root.rect.yMin+4,y3-115);
        var exitCenter=new Vector2(noteLeft+NoteWidth*.5f,exitY);
        var exitGlow=new SpeakingHighlight(); highlights.Add("Close_the_Menu",exitGlow);
        exitGlow.halos.Add(ImageAt("Exit narration halo",exitCenter,new Vector2(NoteWidth+20,90),Invisible,true));
        exitGlow.halos.Add(ImageAt("Exit narration rim",exitCenter,new Vector2(NoteWidth+8,78),Invisible,true));
        ImageAt("Exit instruction background",exitCenter,new Vector2(NoteWidth,70),Navy,true);
        TextAt("Exit instruction",CampusTutorial.HighlightButtons("Press Menu again to close"),new Vector2(noteLeft+NoteWidth*.5f,exitY),new Vector2(NoteWidth-22,62),30,Cream,true);
        // Highlight physical button names in the real menu footer for the lesson only.
        var controls=root.Find("Controls");
        menuControls=controls ? controls.GetComponent<TMP_Text>() : null;
        if(menuControls) {
            originalControls=menuControls.text; originalRichText=menuControls.richText;
            menuControls.richText=true;
            menuControls.text=CampusTutorial.HighlightButtons(originalControls);
        }
        return true;
    }
    static void Add(List<RectTransform> items,Transform parent,string name) {
        var t=parent.Find(name) as RectTransform; if(t) items.Add(t);
    }
    Rect BoundsOf(List<RectTransform> items) {
        Vector2 lo=new Vector2(float.PositiveInfinity,float.PositiveInfinity), hi=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
        var corners=new Vector3[4];
        foreach(var t in items) { t.GetWorldCorners(corners); foreach(var corner in corners) {
            var p=root.InverseTransformPoint(corner); lo=Vector2.Min(lo,new Vector2(p.x,p.y)); hi=Vector2.Max(hi,new Vector2(p.x,p.y));
        }}
        // Narrow margins keep the progress and club-list highlights separate.
        return Rect.MinMaxRect(lo.x-8,lo.y-5,hi.x+8,hi.y+5);
    }
    void Note(Rect box,float noteLeft,float y,float height,string heading,string body,string clipName) {
        var glow=new SpeakingHighlight(); highlights.Add(clipName,glow);
        // Wide translucent strokes behind the normal outline give a readable glow
        // even when the Quest renderer does not have Bloom enabled.
        Frame(box,21,Invisible,glow.halos);
        Frame(box,10,Edge); Frame(box,5,Cream,glow.accents);
        Vector2 from=new Vector2(box.xMax,box.center.y), to=new Vector2(noteLeft,y);
        float elbow=(root.rect.xMax+noteLeft)*.5f;
        Vector2 p1=new Vector2(elbow,from.y), p2=new Vector2(elbow,to.y);
        Segment(from,p1,15,Invisible,glow.halos); Segment(p1,p2,15,Invisible,glow.halos); Segment(p2,to,15,Invisible,glow.halos);
        Segment(from,p1,8,Edge); Segment(p1,p2,8,Edge); Segment(p2,to,8,Edge);
        Segment(from,p1,4,Cream,glow.accents); Segment(p1,p2,4,Cream,glow.accents); Segment(p2,to,4,Cream,glow.accents);
        Vector2 center=new Vector2(noteLeft+NoteWidth*.5f,y);
        glow.halos.Add(ImageAt(heading+" narration halo",center,new Vector2(NoteWidth+20,height+20),Invisible,true));
        glow.accents.Add(ImageAt(heading+" border",center,new Vector2(NoteWidth,height),Cream,true));
        ImageAt(heading+" card",center,new Vector2(NoteWidth-7,height-7),Navy,true);
        TextAt(heading,heading,center+Vector2.up*(height*.5f-29),new Vector2(NoteWidth-30,40),30,Gold,true);
        TextAt(heading+" explanation",body,center-Vector2.up*22,new Vector2(NoteWidth-30,height-60),36,Cream,false);
    }
    void Frame(Rect b,float w,Color color,List<Image> track=null) {
        Segment(new Vector2(b.xMin,b.yMin),new Vector2(b.xMax,b.yMin),w,color,track);
        Segment(new Vector2(b.xMax,b.yMin),new Vector2(b.xMax,b.yMax),w,color,track);
        Segment(new Vector2(b.xMax,b.yMax),new Vector2(b.xMin,b.yMax),w,color,track);
        Segment(new Vector2(b.xMin,b.yMax),new Vector2(b.xMin,b.yMin),w,color,track);
    }
    void Segment(Vector2 a,Vector2 b,float width,Color color,List<Image> track=null) {
        Vector2 d=b-a; if(d.sqrMagnitude<.01f) return;
        var image=ImageAt("Outline / leader",(a+b)*.5f,new Vector2(d.magnitude+width,width),color,false);
        image.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
        if(track!=null) track.Add(image);
    }
    RectTransform RectAt(string name,Vector2 pos,Vector2 size, System.Type component) {
        var g=new GameObject(name,typeof(RectTransform),component); var r=g.GetComponent<RectTransform>();
        r.SetParent(overlay,false); r.anchorMin=r.anchorMax=new Vector2(.5f,.5f); r.pivot=new Vector2(.5f,.5f);
        r.anchoredPosition=pos; r.sizeDelta=size; return r;
    }
    Image ImageAt(string name,Vector2 pos,Vector2 size,Color color,bool round) {
        var r=RectAt(name,pos,size,typeof(Image)); var im=r.GetComponent<Image>();
        if(round && rounded) { im.sprite=rounded; im.type=Image.Type.Sliced; }
        im.color=color; im.raycastTarget=false; return im;
    }
    void TextAt(string name,string value,Vector2 pos,Vector2 size,float points,Color color,bool bold) {
        var r=RectAt(name,pos,size,typeof(TextMeshProUGUI)); var t=r.GetComponent<TextMeshProUGUI>();
        if(font) t.font=font;
        t.richText=true; t.text=value; t.color=color; t.fontSize=points; t.enableAutoSizing=true; t.fontSizeMin=points*.82f; t.fontSizeMax=points;
        t.alignment=TextAlignmentOptions.Center; t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal; t.raycastTarget=false;
        t.lineSpacing=7;
    }
    public void Clear() {
        if(menuControls) { menuControls.text=originalControls; menuControls.richText=originalRichText; }
        menuControls=null; originalControls=null;
        if(layer) { layer.SetActive(false); Destroy(layer); }
        highlights.Clear();
        layer=null; root=null; overlay=null;
    }
    void OnDisable() { Clear(); }
    void OnDestroy() { Clear(); }
}
