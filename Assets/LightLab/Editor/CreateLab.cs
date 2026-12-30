using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.IO;
using TRINL.Lighting;
public static class CreateLab
{
    const string Path="Assets/LightLab/LightLab.unity";
    public static void Build(){
        var scene=EditorSceneManager.OpenScene("Assets/Countryside/Countryside.unity");
        var items=Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
        var selected=new[]{"Field posts and wire","West handrail","Winter tree 1"}.Select(n=>items.Single(m=>m.name==n)).ToArray();
        foreach(var m in selected){
            m.transform.SetParent(null,true);
            m.GetComponent<Renderer>().enabled=false;
        }
        foreach(var root in scene.GetRootGameObjects())if(!selected.Any(m=>m.gameObject==root))Object.DestroyImmediate(root);
        var cam=new GameObject("C4 Light Lab").AddComponent<Camera>();cam.tag="MainCamera";
        cam.orthographic=true;cam.orthographicSize=3.28f;
        cam.transform.SetPositionAndRotation(LightLab.Origins[0]+Vector3.up*8,Quaternion.Euler(90,0,0));
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;
        var lab=cam.gameObject.AddComponent<LightLab>();
        lab.objects=selected;
        var plane=GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name="Projection floor";plane.transform.localScale=Vector3.one*3;
        lab.floor=plane.GetComponent<MeshRenderer>();
        lab.poolShader=Shader.Find("TRINL/LightLab/Pool");
        lab.layerShader=Shader.Find("Hidden/TRINL/LightLab/Layers");
        if(!lab.poolShader||!lab.layerShader||!EditorSceneManager.SaveScene(scene,Path))throw new System.Exception("Lab creation failed");
        EditorSceneManager.OpenScene(Path);
        lab=Object.FindFirstObjectByType<LightLab>();cam=lab.GetComponent<Camera>();
        var rt=new RenderTexture(1200,770,24);cam.targetTexture=rt;
        var tex=new Texture2D(1200,770,TextureFormat.RGB24,false);
        lab.SendMessage("OnEnable");
        for(int i=0;i<3;i++){
            var obj=lab.objects[i];var m=LightLab.Closed(obj.sharedMesh);var v=m.vertices;
            using(var f=new BinaryWriter(File.Create("/private/tmp/LL"+i+".bin"))){
                foreach(int j in m.triangles){
                    var p=obj.transform.TransformPoint(v[j])-LightLab.Origins[i];
                    f.Write(p.x);f.Write(p.z);f.Write(p.y);
                }
            }
            lab.Site(i);lab.Preset(1);lab.Refresh();
            cam.Render();cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1200,770),0,0);tex.Apply();RenderTexture.active=null;
            File.WriteAllBytes("/private/tmp/LL"+i+".png",tex.EncodeToPNG());
        }
        cam.targetTexture=null;
        Debug.Log("Lab ready");
    }
}
