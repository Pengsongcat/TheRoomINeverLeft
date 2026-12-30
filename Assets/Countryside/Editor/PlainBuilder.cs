using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;
using static UnityEngine.Mathf;
using R = UnityEngine.Random;

namespace TRINL.Countryside
{
 public static class PlainBuilder
 {
    const string Root="Assets/Countryside/";
    const string Path=Root+"Countryside.unity";
    static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
    static float F(float min,float max)=>R.Range(min,max);
    static Color Grey(float g)=>new Color(g,g,g*.996f);
    static Color Ink=>Grey(F(.012f,.038f));
    static Transform group;
    static void Group(string name)=>group=new GameObject(name).transform;
    static Material solid,land,water;
    static Material Mat(string name,int mode)
    {
        string path=Root+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("TRINL/Countryside/Overcast"));AssetDatabase.CreateAsset(m,path);}
        m.SetFloat("_Mode",mode);m.SetFloat("_Mist",23);
        EditorUtility.SetDirty(m);
        return m;
    }
    static List<Vector3> points=new();
    static List<Color> colors=new();
    static List<int> indices=new();
    static void Tri(Vector3 a,Vector3 b,Vector3 c,Color col){
        int i=points.Count;points.Add(a);points.Add(b);points.Add(c);
        for(int j=0;j<3;j++){indices.Add(i+j);colors.Add(col);}
    }
    static void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color col){
        Tri(a,b,c,col);Tri(a,c,d,col);
    }
    static void Beam(Vector3 a,Vector3 b,float width,float depth,Color col){
        var axis=(b-a).normalized;
        var u=Vector3.Cross(axis,Abs(axis.y)>.99f?Z:Y).normalized;
        var v=Vector3.Cross(axis,u)*depth*.5f;u*=width*.5f;
        Face(a-u-v,a-u+v,a+u+v,a+u-v,col);
        Face(b-u-v,b+u-v,b+u+v,b-u+v,col);
        for(int i=0;i<4;i++){
            var p=u+v;var q=v-u;
            Face(a+p,a+q,b+q,b+p,col);
            var t=u;u=v;v=-t;
        }
    }
    static void Box(Vector3 mid,float w,float h,float d,Color col)=>Beam(mid-Z*d*.5f,mid+Z*d*.5f,w,h,col);
    static void Rod(Vector3 a,Vector3 b,float r,float end,Color col,int sides=5){
        var axis=(b-a).normalized;
        var u=Vector3.Cross(axis,Abs(axis.y)>.95f?Z:Y).normalized;
        var v=Vector3.Cross(axis,u);
        Vector3 at(int j)=>u*Cos(j*2*PI/sides)+v*Sin(j*2*PI/sides);
        for(int i=0;i<sides;i++){
            var p=at(i);var q=at(i+1);
            Face(a+p*r,a+q*r,b+q*end,b+p*end,col);
            Tri(b,b+p*end,b+q*end,col);
        }
    }
    static Transform Save(string name,Vector3 pivot,Material mat=null){
        string file=Root+"Meshes/"+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(file);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,file);}
        mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;
        for(int i=0;i<points.Count;i++)points[i]-=pivot;
        mesh.SetVertices(points);mesh.SetColors(colors.ConvertAll(c=>(Color32)c));mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        obj.transform.SetParent(group);obj.transform.position=pivot;
        obj.GetComponent<MeshFilter>().sharedMesh=mesh;
        obj.GetComponent<MeshRenderer>().sharedMaterial=mat?mat:solid;
        points.Clear();indices.Clear();colors.Clear();return obj.transform;
    }
    static float Bank(float x,int side)=>4+side*(3.6f+.34f*Sin(x*1.14f)+.13f*Cos(2.5f*x))+1.18f*Sin(x*.32f);
    static float H(float x,float z){
        float far=SmoothStep(0,1,Clamp01((z-10)/18));
        return SmoothStep(0,1,Clamp01((Abs(x)-1)/6))*(.18f*Sin(.35f*x+.14f*z)+.11f*Sin(.64f*z)+.09f)
            +far*(1.7f*Sin(.127f*x+.17f*z)+.7f*Sin(x*.25f)+1.25f);
    }
    static Vector3 Ground(float x,float z)=>new(x,H(x,z),z);
    static void Landscape(){
        Group("01   Plain and stream");
        foreach(int s in new[]{-1,1}){
            Vector3 Point(int i,int j){
                float x=i*.5f;
                float z=Bank(x,s)+s*(j<0?-.48f:j*.5f);
                return j<0?new Vector3(x,-.67f,z):Ground(x,z);
            }
            for(int i=-130;i<130;i++)for(int j=-1;j<125;j++){
                var a=Point(i,j);var b=Point(i+1,j);var c=Point(i+1,j+1);var d=Point(i,j+1);
                var color=Grey(j<0?F(.42f,.69f):.843f);
                if(s==1)Face(a,d,c,b,color);else Face(a,b,c,d,color);
            }
            Save(s<0?"Near bank":"Far bank",Vector3.zero,land);
        }
        Face(new(-65,-.35f,-3),new(-65,-.35f,12),new(65,-.35f,12),new(65,-.35f,-3),new Color(.71f,.76f,.77f));
        Save("Water",new(0,-.35f,4),water);
        for(int i=0;i<424;i++){
            float x=F(-26,26),z=F(.2f,8);
            Beam(new(x,-.343f,z),new(x+F(.05f,.78f),-.343f,z),F(.008f,.034f),.002f,Grey(F(.54f,1)));
        }
        Save("Current",new(0,-.343f,4));
        for(int i=0;i<385;i++){
            float x=F(-18,18);if(Abs(x)<1.32f)continue;
            int s=R.value<.5f?1:-1;
            var p=Ground(x,Bank(x,s)+s*F(-.3f,.23f))-Y*.092f;
            Box(p,F(.04f,.29f),F(.09f,.24f),F(.07f,.27f),Grey(F(.08f,.67f)));
        }
        Save("River stones",Z*4);
        for(int i=0;i<270;i++){
            float z=F(-20,25);if(z>-.1f && z<9.2f)continue;
            float x=(R.value>.5f?1:-1)*F(.96f,1.36f);
            var a=Ground(x,z);
            Box(a+Y*.002f,F(.015f,.066f),.008f,F(.03f,.095f),Grey(F(.45f,.78f)));
        }
        Save("Path edge",Vector3.zero);
    }
    static float Deck(float z)=>.025f+.17f*Sin(PI*z/9);
    static void Bridge(){
        Group("02   Stone footbridge");
        for(int j=0;j<18;j++){
            float z=j*.5f;
            Beam(new(0,Deck(z)-.128f,z),new(0,Deck(z+.5f)-.128f,z+.498f),2.28f,.26f,Grey(F(.77f,.84f)));
        }
        foreach(float z in new[]{.6f,4.5f,8.4f})Box(new(0,-.57f,z),1.97f,1,.5f,Grey(.48f));
        Save("Limestone slabs",Z*4.5f);
        foreach(int s in new[]{-1,1}){
            Vector3 Rail(float z)=>new(s*1.04f,Deck(z)+.78f,z);
            for(int j=0;j<=6;j++){
                var p=Rail(j*1.5f);
                Beam(p-Y*.82f,p,.113f,.115f,Ink);
                if(j<6)Beam(p-(j==0?.18f:0)*Z,Rail(j*1.5f+1.5f)+(j==5?.18f:0)*Z,.105f,.083f,Ink);
                Box(p+Y*.043f,.099f,.009f,.103f,Grey(.24f));
            }
            Save(s<0?"West handrail":"East handrail",Rail(0));
        }
    }
    static void Limb(Vector3 p,Vector3 d,float radius,int n){
        Vector3 end=p+d;
        Vector3 m=p+d*F(.34f,.74f)+R.insideUnitSphere*d.magnitude*.12f;
        var color=Ink;
        Rod(p,m,radius,.78f*radius,color);
        Rod(m,end,.78f*radius,.57f*radius,color);
        if(n==0)return;
        int count=n>3?3:2;
        for(int i=0;i<count;i++){
            float angle=i*(2*PI/count)+F(-.85f,.85f)+n*1.5f;
            var side=new Vector3(Cos(angle),F(-.32f,.5f),Sin(angle));
            var vec=(d.normalized*.72f+side*F(.4f,1.1f)+Y*.28f).normalized;
            Limb(i==1?m:end,vec*d.magnitude*F(.57f,.85f),radius*F(.56f,.74f),n-1);
        }
    }
    static void Tree(int id,float x,float z,float size){
        var p=Ground(x,z);
        Limb(p-Y*.05f,new Vector3(F(-.1f,.1f),1,.04f)*size,.081f*size,7);
        Save("Winter tree "+id,p);
    }
    static void Fence(){
        Group("03   Field boundary");
        for(int j=0;j<12;j++){
            Vector3 p=Ground(2.4f+j*2.15f,13+j*.25f);
            Beam(p-Y*.12f,p+Y*.83f,.108f,.104f,Ink);
            Box(p+Y*.837f,.115f,.023f,.115f,Grey(.67f));
            if(j>0){
                Vector3 q=Ground(2.4f+(j-1)*2.15f,13+(j-1)*.25f);
                for(int k=0;k<8;k++){
                    Vector3 Wire(float t)=>Vector3.Lerp(p,q,t)+Y*(.58f-.05f*Sin(PI*t));
                    Rod(Wire(k/8f),Wire((k+1)/8f),.009f,.009f,Ink);
                }
            }
        }
        Save("Field posts and wire",Ground(2.4f,13));
        for(int j=0;j<12;j++){
            var p=Ground(-3.5f,-.9f-j*1.12f);
            Beam(p-Y*.12f,p+Y*F(.88f,1.04f),.098f,.106f,Grey(.083f));
            if(j>0 && j!=4)foreach(float h in new[]{.32f,.76f})
                Beam(p+Y*h,Ground(p.x,p.z+1.12f)+Y*h,.046f,.105f,Grey(.12f));
        }
        Save("Yard fence",Ground(-3.5f,-.9f));
    }
    static void House(int id,float x,float z,float yaw){
        Color plaster=Grey(.79f);
        Box(new(0,.58f,0),6,4.84f,4.4f,plaster);
        Box(new(0,-.65f,0),6.1f,1.95f,4.5f,Grey(.31f));
        foreach(int s in new[]{-1,1}){
            var ridge=new Vector3(0,4.13f,0);
            Beam(ridge,new(0,2.81f,2.79f*s),6.74f,.145f,Grey(.072f));
            for(int j=-25;j<=25;j++){
                var d=X*(j*.132f)+Y*.088f;
                Rod(ridge+d,new Vector3(0,2.81f,2.79f*s)+d,.045f,.052f,Grey(F(.08f,.17f)));
            }
            Tri(new(3*s,2.95f,-2.2f),new(3*s,4.11f,0),new(3*s,2.95f,2.2f),plaster);
            Box(new(s*1.94f,1.53f,-2.23f),1.2f,1.12f,.1f,Grey(.044f));
            for(int j=-2;j<=2;j++)
                Box(new(s*1.94f+j*.20f,1.53f,-2.29f),.034f,1.14f,.04f,Grey(.24f));
            Box(new(s*1.94f,1.58f,-2.29f),1.22f,.05f,.05f,Grey(.22f));
            Box(new(s*.82f,1.2f,-2.25f),.14f,2.54f,.18f,Grey(.05f));
        }
        Box(new(0,4.2f,0),6.9f,.18f,.19f,Grey(.055f));
        Box(new(0,2.43f,-2.27f),1.89f,.16f,.21f,Grey(.062f));
        Box(new(0,.055f,-2.5f),2,.21f,.83f,Grey(.43f));
        Box(new(0,1.19f,-2.229f),1.62f,2.35f,.05f,Ink);
        for(int j=0;j<12;j++){
            float x0=(j-5.5f)*.125f;
            float shade=F(.04f,.099f);
            Box(new(x0,1.25f,-2.271f),.122f,2.19f,.062f,new Color(shade*1.18f,shade,shade*.84f));
            for(int k=0;k<6;k++)Box(new(x0+F(-.05f,.05f),F(.45f,2.1f),-2.305f),.004f,F(.04f,.44f),.004f,Grey(F(.027f,.134f)));
        }
        foreach(int s in new[]{-1,1}){
            Box(new(.14f*s,1.15f,-2.318f),.09f,.18f,.034f,Ink);
            for(int j=0;j<12;j++){
                Vector3 Handle(int k)=>new(.14f*s+.058f*Cos(k*PI/6),1.11f+.065f*Sin(k*PI/6),-2.35f);
                Rod(Handle(j),Handle(j+1),.009f,.009f,Grey(.24f));
            }
        }
        var t=Save("Farmhouse "+id,Vector3.zero);t.position=Ground(x,z);t.rotation=Quaternion.Euler(0,yaw,0);
    }
    static void Poles(){
        Group("05   Power line");
        Vector3 Pole(int i)=>Ground(-12.7f-i*.65f,-7+i*18);
        for(int i=0;i<5;i++){
            var p=Pole(i);
            Rod(p-Y*.28f,p+Y*8.65f,.142f,.092f,Grey(.23f),10);
            Box(p+Y*8.14f,2.19f,.105f,.105f,Ink);
            foreach(float x in new[]{-.92f,-.52f,.52f,.92f}){
                var a=p+X*x+Y*8.17f;
                Rod(a,a+Y*.18f,.055f,.045f,Grey(.15f));
                if(i==4)continue;
                Vector3 Wire(float f)=>a+(Pole(i+1)-p)*f+Y*(.17f-2.5f*f*(1-f));
                for(int j=0;j<24;j++)Rod(Wire(j/24f),Wire((j+1)/24f),.012f,.012f,Ink);
            }
            Save("Pole and span "+(i+1),p);
        }
    }
    static void Plants(){
        Group("06   Reeds and yellow fields");
        for(int i=0;i<52;i++){
            var x=F(-15,15);if(Abs(x)<1.6f)continue;
            int side=R.value>.5f?1:-1;
            var p=Ground(x,Bank(x,side))-Y*.12f;
            for(int j=0;j<12;j++){
                var a=p+X*F(-.23f,.23f)+Z*F(-.12f,.12f);
                Vector3 b=a+new Vector3(F(-.21f,.22f),F(.18f,.57f),F(-.1f,.19f));
                Rod(a,b,.009f,.001f,Grey(F(.09f,.47f)),3);
                if(j%5==0)Rod(b,b+Y*.09f,.014f,.006f,Grey(.13f));
            }
        }
        Save("River reeds",Z*4);
        foreach(int side in new[]{-1,1})for(int strip=0;strip<4;strip++){
            for(int i=0;i<1600;i++){
                float z=F(18,42);
                float x=side*(1.53f+strip*5+F(-.24f,4.97f))+.5f*Sin(z*.21f);
                if(side==1 && x>18 && z>22)continue;
                var p=Ground(x,z);var a=p+new Vector3(F(-.115f,.115f),F(.42f,.83f),F(-.12f,.12f));
                var stem=new Color(.44f,.46f,.33f);
                Tri(p-X*.005f,p+X*.005f,a,stem);
                Tri(p-Z*.005f,p+Z*.005f,a,stem);
                for(int j=0;j<3;j++){
                    var c=a+R.insideUnitSphere*.09f;
                    Tri(a-Y*.17f,a-Y*.17f+X*.004f,c,stem);
                    var yellow=Color.Lerp(new Color(.82f,.63f,.13f),new Color(.99f,.91f,.57f),R.value);
                    var rot=Quaternion.Euler(F(-35,40),F(0,360),F(-50,50));
                    Vector3 u=rot*X*.024f,v=rot*Z*.024f;
                    for(int l=0;l<4;l++){
                        Tri(c-v*.49f,c+u+Y*.018f,c+v*.49f,yellow);
                        var tmp=u;u=v;v=-tmp;
                    }
                }
            }
            Save((side<0?"West":"East")+" blooms "+strip,Ground(side*(4+strip*5),23));
        }
    }
    public static void Build(){
        if(!AssetDatabase.IsValidFolder(Root+"Meshes"))AssetDatabase.CreateFolder("Assets/Countryside","Meshes");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        R.InitState(1103);
        solid=Mat("Overcast",0);land=Mat("Plain",1);water=Mat("Stream",2);
        Landscape();Bridge();Fence();
        Group("04   Houses");
        House(1,-7,-5,-90);House(2,-7.7f,-13,-90);
        House(3,23,27,8);House(4,29,29,-17);House(5,34,36,-35);
        Poles();Plants();
        Group("07   Bare trees");
        Tree(1,-2.95f,8.35f,.89f);Tree(2,3.1f,10.5f,.66f);
        Tree(3,10,25,1.43f);Tree(4,-22,32,2.35f);
        Tree(5,-3.6f,-14,1.85f);Tree(6,24,11,2.2f);
        Group("08   Viewpoints");
        Transform View(string name, Vector3 p,float yaw,float pitch){
            var t=new GameObject(name).transform;t.SetParent(group);
            t.SetPositionAndRotation(p,Quaternion.Euler(pitch,yaw,0));return t;
        }
        var cam=new GameObject("Main Camera",typeof(Camera),typeof(CountryView)).GetComponent<Camera>();
        cam.tag="MainCamera";cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.947f,.947f,.944f);cam.nearClipPlane=.035f;cam.farClipPlane=150;cam.fieldOfView=41;
        var view=cam.GetComponent<CountryView>();
        view.viewpoints=new[]{
            View("1   Crossing",new(0,1.42f,-7.8f),0,.4f),
            View("2   Fence",new(7.7f,1.48f,8.15f),-9,-6),
            View("3   Wooden doors",new(2.8f,1.58f,-11.5f),-47,0),
            View("4   Field",new(0,1.8f,17.3f),-23,-3),
            View("5   Above the river",new(0,84,11),0,90)
        };
        view.Go(0);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,Path))throw new IOException(Path);
        Preview();
    }
    public static void Preview(){
        EditorSceneManager.OpenScene(Path);
        var v=Object.FindFirstObjectByType<CountryView>();
        var c=v.GetComponent<Camera>();
        var rt=new RenderTexture(1600,900,24){antiAliasing=4};
        c.targetTexture=rt;
        var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);
        for(int j=0;j<v.viewpoints.Length;j++){
            v.Go(j);
            c.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();
            File.WriteAllBytes("/private/tmp/PlainView"+(j+1)+".png",tex.EncodeToPNG());
            RenderTexture.active=null;
        }
        c.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);
        Debug.Log("Countryside preview complete");
    }
 }
}
