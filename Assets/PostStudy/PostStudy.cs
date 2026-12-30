using UnityEngine;
using UnityEngine.InputSystem;

namespace TRINL.Lighting {
[RequireComponent(typeof(Camera))]
public sealed class PostStudy : MonoBehaviour {
    public Transform post;
    public MeshRenderer floor;
    public Shader projectionShader;
    public bool visitor, guides=true, grid;
    [Range(.9f,1.8f)] public float height=1.1f;
    [Range(.22f,2.6f)] public float distance=.5f;
    [Range(-180,180)] public float orbit;
    [Range(-.5f,.5f)] public float offset=.12f;
    [Range(-85,85)] public float aim;
    [Range(0,75)] public float tilt=52;
    [Range(20,95)] public float cone=64;
    [Range(.5f,15)] public float power=6;
    [Range(.15f,.65f)] public float hotspot=.36f;
    [Range(0,.24f)] public float spill=.065f;
    [Range(-80,89)] public float gaze=57;
    [Range(20,90)] public float fieldOfView=68;
    [Range(0,1)] public float flatten;
    static readonly int[] LensPresets={68,45,25};
    public const float Eye=1.6f;
    public bool controls=true;
    Camera cam;
    Material mat,original;
    Vector2 scroll;
    // Both cameras observe this same pose on the floor.
    Vector3 walkPosition;
    float yaw, lampBias;
    bool viewKeyHeld;
    public float ShadowLength {get; private set;}

    void OnEnable(){
        cam=GetComponent<Camera>();
        SetStartingPose();
        original=floor.sharedMaterial;
        floor.sharedMaterial=mat=new Material(projectionShader);
    }
    void OnDisable(){
        if(floor)floor.sharedMaterial=original;
        if(mat)Destroy(mat);
    }
    public void ResetStudy(){
        fieldOfView=68; flatten=0;
        distance=.5f; orbit=aim=0; offset=.12f; height=1.1f;
        tilt=52; cone=64; power=6; hotspot=.36f; spill=.065f; gaze=57; grid=false; guides=true;
        SetStartingPose();
    }
    void LowAngle(){
        ResetStudy(); visitor=true; height=.9f; distance=1.24f;
        orbit=49; aim=-2; tilt=64; cone=58; gaze=47;
        SetStartingPose();
    }
    void LongReach(){
        ResetStudy();
        visitor=false; guides=false; height=.9f; orbit=-28;
        tilt=75; cone=45; spill=0; gaze=-7;
        // Infer separation from the captured centre-line length and face the post.
        float separation=16.44f*(height-post.localScale.y)/post.localScale.y;
        distance=Mathf.Sqrt(separation*separation-offset*offset);
        SetStartingPose();
    }
    void Update(){
        var k=Keyboard.current;
        if(k==null)return;
        if(k.digit4Key.wasPressedThisFrame)LowAngle();
        if(k.digit5Key.wasPressedThisFrame)LongReach();
        bool viewKey=k.vKey.isPressed;
        if(viewKey && !viewKeyHeld)visitor=!visitor;
        viewKeyHeld=viewKey;
        if(k.hKey.wasPressedThisFrame)controls=!controls;
        if(k.mKey.wasPressedThisFrame)grid=!grid;
        if(k.rKey.wasPressedThisFrame)ResetStudy();
        if(k.digit1Key.wasPressedThisFrame)height=1.6f;
        if(k.digit2Key.wasPressedThisFrame)height=1.1f;
        if(k.digit3Key.wasPressedThisFrame)height=.9f;
        float Axis(Key plus,Key minus)=>(k[plus].isPressed?1:0)-(k[minus].isPressed?1:0);
        float dt=Mathf.Min(Time.deltaTime,.05f);
        Vector2 move=new(Axis(Key.D,Key.A),Axis(Key.W,Key.S));
        float turn=Axis(Key.E,Key.Q);
        float look=Axis(Key.DownArrow,Key.UpArrow);
        yaw=Mathf.DeltaAngle(0,yaw+turn*90*dt);
        gaze=Mathf.Clamp(gaze+look*65*dt,-80,89);
        Vector2 step=Vector2.ClampMagnitude(move,1)*(1.35f*dt);
        walkPosition+=Quaternion.Euler(0,yaw,0)*new Vector3(step.x,0,step.y);
        Bounds bounds=floor.bounds;
        walkPosition.x=Mathf.Clamp(walkPosition.x,bounds.min.x+1,bounds.max.x-1);
        walkPosition.z=Mathf.Clamp(walkPosition.z,bounds.min.z+1,bounds.max.z-1);
        offset=Mathf.Clamp(offset+dt*.55f*Axis(Key.RightArrow,Key.LeftArrow),-.5f,.5f);
    }
    Vector3 BasePoint=>post.position-Vector3.up*post.localScale.y*.5f;
    void SetStartingPose(){
        yaw=-orbit;
        walkPosition=BasePoint-Quaternion.Euler(0,yaw,0)*Vector3.forward*distance;
        // Carry the initial lamp alignment with the visitor, without tracking the post.
        lampBias=-Mathf.Atan2(offset,distance)*Mathf.Rad2Deg;
    }
    void LateUpdate()=>Refresh();
    public void Refresh(){
        Vector3 face=Quaternion.Euler(0,yaw,0)*Vector3.forward;
        Vector3 basePoint=BasePoint;
        Vector3 feet=walkPosition;
        Vector3 source=feet+Vector3.Cross(Vector3.up,face)*offset;
        float separation=Vector3.Distance(source,basePoint);
        Vector3 heading=Quaternion.AngleAxis(aim+lampBias,Vector3.up)*face;
        float rad=tilt*Mathf.Deg2Rad;
        Vector3 beam=heading*Mathf.Sin(rad)-Vector3.up*Mathf.Cos(rad);
        Vector3 lamp=source+Vector3.up*height;
        float postH=post.localScale.y;
        ShadowLength=separation*postH/(height-postH);
        float half=cone*.5f*Mathf.Deg2Rad;
        float edge=1-Mathf.Cos(half);
        mat.SetVector("_Optics",new Vector4(edge/(1-Mathf.Cos(half*hotspot)),spill,power,0));
        mat.SetVector("_Lamp",lamp);mat.SetVector("_Beam",beam);
        mat.SetVector("_Feet",feet);mat.SetVector("_Base",basePoint);
        mat.SetVector("_Shape",new Vector4(post.localScale.x*.5f,post.localScale.z*.5f,postH,0));
        mat.SetVector("_View",new Vector4(edge,0,guides&&controls&&!visitor?1:0,grid?1:0));
        float margin=controls?Mathf.Min(.43f,338f/Screen.width):0;
        cam.rect=new Rect(0,0,1-margin,1);
        if(visitor){
            Quaternion rotation=Quaternion.Euler(gaze,yaw,0);
            Vector3 eye=feet+Vector3.up*Eye;
            Vector3 forward=rotation*Vector3.forward;
            // Match the scale at the floor under the centre ray. Near the horizon
            // use a finite reference depth. Looking upwards stays at eye level.
            float depth=Eye/Mathf.Max(.2f,-forward.y);
            float mix=flatten*Mathf.SmoothStep(0,1,-forward.y/.15f);
            float slope=Mathf.Tan(fieldOfView*Mathf.Deg2Rad*.5f);
            float remaining=1-mix;
            cam.orthographic=remaining<.01f;
            float retreat;
            if(cam.orthographic){
                cam.orthographicSize=depth*slope;
                retreat=floor.bounds.extents.magnitude+1f;
            }else{
                cam.fieldOfView=2*Mathf.Atan(slope*remaining)*Mathf.Rad2Deg;
                retreat=depth*mix/remaining;
            }
            cam.transform.SetPositionAndRotation(eye-forward*retreat,rotation);
        }else{
            cam.orthographic=true;
            cam.orthographicSize=Mathf.Max(4.2f,separation+1)/Mathf.Min(1,cam.aspect);
            cam.transform.SetPositionAndRotation(basePoint+Vector3.up*10,Quaternion.Euler(90,0,0));
        }
    }
    void OnGUI(){
        if(!controls)return;
        var old=GUI.matrix;
        float scale=Mathf.Min(1,Screen.width*.43f/338);
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUILayout.BeginArea(new Rect(Screen.width/scale-334,6,330,Screen.height/scale-12),GUI.skin.box);
        scroll=GUILayout.BeginScrollView(scroll);
        void Title(string label){GUILayout.Space(8);GUILayout.Label("<b>"+label+"</b>");}
        float Slide(string name,float v,float lo,float hi,string unit=" m"){
            GUILayout.Label(name+"     "+v.ToString(unit=="°"?"F0":"F2")+unit);
            return GUILayout.HorizontalSlider(v,lo,hi);
        }
        Title("BRIDGE POST     /     83 cm");
        visitor=GUILayout.Toolbar(visitor?1:0,new[]{"Overhead    V","Visitor    V"})==1;
        GUILayout.Label($"Geometric shadow     {ShadowLength:F2} m   ·   before fade");
        if(GUILayout.Button("Low angle   /   visitor view    4"))LowAngle();
        if(GUILayout.Button("Long reach   /   overhead    5"))LongReach();
        if(GUILayout.Button("Reset experiment    R"))ResetStudy();
        if(visitor){
            Title("Visitor camera");
            GUILayout.BeginHorizontal();
            foreach(int angle in LensPresets){
                if(GUILayout.Button(angle+"°"))fieldOfView=angle;
            }
            GUILayout.EndHorizontal();
            fieldOfView=Slide("Framing FOV",fieldOfView,20,90,"°");
            flatten=Slide("Flatten perspective",flatten,0,1,"");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Eye level"))flatten=0;
            if(GUILayout.Button("Orthographic"))flatten=1;
            GUILayout.EndHorizontal();
            GUILayout.Label(flatten==0?"Visitor eye height   1.60 m":
                gaze<9?"Look down to preview flattening":"Artistic preview   ·   simulated viewpoint");
        }
        Title("01     Move the light");
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("1   High"))height=1.6f;
        if(GUILayout.Button("2   Waist"))height=1.1f;
        if(GUILayout.Button("3   Low"))height=.9f;
        GUILayout.EndHorizontal();
        height=Slide("Lamp height",height,.9f,1.8f);
        GUILayout.Label("W S   Forward / back     A D   Strafe");
        GUILayout.Label($"Q E   Turn left / right     Heading {yaw:F0}°");
        gaze=Slide("Visitor gaze   ↑ ↓",gaze,-80,89,"°");
        offset=Slide("Hand offset   ← →",offset,-.5f,.5f);
        Title("02     Aim from the same position");
        aim=Slide("Lamp pan",aim,-85,85,"°");
        tilt=Slide("Tilt from vertical",tilt,0,75,"°");
        cone=Slide("Beam angle",cone,20,95,"°");
        Title("03     Flashlight profile");
        power=Slide("Brightness",power,.5f,15,"");
        hotspot=Slide("Hotspot width × beam",hotspot,.15f,.65f,"");
        spill=Slide("Peripheral spill",spill,0,.24f,"");
        if(!visitor)guides=GUILayout.Toggle(guides," Lamp (amber), feet (ring), post (square)");
        grid=GUILayout.Toggle(grid," 1 m floor grid    M");
        GUILayout.Label("H    Hide or restore controls and guides");
        GUILayout.EndScrollView();GUILayout.EndArea();GUI.matrix=old;
    }
}
}
