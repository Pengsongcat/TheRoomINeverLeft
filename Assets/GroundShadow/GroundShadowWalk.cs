using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System.Linq;
namespace TRINL.Lighting
{
 /// ShadowKitWalk with the PCSS shadow worked out once on the ground instead of per screen pixel.
 /// Shadows of far objects fade, and the sampling grain is smoothed away.
 public sealed class GroundShadowWalk : MonoBehaviour
 {
    public MeshRenderer floor;
    public Shader poolShader, layerShader, groundShader;
    public MeshFilter[] objects;
    public float height=1.6f, diameter=2.5f, tilt=28, softness=.8f;
    public bool marker=true;
    public bool visitor=false,metreGrid;
    [Range(.9f,2.1f)] public float eyeHeight=1.6f;
    [Range(44,88)] public float lookDown=59;
    const float EyeFov=68;
    bool EyeView=>visitor&&!reference;
    public bool pale,reference;
    public bool directional=false;
    public bool pcss=true;
    [Range(0,.5f)] public float lampRadius=.15f;
    [Range(0,1)] public float shadowStrength=1;
    [Range(0,15)] public float sunRadius=4;
    [Tooltip("Off shows the old per-pixel PCSS, for comparison.")] public bool onGround=true;
    [Range(0,8)] public float fadeStart=2;
    [Tooltip("Metres for a shadow to drop to about a third. 0 turns fading off."),Range(0,10)] public float fadeLength=3;
    [Range(0,.5f)] public float smoothing=.2f;
    Material ground;
    RenderTexture grainy,smooth;
    bool groundReady;
    (float,float,float,float,float) lastLook;
    bool lastPCSS;
    Vector2 lastMapShape;
    RenderTexture depth;
    [Range(0,360)] public float azimuth=120;
    [Range(.1f,3)] public float sunZoom=.7f;
    Light sun;
    float lastWidth,lastAzimuth;
    bool lastGlobal;
    public float zoom=1;
    public float elevation=25, diffusion=1, strength=1;
    public MeshFilter sample;
    readonly string[] labels={"Railing","Bridge","Tall tree","Bushy tree","Bush","Reeds","Pole","Wires (sun)","Grove"};
    readonly string[] modes={"Surrounding","Leading","Searching"};
    // X, Z and heading in degrees. Only the outer survey bounds limit movement.
    static readonly Vector3[] starts={
        new(1.7f,20,70),new(0,1.5f,0),new(8,-12.4f,180),
        new(-7,-7.6f,180),new(4.2f,-7.6f,0),new(-6.5f,1.2f,0),
        new(-14,3,0),new(-6,14,270),new(5.6f,-13.6f,221)};
    Vector2 pos;
    float yaw;
    int site;
    const int N=2048;
    public bool longReach=true;
    float Reach=>longReach?10f:3.2f;
    Vector3 lastCentre;
    Vector2 lastAxis;
    struct Part {
        public int mesh,sub;
        public Bounds bounds;
    }
    readonly List<Part> parts=new();
    Material mat,layer;
    Camera cam;
    Mesh[] meshes;
    bool[] sheets;
    readonly List<Part> nearby=new();
    RenderTexture slice,total;
    Vector3 previous;
    float lastDiffusion,lastElevation;
    bool lastReference,controls=true;
    Vector2 scroll;

    // Kit models stand on a flat floor, so their vertices only move to world space.
    static Mesh Flatten(MeshFilter item){
        var m=Instantiate(item.sharedMesh);
        m.name=item.name;
        var v=m.vertices;
        for(int j=0;j<v.Length;j++)v[j]=item.transform.TransformPoint(v[j]);
        m.vertices=v;m.RecalculateBounds();
        return m;
    }
    // Partition long strips once. Use the full triangle bounds even for geometry
    // spanning a cell boundary. The scene's source meshes remain untouched.
    void IndexParts(int id){
        Mesh m=meshes[id];
        // Small cells: PCSS skips any part whose bounds contain the lamp.
        if(m.bounds.size.x<3 && m.bounds.size.z<3){
            parts.Add(new Part{mesh=id,bounds=m.bounds});
            return;
        }
        var vertices=m.vertices;
        var indices=m.triangles;
        var tiles=new Dictionary<Vector3Int,List<int>>();
        for(int i=0;i<indices.Length;i+=3){
            Vector3 c=(vertices[indices[i]]+vertices[indices[i+1]]+vertices[indices[i+2]])/3;
            var cell=new Vector3Int(Mathf.FloorToInt(c.x/1.5f),Mathf.FloorToInt(c.y/1.5f),Mathf.FloorToInt(c.z/1.5f));
            if(!tiles.TryGetValue(cell,out var list))tiles[cell]=list=new List<int>();
            list.Add(indices[i]);list.Add(indices[i+1]);list.Add(indices[i+2]);
        }
        m.subMeshCount=tiles.Count;
        int sub=0;
        foreach(var list in tiles.Values){
            Bounds b=new Bounds(vertices[list[0]],Vector3.zero);
            foreach(int i in list)b.Encapsulate(vertices[i]);
            m.SetTriangles(list,sub,false);
            parts.Add(new Part{mesh=id,sub=sub++,bounds=b});
        }
    }

    // Bound the tilted cone on the floor in heading coordinates. Each interval
    // uses an upper bound on its lateral radius, including the circular range cap.
    void FitBeam(out float offset,out float span){
        float near=height*Mathf.Tan(TiltRad-HalfCone);
        float far=TiltRad+HalfCone>=Mathf.PI*.5f?Reach:Mathf.Min(Reach,height*Mathf.Tan(TiltRad+HalfCone));
        float sn=Mathf.Sin(TiltRad),cs=Mathf.Cos(TiltRad),slope=.5f*diameter/height;
        float halfWidth=0;
        for(int i=0;i<64;i++){
            float a=Mathf.Lerp(near,far,i/64f),b=Mathf.Lerp(near,far,(i+1)/64f);
            float radial=Mathf.Clamp(0,a,b);
            float transverse=Mathf.Clamp(height*sn/cs,a,b)*cs-height*sn;
            float radius=(height*cs+b*sn)*slope;
            float limit=Mathf.Min(Reach*Reach-radial*radial,radius*radius-transverse*transverse);
            halfWidth=Mathf.Max(halfWidth,Mathf.Sqrt(Mathf.Max(0,limit)));
        }
        offset=(near+far)*.5f;
        float pad=Mathf.Min(.95f,(.017f+.226f*height*.5f)*diffusion*2.6f);
        span=Mathf.Max(2*halfWidth,far-near)+2*pad;
    }

    // A blocker can lie between the source and the floor patch without
    // overlapping the patch itself. Test the swept volume along both beam axes.
    static bool InBeam(Bounds b,Vector3 lamp,Vector2 axis,float offset,float span){
        if(b.min.y>=lamp.y||b.max.y<=0)return false;
        Vector3 d=b.center-lamp,e=b.extents;
        float forward=d.x*axis.x+d.z*axis.y;
        float side=d.x*axis.y-d.z*axis.x;
        float extent=Mathf.Abs(axis.x)*e.x+Mathf.Abs(axis.y)*e.z;
        float lateral=Mathf.Abs(axis.y)*e.x+Mathf.Abs(axis.x)*e.z;
        float t0=Mathf.Clamp01(1-b.max.y/lamp.y),t1=Mathf.Clamp01(1-b.min.y/lamp.y);
        float near=offset-span*.5f,far=offset+span*.5f;
        return forward+extent>=Mathf.Min(near*t0,near*t1) &&
               forward-extent<=far*t1 && Mathf.Abs(side)<=lateral+span*.5f*t1;
    }

    public bool nativeSpot, nativeSoft;
    public float nativeIntensity=12;
    Material originalFloor,lit;
    Light spot;
    GameObject nativeRoot;
    ShadowCastingMode originalCasting;
    AmbientMode savedMode;
    Color savedAmbient;
    void SetNative(bool enabled){
        if(enabled && !spot){
            lit=new Material(originalFloor);
            lit.SetFloat("_Smoothness",0);
            lit.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            lit.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            lit.SetFloat("_Cull",(float)CullMode.Off);
            nativeRoot=new GameObject("URP shadow study");
            spot=new GameObject("URP spotlight").AddComponent<Light>();
            spot.transform.SetParent(nativeRoot.transform);
            spot.type=LightType.Spot;
            spot.range=10;
            spot.shadowNearPlane=.05f;
            spot.shadowBias=.12f;
            spot.shadowNormalBias=.1f;
            spot.GetUniversalAdditionalLightData().usePipelineSettings=false;
            foreach(var mesh in meshes){
                if(!mesh)continue;
                // Flattened vertices are already world-space. Keep transforms at identity.
                var caster=new GameObject(mesh.name);
                caster.transform.SetParent(nativeRoot.transform,true);
                caster.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=caster.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=Enumerable.Repeat(lit,mesh.subMeshCount).ToArray();
                renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            }
            nativeRoot.SetActive(false);
        }
        if(!spot || nativeRoot.activeSelf==enabled)return;
        nativeRoot.SetActive(enabled);
        if(enabled){
            savedMode=RenderSettings.ambientMode;
            savedAmbient=RenderSettings.ambientLight;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=Color.black;
            floor.shadowCastingMode=ShadowCastingMode.Off;
            floor.sharedMaterial=lit;
        }else{
            RenderSettings.ambientLight=savedAmbient;
            RenderSettings.ambientMode=savedMode;
            floor.shadowCastingMode=originalCasting;
            floor.sharedMaterial=mat;
        }
    }
    void ToggleNative(){
        nativeSpot=!nativeSpot;
        if(nativeSpot)directional=pale=reference=false;
    }
    void OnEnable(){
        originalFloor=floor.sharedMaterial;
        originalCasting=floor.shadowCastingMode;
        cam=GetComponent<Camera>();
        mat=new Material(poolShader);floor.sharedMaterial=mat;
        layer=new Material(layerShader);
        sheets=objects.Select(o=>o.name.Contains("blooms")).ToArray();
        // Keep source geometry in the landscape, but omit tiny ground marks
        // from the shared caster list for both PCSS and Atmospheric.
        meshes=new Mesh[objects.Length];
        parts.Clear();
        for(int j=0;j<meshes.Length;j++){
            if(objects[j].TryGetComponent<Renderer>(out var shown))shown.enabled=false;
            meshes[j]=Flatten(objects[j]);
            IndexParts(j);
        }
        slice=new RenderTexture(N,N,0,RenderTextureFormat.RFloat){useMipMap=true,autoGenerateMips=false,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
        total=new RenderTexture(N,N,0,RenderTextureFormat.RFloat){wrapMode=TextureWrapMode.Clamp};
        slice.Create();total.Create();mat.SetTexture("_Density",total);
        sun=new GameObject("Global directional light").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.shadows=LightShadows.None; // The C4 pass projects the caster meshes.
        depth=new RenderTexture(N,N,0,RenderTextureFormat.RFloat){
            name="Walk PCSS blocker depth",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        depth.Create();mat.SetTexture("_Blockers",depth);
        ground=new Material(groundShader);
        grainy=new RenderTexture(N,N,0,RenderTextureFormat.RGFloat){name="Ground shadow before smoothing",wrapMode=TextureWrapMode.Clamp};
        smooth=new RenderTexture(N,N,0,RenderTextureFormat.RHalf){name="Ground shadow",wrapMode=TextureWrapMode.Clamp};
        grainy.Create();smooth.Create();mat.SetTexture("_Ground",smooth);groundReady=false;
        if(longReach)Preset(4);
        Site(1);
    }
    public void Site(int i){
        site=i;var start=starts[i];pos=new Vector2(start.x,start.y);yaw=start.z;reference=false;
        previous=Vector3.positiveInfinity;
    }
    public void Preset(int i){
        longReach=i==4;
        if(longReach){
            height=.9f;tilt=75;diameter=2*height*Mathf.Tan(22.5f*Mathf.Deg2Rad);
            return;
        }
        if(i==3){height=1.6f;diameter=2.5f;tilt=28;softness=.8f;return;}
        tilt=i==0?0:i==1?20:40;
        diameter=i==0?1.5f:i==1?1.5f:1.15f;
        height=1.1f;softness=.44f;
    }
    void Update(){
        var k=Keyboard.current;
        if(k==null)return;
        if(k.vKey.wasPressedThisFrame){visitor=reference||!visitor;reference=false;}
        if(k.mKey.wasPressedThisFrame)metreGrid=!metreGrid;
        if(k.hKey.wasPressedThisFrame)controls=!controls;
        if(k.rKey.wasPressedThisFrame)Site(site);
        for(int j=0;j<starts.Length;j++)if(k[(Key)((int)Key.Digit1+j)].wasPressedThisFrame)Site(j);
        if(k.lKey.wasPressedThisFrame){reference=directional=pale=false;Preset(longReach?3:4);}
        if(k.uKey.wasPressedThisFrame)ToggleNative();
        if(k.tKey.wasPressedThisFrame)onGround=!onGround;
        if(k.bKey.wasPressedThisFrame){nativeSpot=false;reference=false;pcss=!pcss;}
        if(k.gKey.wasPressedThisFrame)nativeSpot=false;
        if(k.gKey.wasPressedThisFrame){reference=false;directional=!directional;}
        if(k.pKey.wasPressedThisFrame)nativeSpot=false;
        if(k.pKey.wasPressedThisFrame){reference=false;directional=false;pale=!pale;}
        if(reference)return;
        float Axis(Key a,Key b)=>(k[a].isPressed?1:0)-(k[b].isPressed?1:0);
        float dt=Mathf.Min(.05f,Time.deltaTime);
        yaw+=dt*88*(Axis(Key.E,Key.Q)+Axis(Key.RightArrow,Key.LeftArrow));
        var m=Mouse.current;
        if(m!=null && m.rightButton.isPressed){
            Vector2 delta=m.delta.ReadValue();
            yaw+=delta.x*.25f;
            if(EyeView)lookDown=Mathf.Clamp(lookDown-delta.y*.18f,44,88);
        }
        Vector2 f=Heading;
        pos+=dt*(k.leftShiftKey.isPressed?5f:1.15f)*Vector2.ClampMagnitude(f*(Axis(Key.W,Key.S)+Axis(Key.UpArrow,Key.DownArrow))+new Vector2(f.y,-f.x)*Axis(Key.D,Key.A),1);
        pos.x=Mathf.Clamp(pos.x,-30,30);pos.y=Mathf.Clamp(pos.y,-32,66);
    }
    Vector2 Heading=>new(Mathf.Sin(yaw*Mathf.Deg2Rad),Mathf.Cos(yaw*Mathf.Deg2Rad));
    float TiltRad=>tilt*Mathf.Deg2Rad;
    float HalfCone=>Mathf.Atan(.5f*diameter/height);
    // Enclose the floor trapezoid seen by the eye camera. The radius is
    // independent of yaw, so turning does not rescale the sun's shadow map.
    float EyePatch(float aspect,out float ahead){
        float pitch=lookDown*Mathf.Deg2Rad;
        float t=Mathf.Tan(EyeFov*.5f*Mathf.Deg2Rad);
        float sn=Mathf.Sin(pitch),cs=Mathf.Cos(pitch);
        float near=eyeHeight*(cs-sn*t)/(sn+cs*t);
        float far=eyeHeight*(cs+sn*t)/(sn-cs*t);
        float halfWidth=eyeHeight*t*aspect/(sn-cs*t);
        ahead=(near+far)*.5f;
        float halfDepth=(far-near)*.5f;
        return 2.5f*Mathf.Sqrt(halfWidth*halfWidth+halfDepth*halfDepth);
    }
    void LateUpdate()=>Refresh();
    // Runs only when the lamp, the sun or a shadow setting has changed.
    void DrawGround(bool global,float mapTan,float width){
        var saved=RenderTexture.active;
        ground.SetVector("_Aim",new Vector4(Mathf.Sin(TiltRad),Mathf.Cos(TiltRad),mapTan,height));
        ground.SetVector("_Light",new Vector4(lampRadius,.05f,global?1:0,Mathf.Tan(sunRadius*Mathf.Deg2Rad)));
        ground.SetVector("_Fade",new Vector4(fadeStart,fadeLength));
        ground.SetFloat("_Width",width);ground.SetFloat("_Smooth",smoothing);
        Graphics.Blit(depth,grainy,ground,0);
        Graphics.Blit(grainy,smooth,ground,1);
        RenderTexture.active=saved;
        groundReady=true;
    }
    public void Refresh(){
        bool global=directional&&!reference;
        sun.enabled=global;
        sun.transform.rotation=Quaternion.Euler(elevation,azimuth,0);
        Vector3 rays=sun.transform.forward;
        Vector3 drift=new Vector3(rays.x,0,rays.z)/Mathf.Max(.05f,-rays.y);
        Vector3 foot=reference?new Vector3(elevation<10?.84f:elevation<50?.18f:0,0,-2.3f):new Vector3(pos.x,0,pos.y);
        float width=reference?(elevation<10?3.1f:1.96f):7.6f;
        floor.transform.position=foot;
        bool farLamp=longReach&&!reference&&!global;
        Vector3 origin=foot;
        if(farLamp)origin+=new Vector3(Heading.y,0,-Heading.x)*.12f;
        Vector3 lamp=origin+height*Vector3.up;
        float margin=controls?Mathf.Min(.43f,335f/Screen.width):0;
        bool eye=EyeView;
        Rect viewport=new Rect(0,0,eye?1-margin:1,1);
        if(cam.rect!=viewport)cam.rect=viewport;
        cam.orthographic=!eye;
        float aspect=cam.aspect;
        Vector3 centre=origin;
        if(eye){
            cam.fieldOfView=EyeFov;
            cam.transform.SetPositionAndRotation(foot+Vector3.up*eyeHeight,Quaternion.Euler(lookDown,yaw,0));
            if(global){
                width=EyePatch(aspect,out float ahead);
                centre+=new Vector3(Heading.x,0,Heading.y)*ahead;
            }
        }else{
            float available=aspect*(1-margin);
            cam.orthographicSize=reference?Mathf.Max(.65f,(elevation<10?1.28f:.69f)/available):3.28f/(zoom*Mathf.Min(1,available));
            if(global){
                cam.orthographicSize=3.28f/(sunZoom*Mathf.Min(1,available));
                width=2.55f*cam.orthographicSize*Mathf.Max(1,available);
            }
            Vector3 lead=reference||global?Vector3.zero:new Vector3(Heading.x,0,Heading.y)*Mathf.Min(1,height*Mathf.Tan(TiltRad))*(zoom-1)/1.6f;
            if(farLamp&&!pale)lead=new Vector3(Heading.x,0,Heading.y)*1.95f;
            cam.transform.SetPositionAndRotation(foot+lead+Vector3.up*8+Vector3.right*(margin*aspect*cam.orthographicSize),Quaternion.Euler(90,0,0));
        }
        floor.transform.localScale=Vector3.one*Mathf.Max(5,width*.25f);
        SetNative(nativeSpot&&!global&&!reference);
        if(nativeSpot&&!global&&!reference){
            spot.transform.SetPositionAndRotation(lamp,Quaternion.Euler(90-tilt,yaw,0));
            spot.spotAngle=2*HalfCone*Mathf.Rad2Deg;
            spot.innerSpotAngle=spot.spotAngle*.36f;
            spot.intensity=nativeIntensity;
            spot.shadows=nativeSoft?LightShadows.Soft:LightShadows.Hard;
            return;
        }
        mat.SetFloat("_MetreGrid",metreGrid&&!reference?1:0);
        mat.SetVector("_Pool",new Vector4(Mathf.Sin(TiltRad),.5f*diameter/height,softness,height));
        mat.SetVector("_Dir",new Vector4(Heading.x,Heading.y,marker&&!eye&&controls?1:0,Mathf.Cos(TiltRad)));
        float slope=1/Mathf.Tan(elevation*Mathf.Deg2Rad);
        mat.SetVector("_Style",new Vector4(reference?2:global?3:pale?1:0,strength,Mathf.Sin(elevation*Mathf.Deg2Rad),reference?1:0));
        Vector2 axis=Vector2.up;
        float offset=0;
        bool fitted=!reference&&!global&&!pale;
        if(fitted){
            FitBeam(out offset,out width);
            axis=Heading;
            centre+=new Vector3(axis.x,0,axis.y)*offset;
        }
        if(global){
            float grid=width/N*32;
            centre.x=Mathf.Round(centre.x/grid)*grid;
            centre.z=Mathf.Round(centre.z/grid)*grid;
            lamp=centre;
        }
        mat.SetVector("_Feet",origin);
        mat.SetVector("_Visitor",foot);
        mat.SetFloat("_LongReach",farLamp?1:0);
        // Binaural FloorSpotLight uses a slightly wider depth cone for the penumbra.
        bool usePCSS=pcss&&!reference;
        float mapTan=Mathf.Tan(Mathf.Min(160,2*HalfCone*Mathf.Rad2Deg*1.15f+4)*.5f*Mathf.Deg2Rad);
        if(farLamp)mapTan=1.2f;
        var mapShape=global?Vector2.zero:new Vector2(mapTan,tilt);
        if(usePCSS&&!global)axis=Heading;
        mat.SetVector("_PCSS",new Vector4(usePCSS?1:0,lampRadius,shadowStrength,1f/N));
        mat.SetVector("_Optics",new Vector4(mapTan,Mathf.Tan(sunRadius*Mathf.Deg2Rad),.05f,20));
        mat.SetFloat("_OnGround",onGround?1:0);
        var look=(lampRadius,sunRadius,fadeStart,fadeLength,smoothing);
        if(look!=lastLook){groundReady=false;lastLook=look;}
        bool same=lastPCSS==usePCSS && lastMapShape==mapShape && lastAxis==axis && lastCentre==centre && previous==lamp && lastGlobal==global && lastWidth==width && lastAzimuth==azimuth && lastDiffusion==diffusion && lastReference==reference && lastElevation==elevation;
        if(same){if(usePCSS&&onGround&&!groundReady)DrawGround(global,mapTan,width);return;}
        lastPCSS=usePCSS;lastMapShape=mapShape;
        lastAxis=axis;lastCentre=centre;
        lastWidth=width;lastAzimuth=azimuth;lastGlobal=global;
        lastDiffusion=diffusion;lastElevation=elevation;lastReference=reference;
        nearby.Clear();
        foreach(var part in parts){
            var b=part.bounds;
            if(global){
                // Include offscreen trees and houses whose shadows reach the view.
                Vector3 driftOffset=drift*b.max.y;
                b.Encapsulate(b.max+driftOffset);
                b.Encapsulate(part.bounds.min+driftOffset);
                if(b.max.x>=centre.x-width*.5f && b.min.x<=centre.x+width*.5f &&
                   b.max.z>=centre.z-width*.5f && b.min.z<=centre.z+width*.5f)nearby.Add(part);
            }else if(reference?objects[part.mesh]==sample:InBeam(b,lamp,axis,offset,width))nearby.Add(part);
        }
        previous=lamp;
        Vector4 box=new(centre.x,centre.y,centre.z,width);
        Vector4 frame=new(axis.y,-axis.x,axis.x,axis.y);
        mat.SetVector("_Frame",frame);layer.SetVector("_Frame",frame);
        mat.SetVector("_Box",box);layer.SetVector("_Box",box);
        layer.SetVector("_Source",global?new Vector4(drift.x,-rays.y,drift.z,1):reference?new Vector4(slope,0,0,1):new Vector4(lamp.x,lamp.y,lamp.z,0));
        var saved=RenderTexture.active;
        if(usePCSS){
            layer.SetVector("_Aim",new Vector4(Mathf.Sin(TiltRad),Mathf.Cos(TiltRad),mapTan,.05f));
            RenderTexture.active=depth;
            GL.Clear(false,true,new Color(32,0,0,1));
            layer.SetPass(4);
            foreach(var part in nearby){
                if(!global && part.bounds.Contains(lamp))continue;
                Graphics.DrawMeshNow(meshes[part.mesh],Matrix4x4.identity,part.sub);
            }
            RenderTexture.active=saved;
            groundReady=false;
            if(onGround)DrawGround(global,mapTan,width);
            return;
        }
        RenderTexture.active=total;GL.Clear(false,true,Color.clear);
        int count=reference?22:global?20:14;
        float Level(int k)=>global?.019f*(Mathf.Pow(1.42f,k)-1):height*Mathf.Pow(k/(float)count,1.6f);
        float top=0;
        foreach(var part in nearby)top=Mathf.Max(top,part.bounds.max.y);
        for(int k=0;k<count;k++){
            float lo=reference?k*.01f:Level(k);
            float hi=reference?lo+.01f:Level(k+1);
            if(lo>=top)break;
            layer.SetFloat("_Bottom",lo);layer.SetFloat("_Step",hi-lo);
            RenderTexture.active=slice;GL.Clear(false,true,Color.clear);
            foreach(var part in nearby){
                int j=part.mesh;
                if(part.bounds.max.y<lo || (sheets[j] && part.bounds.min.y>hi))continue;
                layer.SetFloat("_Sheet",sheets[j]?1:0);
                layer.SetPass(0);
                Graphics.DrawMeshNow(meshes[j],Matrix4x4.identity,part.sub);
            }
            slice.GenerateMips();
            float radius=(reference?.004f:.017f)+.226f*(lo+hi)*.5f;
            radius*=diffusion/width;
            // Resolve visibility at full resolution. Only the diffusion pass
            // works at a lower resolution when its kernel spans several pixels.
            int mip=Mathf.Clamp(Mathf.FloorToInt(Mathf.Log(radius*N,2)),0,6);
            int size=N>>Mathf.Max(0,mip-1);
            var horizontal=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.RFloat);
            horizontal.filterMode=FilterMode.Bilinear;
            horizontal.wrapMode=TextureWrapMode.Clamp;
            var soft=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.RFloat);
            soft.filterMode=FilterMode.Bilinear;
            layer.SetFloat("_Radius",radius);
            layer.SetFloat("_Mip",Mathf.Clamp(Mathf.Log(radius*N,2),0,7));
            Graphics.Blit(slice,horizontal,layer,1);
            Graphics.Blit(horizontal,soft,layer,2);
            Graphics.Blit(soft,total,layer,3);
            RenderTexture.ReleaseTemporary(horizontal);
            RenderTexture.ReleaseTemporary(soft);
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
        GUILayout.Label("<b>SHADOW KIT    /    ON THE GROUND</b>");
        if(GUILayout.Button(nativeSpot?"Return to custom shadows    U":"Try native URP spotlight    U"))ToggleNative();
        if(nativeSpot){
            nativeSoft=GUILayout.Toolbar(nativeSoft?1:0,new[]{"URP hard","URP soft"})==1;
            nativeIntensity=Slider("Light intensity",nativeIntensity,1,40,"");
        }else if(!reference){
            pcss=GUILayout.Toolbar(pcss?0:1,new[]{"PCSS    B","C4 Atmospheric"})==0;
            if(pcss){
                if(directional)sunRadius=Slider("Sun angular radius",sunRadius,0,15,"°");
                else lampRadius=Slider("Lamp radius",lampRadius,0,.5f," m");
                shadowStrength=Slider("Shadow strength",shadowStrength,0,1,"");
                onGround=GUILayout.Toolbar(onGround?0:1,new[]{"On ground    T","Old, per pixel"})==0;
                if(onGround){
                    if(!directional){
                        fadeStart=Slider("Fade starts at",fadeStart,0,8," m");
                        fadeLength=Slider(fadeLength>0?"Fade length":"Fade off",fadeLength,0,10," m");
                    }
                    smoothing=Slider("Smoothing",smoothing,0,.5f,"");
                }
            }
        }
        if(!reference&&!directional){
            if(GUILayout.Button(longReach?"Long Reach  →  Saved lamp    L":"Saved / custom  →  Long Reach    L")){
                pale=false;Preset(longReach?3:4);
            }
        }
        if(!reference){
            visitor=GUILayout.Toolbar(visitor?0:1,new[]{"Visitor    V","Overhead    V"})==0;
            if(visitor){
                eyeHeight=Slider("Eye height",eyeHeight,.9f,2.1f," m");
                lookDown=Slider("Look down",lookDown,44,88,"°");
                GUILayout.Label("Right drag to turn and look up or down");
            }
            if(!nativeSpot)metreGrid=GUILayout.Toggle(metreGrid," 1 m floor grid    M");
        }
        GUILayout.Label($"X {pos.x:F1} m    Z {pos.y:F1} m     Heading {Mathf.Repeat(yaw,360):F0}°");
        for(int row=0;row<3;row++){
            GUILayout.BeginHorizontal();
            for(int col=0;col<3;col++){
                int j=row*3+col;
                if(GUILayout.Button($"{j+1}  {labels[j]}",GUILayout.Width(95)))Site(j);
            }
            GUILayout.EndHorizontal();
        }
        if(nativeSpot)GUILayout.Label("URP Lit floor   ·   10 m spotlight");
        else if(pcss&&!reference)GUILayout.Label($"PCSS    {N}²    {nearby.Count} of {parts.Count} groups");
        else GUILayout.Label($"Shadow detail   {lastWidth*1000/N:F1} mm / pixel    {nearby.Count} of {parts.Count} groups");
        GUILayout.Label("WASD walk    Shift faster    Q / E turn    H hide");
        if(nativeSpot){
            if(!visitor)zoom=Slider("View zoom",zoom,1,2.6f,"×");
            GUILayout.EndScrollView();GUILayout.EndArea();GUI.matrix=old;return;
        }
        if(!reference)directional=GUILayout.Toolbar(directional?0:1,new[]{"Global sun    G","Flashlight    G"})==0;
        if(reference||directional){
            elevation=Slider("Elevation above horizon",elevation,6,89,"°");
            GUILayout.BeginHorizontal();
            foreach(int deg in new[]{75,25,6})if(GUILayout.Button(deg+"°"))elevation=deg;
            GUILayout.EndHorizontal();
            if(!reference){
                azimuth=Slider("Shadow direction",azimuth,0,360,"°");
                if(!visitor)sunZoom=Slider("View zoom",sunZoom,.1f,3,"×");
                if(!visitor)marker=GUILayout.Toggle(marker," Show feet and heading");
            }
        }else pale=GUILayout.Toggle(pale," Pale floor    P");
        if(!visitor&&!directional&&!reference)zoom=Slider("View zoom",zoom,1,2.6f,"×");
        if(reference||!pcss){
        diffusion=Slider("Diffusion",diffusion,.3f,2.5f,"×");
        strength=Slider("Shadow density",strength,.1f,2.5f,"×");
        if(GUILayout.Button("Reset shadow style"))strength=diffusion=1;
        }
        if(reference||directional){GUILayout.EndScrollView();GUILayout.EndArea();GUI.matrix=old;return;}
        GUILayout.Space(12);GUILayout.Label("Starting presets");
        if(GUILayout.Button("Saved light   /   28°"))Preset(3);
        GUILayout.BeginHorizontal();
        for(int j=0;j<3;j++)if(GUILayout.Button(modes[j]))Preset(j);
        GUILayout.EndHorizontal();
        float Slider(string title,float v,float low,float high,string unit){
            GUILayout.Space(10);GUILayout.Label(title+"      "+v.ToString("0.00")+unit);
            return GUILayout.HorizontalSlider(v,low,high);
        }
        if(longReach){
            GUILayout.Label("Long Reach    0.90 m    75° tilt    45° beam");
            GUILayout.Label("Brightness 6    No spill    Natural fade");
        }else{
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
        }
        if(!visitor)marker=GUILayout.Toggle(marker," Show feet and heading");
        if(GUILayout.Button("Reset position   R"))Site(site);
        GUILayout.Space(12);
        GUILayout.Label("WASD   Move      Q / E   Turn\nRight drag   Turn      1–9   Location\nH   Show or hide panel");
        GUILayout.EndScrollView();GUILayout.EndArea();GUI.matrix=old;
    }
    void OnDisable(){
        SetNative(false);
        if(floor)floor.sharedMaterial=originalFloor;
        foreach(var item in objects)if(item&&item.TryGetComponent<Renderer>(out var shown))shown.enabled=true;
        if(Application.isPlaying){
            if(nativeRoot)Destroy(nativeRoot);
            if(lit)Destroy(lit);
        }
        if(depth)depth.Release();
        if(grainy)grainy.Release();if(smooth)smooth.Release();
        if(slice)slice.Release();if(total)total.Release();
        if(Application.isPlaying){
            if(sun)Destroy(sun.gameObject);
            Destroy(depth);Destroy(grainy);Destroy(smooth);Destroy(ground);Destroy(slice);Destroy(total);Destroy(layer);Destroy(mat);
            if(meshes!=null)foreach(var mesh in meshes)Destroy(mesh);
        }
    }
 }
}
