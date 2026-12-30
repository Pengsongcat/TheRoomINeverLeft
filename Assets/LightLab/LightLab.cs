using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Linq;
namespace TRINL.Lighting
{
 public sealed class LightLab : MonoBehaviour
 {
    public MeshRenderer floor;
    public Shader poolShader, layerShader;
    public MeshFilter[] objects;
    public float height=1.6f, diameter=2.5f, tilt=28, softness=.8f;
    public bool marker=true;
    readonly string[] labels={"Fence","Handrail","Tree"};
    readonly string[] modes={"Surrounding","Leading","Searching"};
    public static readonly Vector3[] Origins={new(8.85f,.08f,13.75f),new(-.87f,.19f,3),new(-2.95f,.08f,8.35f)};
    public static readonly Vector2[] Starts={new(-.36f,-.41f),new(-1.1506496f,1.3841985f),new(-.36f,-.47f)};
    Vector2 pos;
    float yaw;
    int site;
    const int N=512;
    const float Width=10;
    Material mat,layer;
    Camera cam;
    Mesh[] meshes;
    RenderTexture slice,total;
    Vector3 previous;

    bool controls=true;
    Vector2 scroll;
    // The procedural rods have a cap only at their far end. Close the near ends for integration.
    public static Mesh Closed(Mesh mesh){
        var v=mesh.vertices;
        var faces=mesh.triangles.ToList();
        for(int i=0;i+8<v.Length;){
            if(v[i+2]==v[i+8] && v[i+5]==v[i+7] && v[i+6]!=v[i]){
                int j=i;
                while(j+8<v.Length && v[j+6]==v[i+6] && v[j+2]==v[j+8] && v[j+5]==v[j+7])j+=9;
                if(j-i>=27 && v[j-8]==v[i]){
                    for(int q=i+9;q<j-9;q+=9)faces.AddRange(new[]{i,q+1,q});
                    i=j;continue;
                }
            }
            i+=3;
        }
        var result=Object.Instantiate(mesh); result.triangles=faces.ToArray();return result;
    }
    void OnEnable(){
        cam=GetComponent<Camera>();
        mat=new Material(poolShader);floor.sharedMaterial=mat;
        layer=new Material(layerShader);
        meshes=objects.Select(o=>Closed(o.sharedMesh)).ToArray();
        slice=new RenderTexture(N,N,0,RenderTextureFormat.RFloat){useMipMap=true,autoGenerateMips=false,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
        total=new RenderTexture(N,N,0,RenderTextureFormat.RFloat);
        slice.Create();total.Create();mat.SetTexture("_Density",total);
        Site(1);
    }
    public void Site(int i){
        site=i;pos=Starts[i];yaw=i==1?38.036f:0;
        floor.transform.position=Origins[i];previous=Vector3.positiveInfinity;
    }
    public void Preset(int i){
        if(i==3){height=1.6f;diameter=2.5f;tilt=28;softness=.8f;return;}
        tilt=i==0?0:i==1?20:40;
        diameter=i==0?1.5f:i==1?1.5f:1.15f;
        height=1.1f;softness=.44f;
    }
    void Update(){
        var k=Keyboard.current;
        if(k==null)return;
        if(k.hKey.wasPressedThisFrame)controls=!controls;
        if(k.rKey.wasPressedThisFrame)Site(site);
        if(k.digit1Key.wasPressedThisFrame)Site(0);
        if(k.digit2Key.wasPressedThisFrame)Site(1);
        if(k.digit3Key.wasPressedThisFrame)Site(2);
        float Axis(Key a,Key b)=>(k[a].isPressed?1:0)-(k[b].isPressed?1:0);
        float dt=Mathf.Min(.05f,Time.deltaTime);
        yaw+=dt*88*(Axis(Key.E,Key.Q)+Axis(Key.RightArrow,Key.LeftArrow));
        var m=Mouse.current;
        if(m!=null && m.rightButton.isPressed)yaw+=m.delta.x.ReadValue()*.25f;
        Vector2 f=Heading;
        pos+=dt*1.15f*Vector2.ClampMagnitude(f*(Axis(Key.W,Key.S)+Axis(Key.UpArrow,Key.DownArrow))+new Vector2(f.y,-f.x)*Axis(Key.D,Key.A),1);
        pos=Vector2.ClampMagnitude(pos,1.8f);
    }
    Vector2 Heading=>new(Mathf.Sin(yaw*Mathf.Deg2Rad),Mathf.Cos(yaw*Mathf.Deg2Rad));
    float TiltRad=>tilt*Mathf.Deg2Rad;
    float HalfCone=>Mathf.Atan(.5f*diameter/height);
    void LateUpdate()=>Refresh();
    public void Refresh(){
        Vector3 foot=Origins[site]+new Vector3(pos.x,0,pos.y);
        Vector3 lamp=foot+height*Vector3.up;
        float aspect=cam.aspect;
        float margin=controls?Mathf.Min(.43f,335f/Screen.width):0;
        cam.orthographicSize=3.28f/Mathf.Min(1,aspect*(1-margin));
        cam.transform.position=foot+Vector3.up*8+Vector3.right*(margin*aspect*cam.orthographicSize);
        mat.SetVector("_Pool",new Vector4(Mathf.Sin(TiltRad),.5f*diameter/height,softness,height));
        mat.SetVector("_Dir",new Vector4(Heading.x,Heading.y,marker?1:0,Mathf.Cos(TiltRad)));
        if(previous==lamp)return;
        previous=lamp;
        Vector4 box=new(foot.x,foot.y,foot.z,Width);
        mat.SetVector("_Box",box);layer.SetVector("_Box",box);
        layer.SetVector("_Source",new Vector4(lamp.x,lamp.y,lamp.z,0));
        var saved=RenderTexture.active;
        RenderTexture.active=total;GL.Clear(false,true,Color.clear);
        const int count=16;
        for(int k=0;k<count;k++){
            float lo=height*Mathf.Pow(k/(float)count,1.6f),hi=height*Mathf.Pow((k+1f)/count,1.6f);
            layer.SetFloat("_Bottom",lo);layer.SetFloat("_Step",hi-lo);
            RenderTexture.active=slice;GL.Clear(false,true,Color.clear);
            layer.SetPass(0);Graphics.DrawMeshNow(meshes[site],objects[site].transform.localToWorldMatrix);
            slice.GenerateMips();
            float radius=(.004f+.226f*(lo+hi)*.5f)/Width;
            layer.SetFloat("_Radius",radius);layer.SetFloat("_Mip",Mathf.Max(0,Mathf.Log(radius*N,2)));
            Graphics.Blit(slice,total,layer,1);
        }
        RenderTexture.active=saved;
    }
    void OnGUI(){
        if(!controls)return;
        float scale=Mathf.Min(1,Screen.width*.43f/335);
        var old=GUI.matrix;
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUILayout.BeginArea(new Rect(Screen.width/scale-330,8,322,Screen.height/scale-16),GUI.skin.box);
        scroll=GUILayout.BeginScrollView(scroll);
        GUILayout.Label("<b>COUNTRYSIDE    /    C4 ATMOSPHERIC</b>");
        var i=GUILayout.Toolbar(site,labels);if(i!=site)Site(i);
        GUILayout.Space(12);GUILayout.Label("Starting presets");
        if(GUILayout.Button("Saved light   /   28°"))Preset(3);
        GUILayout.BeginHorizontal();
        for(int j=0;j<3;j++)if(GUILayout.Button(modes[j]))Preset(j);
        GUILayout.EndHorizontal();
        float Slider(string title,float v,float low,float high,string unit){
            GUILayout.Space(10);GUILayout.Label(title+"      "+v.ToString("0.00")+unit);
            return GUILayout.HorizontalSlider(v,low,high);
        }
        height=Slider("Lamp height",height,.3f,1.6f," m");
        tilt=Slider("Tilt from vertical",tilt,0,50,"°");
        diameter=Slider("Diameter at 0°",diameter,.6f,2.5f," m");
        softness=Slider("Edge fade",softness,.03f,1,"");
        GUILayout.Space(10);
        float near=height*Mathf.Tan(TiltRad-HalfCone);
        float far=TiltRad+HalfCone>=Mathf.PI*.5f ? 3.2f : Mathf.Min(3.2f,height*Mathf.Tan(TiltRad+HalfCone));
        GUILayout.Label($"Forward reach    {far:F2} m"+(far>=3.2f?"  (limited)":""));
        GUILayout.Label(near>0?$"Gap ahead of feet    {near:F2} m":$"Behind feet    {-near:F2} m");
        GUILayout.Label("Beam fades out from 2.6 to 3.2 m.");
        marker=GUILayout.Toggle(marker," Show feet and heading");
        if(GUILayout.Button("Reset position   R"))Site(site);
        GUILayout.Space(12);
        GUILayout.Label("WASD   Move      Q / E   Turn\nRight drag   Turn      1–3   Location\nH   Show or hide panel");
        GUILayout.EndScrollView();GUILayout.EndArea();GUI.matrix=old;
    }
    void OnDisable(){
        if(slice)slice.Release();if(total)total.Release();
        if(Application.isPlaying){
            Destroy(slice);Destroy(total);Destroy(layer);Destroy(mat);
            if(meshes!=null)foreach(var mesh in meshes)Destroy(mesh);
        }
    }
 }
}
